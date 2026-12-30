// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>Lets an application of a user run in one process: a second start gives its arguments to the first one.</summary>
/// <remarks>
/// A file that is locked says who is the first one, because the system frees the lock when a process ends in any way. The arguments go through a pipe that only this user can open.
/// </remarks>
internal sealed class SingleProcess : IDisposable
{
    // It has a number for its form, so that an update of the application can change it.
    private const int Version = 1;
    private const int MaxLength = 16 << 20;

    private readonly CancellationTokenSource _end = new();
    private FileStream? _lock;
    private Task? _listening;

    /// <summary>Gets the arguments of this start.</summary>
    public string[] Arguments { get; init; } = Environment.GetCommandLineArgs()[1..];

    /// <summary>Gets the folder of this start.</summary>
    public string Folder { get; init; } = Environment.CurrentDirectory;

    /// <summary>Gets how long the first process has time to answer. One that hangs does not hold up the user.</summary>
    public TimeSpan Patience { get; init; } = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Gets how much longer the second process waits. The first one decides who opens the files, also when its patience ends: so the second one opens them itself only when it hears so, or when
    /// the whole first process stands still.
    /// </summary>
    public TimeSpan Grace { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>Gets the text with which the desktop allows a window to come to the front.</summary>
    public string? Token { get; init; } = Environment.GetEnvironmentVariable("XDG_ACTIVATION_TOKEN") ?? Environment.GetEnvironmentVariable("DESKTOP_STARTUP_ID");

    /// <summary>Gets what this process should open itself.</summary>
    public ActivationRequest Request => SdlOpening.CreateRequest(Arguments, Folder, Token);

    /// <summary>Becomes the first process, or gives the start to it.</summary>
    /// <param name="folder">A folder of this user for the application.</param>
    /// <param name="open">Opens something, in the first process. The task ends when the application has it, or is canceled by the token, and then the application never gets it.</param>
    /// <returns>Whether another process has taken the start.</returns>
    public bool GiveAway(string folder, Func<ActivationRequest, CancellationToken, Task> open)
    {
        // A user can have several sessions on Windows, and a window comes only in its own.
        var name = OperatingSystem.IsWindows() ? $"start-{GetSession()}" : "start";
        var pipe = OperatingSystem.IsWindows() ? GetWindowsPipe(folder, name) : Path.Combine(folder, name);
        var start = Environment.TickCount64;
        while (true)
        {
            if (TryLock(folder, name))
            {
                Listen(pipe, open);
                return false;
            }

            if (TryGive(pipe) is { } isTaken)
            {
                // The other one takes it, or has no time for it: a second process is better than none.
                return isTaken;
            }

            if (Environment.TickCount64 - start > Patience.TotalMilliseconds)
            {
                // The other one hangs, or nothing works here.
                return false;
            }

            // The other one begins or ends just now.
            Thread.Sleep(20);
        }
    }

    /// <summary>
    /// Gets the name of the pipe on Windows, where all programs of the computer share the names. The folder has the user and the application in it, and can be longer than the name of a pipe, so its
    /// hash is there.
    /// </summary>
    internal static string GetWindowsPipe(string folder, string name) => $"{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(folder)))}-{name}";

    public void Dispose()
    {
        _end.Cancel();
        try
        {
            _listening?.Wait();
        }
        catch (AggregateException)
        {
            // It ends with an error of the pipe, or because of the line above.
        }

        // Now a new process can be the first one.
        _lock?.Dispose();
        _end.Dispose();
    }

    private bool TryLock(string folder, string name)
    {
        try
        {
            Directory.CreateDirectory(folder);
            _lock = new FileStream(Path.Combine(folder, name + ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void Listen(string pipe, Func<ActivationRequest, CancellationToken, Task> open)
    {
        NamedPipeServerStream server;
        try
        {
            // Before this returns, so that the next process finds it.
            server = CreateServer(pipe);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or PlatformNotSupportedException)
        {
            // Such as an id that is too long for the name of a pipe on Unix. Then each start is a process of its own.
            return;
        }

        _listening = Task.Run(() => ListenAsync(server, pipe, open));
    }

    private static NamedPipeServerStream CreateServer(string pipe)
        => new(pipe, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

    private async Task ListenAsync(NamedPipeServerStream server, string pipe, Func<ActivationRequest, CancellationToken, Task> open)
    {
        var answers = new List<Task>();
        try
        {
            while (true)
            {
                await server.WaitForConnectionAsync(_end.Token).ConfigureAwait(false);

                // The next one is there at once: a process that waits behind another one would give up before this one begins to count its time.
                var next = CreateServer(pipe);
                answers.RemoveAll(static answer => answer.IsCompletedSuccessfully);
                answers.Add(AnswerAsync(server, open));
                server = next;
            }
        }
        finally
        {
            await server.DisposeAsync().ConfigureAwait(false);
            await Task.WhenAll(answers).ConfigureAwait(false);
        }
    }

    private async Task AnswerAsync(NamedPipeServerStream server, Func<ActivationRequest, CancellationToken, Task> open)
    {
        await using var connection = server.ConfigureAwait(false);

        // One that says nothing does not keep its pipe for long.
        using var time = CancellationTokenSource.CreateLinkedTokenSource(_end.Token);
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(_end.Token);
        time.CancelAfter(Patience + Grace);
        patience.CancelAfter(Patience);
        try
        {
            await server.WriteAsync(BitConverter.GetBytes(Environment.ProcessId), time.Token).ConfigureAwait(false);
            if (await ReadAsync(server, time.Token).ConfigureAwait(false) is { } request)
            {
                var isTaken = true;
                try
                {
                    await open(request, patience.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (patience.IsCancellationRequested)
                {
                    isTaken = false;
                }

                // Without an answer, because this process ends, the other one tries again.
                await server.WriteAsync(new byte[] { isTaken ? (byte)1 : (byte)0 }, time.Token).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException)
        {
            // The other one is gone or slow. It becomes a process of its own.
        }
    }

    private static async Task<ActivationRequest?> ReadAsync(Stream stream, CancellationToken cancellationToken)
    {
        var head = new byte[8];
        await stream.ReadExactlyAsync(head, cancellationToken).ConfigureAwait(false);
        var length = BitConverter.ToInt32(head, 4);
        if (BitConverter.ToInt32(head) != Version || length is <= 0 or > MaxLength)
        {
            return null;
        }

        var body = new byte[length];
        await stream.ReadExactlyAsync(body, cancellationToken).ConfigureAwait(false);
        return Read(body);
    }

    private static ActivationRequest? Read(byte[] body)
    {
        try
        {
            using var reader = new BinaryReader(new MemoryStream(body));
            var (folder, token) = (reader.ReadString(), reader.ReadString());
            var arguments = new List<string>();
            for (var count = reader.ReadInt32(); count > 0; count--)
            {
                arguments.Add(reader.ReadString());
            }

            return SdlOpening.CreateRequest(arguments, folder, token.Length > 0 ? token : null);
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or FormatException)
        {
            return null;
        }
    }

    /// <summary>Gives the start to the first process.</summary>
    /// <returns>Whether it has taken it, or <see langword="null"/> when it says nothing.</returns>
    private bool? TryGive(string pipe)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", pipe, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            client.Connect(100);
            return Task.Run(() => GiveAsync(client)).GetAwaiter().GetResult();
        }
        catch (Exception exception) when (exception is IOException or TimeoutException or UnauthorizedAccessException or OperationCanceledException or ArgumentException)
        {
            return null;
        }
    }

    private async Task<bool> GiveAsync(NamedPipeClientStream client)
    {
        using var time = new CancellationTokenSource(Patience + Grace);
        var answer = new byte[4];
        await client.ReadExactlyAsync(answer, time.Token).ConfigureAwait(false);
        if (OperatingSystem.IsWindows())
        {
            // Only the process that the user has started may bring a window to the front, and it can give this away.
            SingleProcessNative.AllowSetForegroundWindow(BitConverter.ToInt32(answer));
        }

        using var body = new MemoryStream();
        var writer = new BinaryWriter(body);
        writer.Write(Version);
        writer.Write(0);
        writer.Write(Folder);
        writer.Write(Token ?? "");
        writer.Write(Arguments.Length);
        foreach (var argument in Arguments)
        {
            writer.Write(argument);
        }

        body.Position = 4;
        writer.Write((int)body.Length - 8);
        await client.WriteAsync(body.GetBuffer().AsMemory(0, (int)body.Length), time.Token).ConfigureAwait(false);
        await client.ReadExactlyAsync(answer.AsMemory(0, 1), time.Token).ConfigureAwait(false);
        return answer[0] == 1;
    }

    private static int GetSession()
    {
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        return process.SessionId;
    }
}

/// <summary>The function of Windows for <see cref="SingleProcess"/>.</summary>
internal static partial class SingleProcessNative
{
    [LibraryImport("user32.dll")]
    public static partial int AllowSetForegroundWindow(int process);
}

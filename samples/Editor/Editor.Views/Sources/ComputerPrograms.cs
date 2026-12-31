// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Editor.Model;

namespace Editor.Sources;

/// <summary>The programs of this computer.</summary>
public sealed class ComputerPrograms : IPrograms
{
    private const int LongestText = 32 * 1024 * 1024;

    // What a program has started can keep its pipes open, such as the servers of a build. Nobody waits for these.
    private static readonly TimeSpan s_rest = TimeSpan.FromSeconds(1);

    /// <summary>Gets the programs.</summary>
    public static ComputerPrograms Default { get; } = new();

    /// <inheritdoc/>
    public async Task<ProgramResult> ReadAsync(ProgramCall call, CancellationToken cancellationToken = default)
    {
        using var process = Start(call, cancellationToken);
        var (text, error) = (ReadAllAsync(process.StandardOutput), ReadAllAsync(process.StandardError));
        await EndAsync(process, Task.WhenAll(text, error), cancellationToken).ConfigureAwait(false);
        return new ProgramResult(process.ExitCode, text.IsCompletedSuccessfully ? await text.ConfigureAwait(false) : "", error.IsCompletedSuccessfully ? await error.ConfigureAwait(false) : "");
    }

    /// <inheritdoc/>
    public async Task<int> RunAsync(ProgramCall call, Action<string> onLine, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(onLine);
        using var process = Start(call, cancellationToken);
        var (alone, hasEnded) = (new Lock(), false);
        try
        {
            await EndAsync(process, Task.WhenAll(ReadLinesAsync(process.StandardOutput), ReadLinesAsync(process.StandardError)), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            lock (alone)
            {
                hasEnded = true;
            }
        }

        return process.ExitCode;

        async Task ReadLinesAsync(StreamReader reader)
        {
            while (await reader.ReadLineAsync(CancellationToken.None).ConfigureAwait(false) is { } line)
            {
                lock (alone)
                {
                    if (hasEnded)
                    {
                        return;
                    }

                    onLine(line);
                }
            }
        }
    }

    private static async Task EndAsync(Process process, Task reading, CancellationToken cancellationToken)
    {
        // To find all that it has started takes a while, so who cancels does not wait. A thread in the foreground does its work to the end also when the app closes.
        var killed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var canceled = cancellationToken.UnsafeRegister(_ => new Thread(() => Kill(process, killed)) { Name = "End of a program" }.Start(), null);
        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // The next program can need the files that this one holds.
            await Task.WhenAny(Task.WhenAll(killed.Task, process.WaitForExitAsync(CancellationToken.None)), Task.Delay(s_rest, CancellationToken.None)).ConfigureAwait(false);
            throw;
        }

        await Task.WhenAny(reading, Task.Delay(s_rest, CancellationToken.None)).ConfigureAwait(false);
    }

    private static void Kill(Process process, TaskCompletionSource killed)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or AggregateException)
        {
            // It has ended by itself meanwhile, or a part of it has.
        }

        killed.SetResult();
    }

    private static async Task<string> ReadAllAsync(StreamReader reader)
    {
        // What is too long is read to its end, so that the program does not wait, but not kept.
        var (text, buffer) = (new StringBuilder(), new char[16 * 1024]);
        for (int count; (count = await reader.ReadAsync(buffer).ConfigureAwait(false)) > 0;)
        {
            text.Append(buffer, 0, Math.Min(count, LongestText - text.Length));
        }

        return text.ToString();
    }

    private static Process Start(ProgramCall call, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(call);
        cancellationToken.ThrowIfCancellationRequested();
        var path = Find(call.Name) ?? throw new FileNotFoundException($"{call.Name} is not on this computer.");
        var start = new ProcessStartInfo(path, call.Arguments)
        {
            WorkingDirectory = call.Folder,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var (name, value) in call.Environment)
        {
            if (value is null)
            {
                start.Environment.Remove(name);
            }
            else
            {
                start.Environment[name] = value;
            }
        }

        try
        {
            var process = Process.Start(start) ?? throw new IOException($"{call.Name} does not start.");

            // Nobody can answer a question of it.
            process.StandardInput.Close();
            return process;
        }
        catch (Win32Exception exception)
        {
            throw new IOException($"{call.Name} does not start. {exception.Message}", exception);
        }
    }

    /// <summary>Finds a program. The system would also look into the folder in which the app was started, and that can be one that somebody else has made.</summary>
    private static string? Find(string name)
    {
        var file = OperatingSystem.IsWindows() ? name + ".exe" : name;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        // An app that was not started from a terminal has only the folders of the system in its path.
        string?[] others = OperatingSystem.IsWindows()
            ? [Environment.GetEnvironmentVariable("DOTNET_ROOT")]
            : [Environment.GetEnvironmentVariable("DOTNET_ROOT"), "/usr/local/share/dotnet", "/usr/share/dotnet", "/usr/lib/dotnet", "/opt/homebrew/bin", "/usr/local/bin", Path.Join(home, ".dotnet")];
        foreach (var folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).Concat(others))
        {
            if (Path.IsPathFullyQualified(folder ?? "") && Path.Join(folder, file) is var path && File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }
}

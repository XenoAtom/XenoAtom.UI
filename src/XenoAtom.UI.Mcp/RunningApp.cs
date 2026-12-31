// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.IO.Pipes;
using System.Text.Json;
using System.Text.Json.Serialization;
using XenoAtom.JsonRpc;

namespace XenoAtom.UI.Mcp;

/// <summary>The file that tells others about a running application. It is in a folder of the user, and goes when the application ends.</summary>
/// <param name="Instance">A random id of this run. The application tells the same one, so nobody talks to another application by mistake.</param>
/// <param name="Name">The name of the application.</param>
/// <param name="ProcessId">Its process.</param>
/// <param name="ProcessStart">When the process has started. The system uses the number of a process again.</param>
/// <param name="Pipe">The name of its pipe.</param>
/// <param name="Program">The path of the program.</param>
/// <param name="StartedAs">What <see cref="StartVariable"/> was when the application started.</param>
/// <param name="Offline">How it runs without a window, or <see langword="null"/> when its windows are on a screen.</param>
public sealed record RunningApp(string Instance, string Name, int ProcessId, DateTime ProcessStart, string Pipe, string? Program = null, string? StartedAs = null, OfflineOptions? Offline = null)
{
    /// <summary>The environment variable by which a tool finds the application that it has started, also when another program is between them.</summary>
    public const string StartVariable = "XENOATOM_UI_START";

    /// <summary>The environment variable with another <see cref="DefaultFolder"/>.</summary>
    public const string FolderVariable = "XENOATOM_UI_APPS";

    // It has a name and two paths.
    private const int MaxFileBytes = 256 * 1024;

    private static readonly TimeSpan s_connectTime = TimeSpan.FromSeconds(5);

    /// <summary>Gets the folder with the files of the running applications of this user.</summary>
    public static string DefaultFolder => Environment.GetEnvironmentVariable(FolderVariable) is { Length: > 0 } folder
        ? folder
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "XenoAtom.UI", "apps");

    /// <summary>Finds the running applications, and removes the files of those that are gone.</summary>
    /// <param name="folder">The folder, such as <see cref="DefaultFolder"/>.</param>
    /// <returns>The applications, the one that started first comes first.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="folder"/> is <see langword="null"/>.</exception>
    public static IReadOnlyList<RunningApp> Find(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        var apps = new List<RunningApp>();
        if (!Directory.Exists(folder))
        {
            return apps;
        }

        foreach (var path in Directory.EnumerateFiles(folder, "*.json"))
        {
            RunningApp? app;
            try
            {
                app = new FileInfo(path).Length <= MaxFileBytes ? JsonSerializer.Deserialize(File.ReadAllBytes(path), RunningAppJson.Default.RunningApp) : null;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
            {
                // It goes away at this moment, or it is not one of ours. Leave it.
                continue;
            }

            // Only a file with the name that Write gives is one of ours, and may be removed. The name of a pipe can be a path to another one.
            if (app is not { Instance: not null, Name: not null, Pipe: not null } || app.Pipe.AsSpan().ContainsAny('/', '\\') || Path.GetFileNameWithoutExtension(path) != app.Instance)
            {
                continue;
            }

            if (app.IsRunning())
            {
                apps.Add(app);
            }
            else
            {
                // It was killed, or it has crashed.
                Delete(path);
                PipeFile.DeleteLeft(app.Pipe);
            }
        }

        apps.Sort(static (one, two) => one.ProcessStart.CompareTo(two.ProcessStart));
        return apps;
    }

    /// <summary>Connects to the application.</summary>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>The connection, which the caller disposes. Its client is an <see cref="IInspectedApp"/>.</returns>
    /// <exception cref="IOException">It takes no connection, or another application answers.</exception>
    /// <exception cref="JsonRpcException">It does not answer.</exception>
    /// <exception cref="OperationCanceledException">The token was canceled.</exception>
    public async Task<JsonRpcConnection> ConnectAsync(CancellationToken cancellationToken = default)
    {
        var pipe = new NamedPipeClientStream(".", Pipe, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        try
        {
            await pipe.ConnectAsync(s_connectTime, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is TimeoutException or IOException or UnauthorizedAccessException)
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            throw new IOException($"{Name} ({ProcessId}) does not take a connection: {exception.Message}", exception);
        }
        catch
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        var connection = new JsonRpcConnection(new JsonRpcStreamTransport(pipe, pipe, JsonRpcFraming.ContentLength));
        try
        {
            connection.Start();
            var info = await connection.GetClient<IInspectedApp>().GetInfoAsync(cancellationToken).ConfigureAwait(false);
            return info.Instance == Instance ? connection : throw new IOException($"Another app answers for {Name} ({ProcessId}). Look for the running apps again.");
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Creates the folder for the files, which only this user can read.</summary>
    internal static void CreateFolder(string folder)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(folder);
        }
        else
        {
            Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    internal string Write(string folder)
    {
        CreateFolder(folder);

        // A reader finds the whole file or none.
        var path = Path.Combine(folder, Instance + ".json");
        var temporary = path + ".new";
        var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            // The folder can be an older one that others can read.
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        using (var file = new FileStream(temporary, options))
        {
            JsonSerializer.Serialize(file, this, RunningAppJson.Default.RunningApp);
        }

        File.Move(temporary, path);
        return path;
    }

    internal static void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The next reader tries again.
        }
    }

    /// <summary>Gets whether its process is there. The file has the start of it, so another one with the same number does not count.</summary>
    internal bool IsRunning()
    {
        try
        {
            using var process = Process.GetProcessById(ProcessId);

            // Some systems round the time in another way for another process.
            return !process.HasExited && (process.StartTime.ToUniversalTime() - ProcessStart).Duration() < TimeSpan.FromSeconds(2);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return false;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // The number belongs to a process now that this user may not look at, so it is not the application that this user has started.
            return false;
        }
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true, GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(RunningApp))]
internal sealed partial class RunningAppJson : JsonSerializerContext;

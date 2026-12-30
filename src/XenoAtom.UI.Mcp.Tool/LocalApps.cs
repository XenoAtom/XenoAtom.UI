// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Mcp.Server;

namespace XenoAtom.UI.Mcp.Tool;

/// <summary>The applications of this user on this computer. It finds them by their files, and starts and stops others.</summary>
internal sealed class LocalApps(string folder) : IInspectedApps, IAsyncDisposable
{
    private const int MaxLines = 40;

    private static readonly TimeSpan s_connectTime = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan s_endTime = TimeSpan.FromSeconds(3);

    private readonly SemaphoreSlim _connecting = new(1);
    private readonly Dictionary<string, Task<JsonRpcConnection>> _connections = [];
    private readonly ConcurrentDictionary<string, StartedApp> _started = new();
    private readonly ConcurrentDictionary<Task, bool> _starting = new();
    private readonly CancellationTokenSource _end = new();

    public async Task<IReadOnlyList<InspectedAppEntry>> ListAsync(CancellationToken cancellationToken)
    {
        await _connecting.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var running = await FindRunningAsync(cancellationToken).ConfigureAwait(false);
            return running.Select(static app => new InspectedAppEntry(GetKey(app), app.Name, app.Program)).ToArray();
        }
        finally
        {
            _connecting.Release();
        }
    }

    public async Task<IInspectedApp> ConnectAsync(string key, CancellationToken cancellationToken)
    {
        Task<JsonRpcConnection>? opening;
        await _connecting.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _end.Token.ThrowIfCancellationRequested();
            var running = await FindRunningAsync(cancellationToken).ConfigureAwait(false);
            var app = running.FirstOrDefault(app => GetKey(app) == key) ?? throw new UIToolException($"The app {key} does not run any more. app_list shows which do.");
            if (!_connections.TryGetValue(app.Instance, out opening) || opening is { IsCompleted: true, IsCompletedSuccessfully: false })
            {
                // Calls to the same application share it, and those to others do not wait for it.
                _connections[app.Instance] = opening = OpenAsync(app, _end.Token);
            }
        }
        finally
        {
            _connecting.Release();
        }

        var connection = await opening.WaitAsync(cancellationToken).ConfigureAwait(false);
        return connection.GetClient<IInspectedApp>();
    }

    /// <summary>Starts a program or a project, and waits for its first picture.</summary>
    public async Task<string> StartAsync(string path, IReadOnlyList<string> arguments, string? configuration, TimeSpan timeout, CancellationToken cancellationToken)
    {
        // The end of the tool waits for each start, so no process is left behind. It is known before its process is there: either the end sees it, or it sees the end.
        var starting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _starting.TryAdd(starting.Task, true);
        try
        {
            using var end = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _end.Token);
            return await StartProcessAsync(path, arguments, configuration, timeout, end.Token).ConfigureAwait(false);
        }
        finally
        {
            _starting.TryRemove(starting.Task, out _);
            starting.SetResult();
        }
    }

    private async Task<string> StartProcessAsync(string path, IReadOnlyList<string> arguments, string? configuration, TimeSpan timeout, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        path = Path.GetFullPath(path);
        if (!File.Exists(path))
        {
            throw new UIToolException($"There is no file {path}. Give the path of a program or of a .csproj.");
        }

        var id = Guid.NewGuid().ToString("N");
        var start = new ProcessStartInfo
        {
            FileName = path,
            WorkingDirectory = Path.GetDirectoryName(path),
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        var extension = Path.GetExtension(path);
        if (extension.Equals(".csproj", StringComparison.OrdinalIgnoreCase))
        {
            start.FileName = "dotnet";
            start.ArgumentList.Add("run");
            start.ArgumentList.Add("--project");
            start.ArgumentList.Add(path);
            if (configuration is not null)
            {
                start.ArgumentList.Add("--configuration");
                start.ArgumentList.Add(configuration);
            }

            start.ArgumentList.Add("--");
        }
        else if (extension.Equals(".dll", StringComparison.OrdinalIgnoreCase))
        {
            start.FileName = "dotnet";
            start.ArgumentList.Add(path);
        }

        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        start.Environment[RunningApp.StartVariable] = id;
        start.Environment[RunningApp.FolderVariable] = folder;
        StartedApp started;
        try
        {
            started = new StartedApp(Process.Start(start)!);
        }
        catch (Win32Exception exception)
        {
            throw new UIToolException($"{path} cannot be started: {exception.Message}");
        }

        var isKept = false;
        try
        {
            using var end = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            end.CancelAfter(timeout);
            try
            {
                while (true)
                {
                    // The program ends first when it is only a starter, so the file counts before the end.
                    if (RunningApp.Find(folder).FirstOrDefault(app => app.StartedAs == id) is { } app)
                    {
                        if (await HasPictureAsync(app, end.Token).ConfigureAwait(false))
                        {
                            var key = GetKey(app);
                            started.App = app;
                            _started[key] = started;
                            isKept = true;
                            return $"{app.Name} runs, app: \"{key}\". It has drawn its first picture.";
                        }
                    }
                    else if (started.Process.HasExited)
                    {
                        // The last lines come after the end.
                        await started.Process.WaitForExitAsync(end.Token).ConfigureAwait(false);
                        throw new UIToolException(string.Create(CultureInfo.InvariantCulture, $"The program has ended with the code {started.Process.ExitCode} before it has shown anything. Its last lines:\n{started.GetOutput()}"));
                    }

                    await Task.Delay(50, end.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new UIToolException(string.Create(CultureInfo.InvariantCulture, $"The app has shown nothing after {timeout.TotalSeconds} seconds, and was stopped. Does it call McpEndpoint.Start in this configuration? Its last lines:\n{started.GetOutput()}"));
            }
        }
        finally
        {
            if (!isKept)
            {
                started.App ??= RunningApp.Find(folder).FirstOrDefault(app => app.StartedAs == id);
                await started.StopAsync(folder).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Gets whether an application has drawn something. One that starts is not ready, does not answer yet, or ends at this moment.</summary>
    private async Task<bool> HasPictureAsync(RunningApp app, CancellationToken cancellationToken)
    {
        try
        {
            var inspected = await ConnectAsync(GetKey(app), cancellationToken).ConfigureAwait(false);

            // One window is enough. An app can open several at once.
            var tree = await inspected.GetTreeAsync(new TreeQuery(MaxNodes: 1), cancellationToken).ConfigureAwait(false);
            if (tree.Nodes.Count == 0)
            {
                return false;
            }

            await foreach (var _ in inspected.CaptureAsync(new CaptureRequest(tree.Nodes[0].Node, MaxPixels: 10_000), cancellationToken).ConfigureAwait(false))
            {
            }

            return true;
        }
        catch (Exception exception) when (exception is JsonRpcException or UIToolException)
        {
            return false;
        }
    }

    public IReadOnlyList<InspectedAppOutput> GetOutputs()
        => [.. _started.Select(pair => new InspectedAppOutput(pair.Key, pair.Value.App!.Name, pair.Value.GetLines(), pair.Value.IsAppRunning(folder) ? null : pair.Value.GetExitCode()))];

    public IReadOnlyList<StartableProject> FindProjects(CancellationToken cancellationToken) => ProjectFinder.Find(Environment.CurrentDirectory, cancellationToken);

    /// <summary>Stops an application that <see cref="StartAsync"/> has started.</summary>
    public async Task<string> StopAsync(string? key)
    {
        // One that has crashed does not make another one ambiguous.
        var running = _started.Where(pair => pair.Value.IsAppRunning(folder)).Select(static pair => pair.Key).ToArray();
        if (key is null && (running.Length > 0 ? running : [.. _started.Keys]) is [var only])
        {
            key = only;
        }

        if (key is null || !_started.TryRemove(key, out var started))
        {
            throw new UIToolException(_started.IsEmpty
                ? "Only an app that app_start has started can be stopped, and there is none."
                : $"Only an app that app_start has started can be stopped. Say which one with \"app\": {string.Join(", ", _started.Keys.Select(static other => $"\"{other}\""))}.");
        }

        var hadExited = !started.IsAppRunning(folder);
        if (!await started.StopAsync(folder).ConfigureAwait(false))
        {
            _started.TryAdd(key, started);
            throw new UIToolException($"{key} was told to end, but its process is still there. Try app_stop again.");
        }

        return hadExited ? $"{key} had ended already." : $"{key} is stopped.";
    }

    public async ValueTask DisposeAsync()
    {
        await _end.CancelAsync().ConfigureAwait(false);
        await Task.WhenAll(_starting.Keys).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await _connecting.WaitAsync().ConfigureAwait(false);
        try
        {
            foreach (var opening in _connections.Values)
            {
                await ((Task)opening).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                if (opening.IsCompletedSuccessfully)
                {
                    await (await opening.ConfigureAwait(false)).DisposeAsync().ConfigureAwait(false);
                }
            }

            _connections.Clear();
        }
        finally
        {
            _connecting.Release();
        }

        foreach (var key in _started.Keys)
        {
            if (_started.TryRemove(key, out var started))
            {
                await started.StopAsync(folder).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Finds the applications that run. The connection of one that ends is closed before its process has ended, for example while the system writes a dump.
    /// So an application that has closed its connection has some time to end before it counts as running. The caller has the lock.
    /// </summary>
    private async Task<IReadOnlyList<RunningApp>> FindRunningAsync(CancellationToken cancellationToken)
    {
        var running = RunningApp.Find(folder);
        var hasWaited = false;
        foreach (var (instance, opening) in _connections)
        {
            if (!opening.IsCompletedSuccessfully || !(await opening.ConfigureAwait(false)).Closed.IsCancellationRequested)
            {
                continue;
            }

            if (running.FirstOrDefault(app => app.Instance == instance) is { } app)
            {
                await WaitForEndAsync(app.ProcessId, cancellationToken).ConfigureAwait(false);
                hasWaited = true;
            }

            _connections.Remove(instance);
        }

        return hasWaited ? RunningApp.Find(folder) : running;
    }

    /// <summary>Waits until a process has ended.</summary>
    /// <returns>Whether it has. Otherwise it goes on.</returns>
    private static async Task<bool> WaitForEndAsync(int processId, CancellationToken cancellationToken)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            await process.WaitForExitAsync(cancellationToken).WaitAsync(s_endTime, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return true;
        }
        catch (Exception exception) when (exception is TimeoutException or Win32Exception)
        {
            return false;
        }
    }

    private static string GetKey(RunningApp app) => app.ProcessId.ToString(CultureInfo.InvariantCulture);

    private static async Task<JsonRpcConnection> OpenAsync(RunningApp app, CancellationToken cancellationToken)
    {
        var pipe = new NamedPipeClientStream(".", app.Pipe, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        try
        {
            await pipe.ConnectAsync(s_connectTime, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is TimeoutException or IOException or UnauthorizedAccessException)
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            throw new UIToolException($"{app.Name} ({app.ProcessId}) does not take a connection: {exception.Message}");
        }

        var connection = new JsonRpcConnection(new JsonRpcStreamTransport(pipe, pipe, JsonRpcFraming.ContentLength));
        try
        {
            connection.Start();
            var info = await connection.GetClient<IInspectedApp>().GetInfoAsync(cancellationToken).ConfigureAwait(false);
            return info.Instance == app.Instance ? connection : throw new UIToolException($"Another app answers for {app.Name} ({app.ProcessId}). Use app_list again.");
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>A process that this tool has started, with the last lines of its output.</summary>
    private sealed class StartedApp
    {
        private readonly Queue<string> _lines = new();

        public StartedApp(Process process)
        {
            Process = process;

            // It must not read what the agent sends to this tool.
            process.StandardInput.Close();
            process.OutputDataReceived += (_, line) => Add(line.Data);
            process.ErrorDataReceived += (_, line) => Add(line.Data);
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }

        public Process Process { get; }

        /// <summary>Gets or sets the application, when it is known. It can be in another process, which a starter such as "dotnet run" has started.</summary>
        public RunningApp? App { get; set; }

        /// <summary>Gets whether the application is there. Its file has the start of its process, so another process with the same number does not count.</summary>
        public bool IsAppRunning(string folder) => App is not null && RunningApp.Find(folder).Any(app => app.Instance == App.Instance);

        public string GetOutput() => GetLines() is { Length: > 0 } lines ? lines : "(none)";

        public string GetLines()
        {
            lock (_lines)
            {
                return string.Join('\n', _lines);
            }
        }

        /// <summary>Gets the code of the process, or <see langword="null"/> while it is there. That of a starter such as "dotnet run" is that of the application.</summary>
        public int? GetExitCode() => Process.HasExited ? Process.ExitCode : null;

        /// <summary>Ends the process, those that it has started, and the application, also when the process between them has ended before.</summary>
        /// <returns>Whether the process and the application have ended.</returns>
        public async Task<bool> StopAsync(string folder)
        {
            Kill(Process);
            var hasEnded = await WaitForEndAsync(Process.Id, CancellationToken.None).ConfigureAwait(false);
            if (App is { } app && app.ProcessId != Process.Id && IsAppRunning(folder))
            {
                try
                {
                    using var process = Process.GetProcessById(app.ProcessId);
                    Kill(process);
                }
                catch (ArgumentException)
                {
                    // It has ended meanwhile.
                }

                hasEnded &= await WaitForEndAsync(app.ProcessId, CancellationToken.None).ConfigureAwait(false);
            }

            if (hasEnded)
            {
                Process.Dispose();
            }

            return hasEnded;
        }

        private static void Kill(Process process)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or AggregateException)
            {
                // Some or all of them have ended already. Whether they have is looked at later.
            }
        }

        private void Add(string? line)
        {
            if (line is null)
            {
                return;
            }

            lock (_lines)
            {
                if (_lines.Count == MaxLines)
                {
                    _lines.Dequeue();
                }

                _lines.Enqueue(line.Length > 500 ? line[..500] : line);
            }
        }
    }
}

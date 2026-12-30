// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Globalization;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Mcp.Server;

namespace XenoAtom.UI.Mcp.Tool;

/// <summary>The applications of this user on this computer. It finds them by their files, and starts and stops others.</summary>
internal sealed class LocalApps(string folder) : IInspectedApps, IAsyncDisposable
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Task<JsonRpcConnection>> _connections = [];
    private readonly Dictionary<RunningApp, Task> _ending = [];
    private readonly ConcurrentDictionary<string, AppProcess> _started = new();
    private readonly ConcurrentDictionary<Task, bool> _starting = new();
    private readonly CancellationTokenSource _end = new();

    /// <summary>Gets what waits for the end of a process. A test replaces it, to let a process end at a certain moment.</summary>
    internal Func<int, CancellationToken, Task<bool>> WaitForEndAsync { get; init; } = AppProcess.WaitForEndAsync;

    public async Task<IReadOnlyList<InspectedAppEntry>> ListAsync(CancellationToken cancellationToken)
    {
        var running = await FindRunningAsync(key: null, cancellationToken).ConfigureAwait(false);
        return running.Select(app => new InspectedAppEntry(GetKey(app), app.Name, Program: app.Program, Arguments: FindStarted(app)?.Arguments, IsStartedHere: FindStarted(app) is not null, Offline: app.Offline)).ToArray();
    }

    public async Task<IInspectedApp> ConnectAsync(string key, CancellationToken cancellationToken)
    {
        var running = await FindRunningAsync(key, cancellationToken).ConfigureAwait(false);
        var app = running.FirstOrDefault(app => GetKey(app) == key) ?? throw new UIToolException($"The app {key} does not run any more. app_list shows which do.");
        Task<JsonRpcConnection>? opening;
        lock (_lock)
        {
            _end.Token.ThrowIfCancellationRequested();
            if (!_connections.TryGetValue(app.Instance, out opening) || opening is { IsCompleted: true, IsCompletedSuccessfully: false })
            {
                // Calls to the same application share it, and those to others do not wait for it.
                _connections[app.Instance] = opening = OpenAsync(app, _end.Token);
            }
        }

        var connection = await opening.WaitAsync(cancellationToken).ConfigureAwait(false);
        return connection.GetClient<IInspectedApp>();
    }

    /// <summary>Starts a program or a project, and waits for its first picture.</summary>
    public async Task<string> StartAsync(string path, IReadOnlyList<string> arguments, string? configuration, OfflineOptions? offline, TimeSpan timeout, CancellationToken cancellationToken)
    {
        // The end of the tool waits for each start, so no process is left behind. It is known before its process is there: either the end sees it, or it sees the end.
        var starting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _starting.TryAdd(starting.Task, true);
        try
        {
            using var end = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _end.Token);
            return await StartProcessAsync(path, arguments, configuration, offline, timeout, end.Token).ConfigureAwait(false);
        }
        finally
        {
            _starting.TryRemove(starting.Task, out _);
            starting.SetResult();
        }
    }

    private async Task<string> StartProcessAsync(string path, IReadOnlyList<string> arguments, string? configuration, OfflineOptions? offline, TimeSpan timeout, CancellationToken cancellationToken)
    {
        AppProcess started;
        try
        {
            started = await AppProcess.StartAsync(folder, path, arguments, configuration, offline, timeout, ConnectAsync, cancellationToken).ConfigureAwait(false);
        }
        catch (AppStartException exception)
        {
            throw new UIToolException(exception.Message);
        }

        var key = GetKey(started.App);
        _started[key] = started;
        return $"{started.App.Name} runs{(offline is null ? "" : " without a window")}, app: \"{key}\". It has drawn its first picture.";
    }

    /// <summary>Connects to an application that starts. It can be gone at this moment.</summary>
    private async Task<IInspectedApp> ConnectAsync(RunningApp app, CancellationToken cancellationToken)
    {
        try
        {
            return await ConnectAsync(GetKey(app), cancellationToken).ConfigureAwait(false);
        }
        catch (UIToolException exception)
        {
            throw new IOException(exception.Message, exception);
        }
    }

    public async Task<IReadOnlyList<InspectedAppOutput>> GetOutputsAsync(CancellationToken cancellationToken)
    {
        return await Task.WhenAll(_started.OrderBy(static pair => pair.Value.Start).Select(pair => GetOutputAsync(pair.Key, pair.Value))).ConfigureAwait(false);

        async Task<InspectedAppOutput> GetOutputAsync(string key, AppProcess started)
        {
            // The lines are read after the end, because the last ones come late.
            var end = await started.FindEndAsync(cancellationToken).ConfigureAwait(false);
            return new InspectedAppOutput(key, started.App.Name, started.GetLines(), end is not null, end?.Code);
        }
    }

    public IReadOnlyList<StartableProject> FindProjects(CancellationToken cancellationToken) => ProjectFinder.Find(Environment.CurrentDirectory, cancellationToken);

    /// <summary>Stops an application that <see cref="StartAsync"/> has started.</summary>
    public async Task<string> StopAsync(string? key)
    {
        // One that has crashed does not make another one ambiguous.
        var running = _started.Where(pair => pair.Value.IsAppRunning).Select(static pair => pair.Key).ToArray();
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

        var hadExited = !started.IsAppRunning;
        if (!await started.StopAsync().ConfigureAwait(false))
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
        Task<JsonRpcConnection>[] connections;
        lock (_lock)
        {
            connections = [.. _connections.Values];
            _connections.Clear();
        }

        foreach (var opening in connections)
        {
            await ((Task)opening).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            if (opening.IsCompletedSuccessfully)
            {
                await (await opening.ConfigureAwait(false)).DisposeAsync().ConfigureAwait(false);
            }
        }

        foreach (var key in _started.Keys)
        {
            if (_started.TryRemove(key, out var started))
            {
                await started.StopAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Finds the applications that run. The connection of one that ends is closed before its process has ended, for example while the system writes a dump.
    /// So an application that has closed its connection has some time to end before it counts as running.
    /// </summary>
    /// <param name="key">The application that somebody asks for, or <see langword="null"/> for all. Nobody waits for the end of another one.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    private async Task<IReadOnlyList<RunningApp>> FindRunningAsync(string? key, CancellationToken cancellationToken)
    {
        var running = RunningApp.Find(folder);
        Task[] ending;
        lock (_lock)
        {
            foreach (var (instance, opening) in _connections)
            {
                if (opening.IsCompletedSuccessfully && opening.Result.Closed.IsCancellationRequested)
                {
                    _connections.Remove(instance);
                    if (running.FirstOrDefault(app => app.Instance == instance) is { } app)
                    {
                        _ending[app] = WaitForEndAsync(app.ProcessId, _end.Token);
                    }
                }
            }

            // One that has ended since the search counts too, because the list still has it.
            ending = [.. _ending.Where(pair => key is null || GetKey(pair.Key) == key).Select(static pair => pair.Value)];
            foreach (var (app, end) in _ending)
            {
                if (end.IsCompleted)
                {
                    _ending.Remove(app);
                }
            }
        }

        if (ending.Length == 0)
        {
            return running;
        }

        await Task.WhenAll(ending).WaitAsync(cancellationToken).ConfigureAwait(false);
        return RunningApp.Find(folder);
    }

    // The number of a process can come again.
    private AppProcess? FindStarted(RunningApp app) => _started.GetValueOrDefault(GetKey(app)) is { } started && started.App.Instance == app.Instance ? started : null;

    private static string GetKey(RunningApp app) => app.ProcessId.ToString(CultureInfo.InvariantCulture);

    private static async Task<JsonRpcConnection> OpenAsync(RunningApp app, CancellationToken cancellationToken)
    {
        try
        {
            return await app.ConnectAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException exception)
        {
            throw new UIToolException(exception.Message);
        }
    }
}

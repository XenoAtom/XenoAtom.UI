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
    private readonly SemaphoreSlim _connecting = new(1);
    private readonly Dictionary<string, Task<JsonRpcConnection>> _connections = [];
    private readonly ConcurrentDictionary<string, AppProcess> _started = new();
    private readonly ConcurrentDictionary<Task, bool> _starting = new();
    private readonly CancellationTokenSource _end = new();

    public async Task<IReadOnlyList<InspectedAppEntry>> ListAsync(CancellationToken cancellationToken)
    {
        await _connecting.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var running = await FindRunningAsync(cancellationToken).ConfigureAwait(false);
            return running.Select(app => new InspectedAppEntry(GetKey(app), app.Name, Program: app.Program, Arguments: FindStarted(app)?.Arguments)).ToArray();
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
        AppProcess started;
        try
        {
            started = await AppProcess.StartAsync(folder, path, arguments, configuration, timeout, ConnectAsync, cancellationToken).ConfigureAwait(false);
        }
        catch (AppStartException exception)
        {
            throw new UIToolException(exception.Message);
        }

        var key = GetKey(started.App);
        _started[key] = started;
        return $"{started.App.Name} runs, app: \"{key}\". It has drawn its first picture.";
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
        return await Task.WhenAll(_started.Select(pair => GetOutputAsync(pair.Key, pair.Value))).ConfigureAwait(false);

        async Task<InspectedAppOutput> GetOutputAsync(string key, AppProcess started)
        {
            // The lines are read after the code, because the last ones come late.
            var code = await started.FindExitCodeAsync(cancellationToken).ConfigureAwait(false);
            return new InspectedAppOutput(key, started.App.Name, started.GetLines(), code);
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
                await started.StopAsync().ConfigureAwait(false);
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
                await AppProcess.WaitForEndAsync(app.ProcessId, cancellationToken).ConfigureAwait(false);
                hasWaited = true;
            }

            _connections.Remove(instance);
        }

        return hasWaited ? RunningApp.Find(folder) : running;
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

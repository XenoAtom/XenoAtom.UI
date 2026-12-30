// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using XenoAtom.JsonRpc;

namespace XenoAtom.UI.Mcp;

/// <summary>An application that a tool or a test has started, with the last lines of its output.</summary>
internal sealed class AppProcess
{
    private const int MaxLines = 40;

    private static readonly TimeSpan s_endTime = TimeSpan.FromSeconds(3);

    private readonly string _folder;
    private readonly Process _process;
    private readonly int _processId;
    private readonly Queue<string> _lines = new();
    private readonly Lock _lock = new();
    private readonly TaskCompletionSource<int> _code = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Task _wholeEnd;
    private bool _isOnlyStarter;
    private bool _goesOnAlone;

    private AppProcess(string folder, Process process, IReadOnlyList<string> arguments)
    {
        (_folder, _process, _processId, Arguments) = (folder, process, process.Id, arguments);

        // It must not read what the agent sends to this tool.
        process.StandardInput.Close();
        process.OutputDataReceived += (_, line) => Add(line.Data);
        process.ErrorDataReceived += (_, line) => Add(line.Data);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        process.Exited += (_, _) => End();
        process.EnableRaisingEvents = true;
        _wholeEnd = WaitForWholeEndAsync();
    }

    /// <summary>Gets the application. It can be in another process than the one that was started, when this is only a starter such as "dotnet run".</summary>
    public RunningApp App { get; private set; } = null!;

    /// <summary>Gets when it was started, for <see cref="Stopwatch"/>.</summary>
    public long Start { get; } = Stopwatch.GetTimestamp();

    /// <summary>Gets the arguments with which it was started.</summary>
    public IReadOnlyList<string> Arguments { get; }

    /// <summary>Gets whether the process of the application is there, also when it has closed its endpoint.</summary>
    public bool IsAppRunning => App is { } app && app.IsRunning();

    /// <summary>Starts a program or a project, and waits for its first picture.</summary>
    /// <param name="folder">The folder with the files of the running applications.</param>
    /// <param name="path">The path of a program, a .dll or a .csproj.</param>
    /// <param name="arguments">The arguments of the program.</param>
    /// <param name="configuration">The configuration of a project, or <see langword="null"/>.</param>
    /// <param name="offline">How it runs without a window, or <see langword="null"/> for one with its windows.</param>
    /// <param name="timeout">How long it may take.</param>
    /// <param name="connect">Connects to the application. It is called again when this fails with a <see cref="JsonRpcException"/> or an <see cref="IOException"/>.</param>
    /// <param name="cancellationToken">Ends the start, and what was started.</param>
    /// <exception cref="AppStartException">It cannot be started, has ended, or has shown nothing.</exception>
    public static async Task<AppProcess> StartAsync(
        string folder,
        string path,
        IReadOnlyList<string> arguments,
        string? configuration,
        OfflineOptions? offline,
        TimeSpan timeout,
        Func<RunningApp, CancellationToken, Task<IInspectedApp>> connect,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        path = Path.GetFullPath(path);
        if (!File.Exists(path))
        {
            throw new AppStartException($"There is no file {path}. Give the path of a program or of a .csproj.");
        }

        var id = Guid.NewGuid().ToString("N");
        var start = CreateStartInfo(path, arguments, configuration, offline);
        start.Environment[RunningApp.StartVariable] = id;
        start.Environment[RunningApp.FolderVariable] = folder;
        AppProcess started;
        try
        {
            started = new AppProcess(folder, Process.Start(start)!, arguments);
        }
        catch (Win32Exception exception)
        {
            throw new AppStartException($"{path} cannot be started: {exception.Message}");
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
                        if (offline is not null && app.Offline is null)
                        {
                            throw new AppStartException("The app has opened a window, and was stopped: it cannot run offline. A native program cannot, and one whose build turns start hooks off (StartupHookSupport). Start its project or its .dll in Debug.");
                        }

                        if (await HasPictureAsync(app, connect, end.Token).ConfigureAwait(false))
                        {
                            started.SetApp(app);
                            isKept = true;
                            return started;
                        }
                    }
                    else if (started._code.Task.IsCompleted)
                    {
                        // The last lines come after the end.
                        await started._wholeEnd.WaitAsync(end.Token).ConfigureAwait(false);
                        var code = await started._code.Task.ConfigureAwait(false);
                        if (offline is not null && started.GetLines().Contains($"'{StartupHook.Name}'", StringComparison.Ordinal))
                        {
                            throw new AppStartException($"The app cannot run offline, because this build of it has no package {StartupHook.Name}. Reference it and call McpEndpoint.Start, or start the Debug configuration. Its last lines:\n{started.GetOutput()}");
                        }

                        throw new AppStartException(string.Create(CultureInfo.InvariantCulture, $"The program has ended with the code {code} before it has shown anything. Its last lines:\n{started.GetOutput()}"));
                    }

                    await Task.Delay(50, end.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (end.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                throw new AppStartException(string.Create(CultureInfo.InvariantCulture, $"The app has shown nothing after {timeout.TotalSeconds} seconds, and was stopped. Does it call McpEndpoint.Start in this configuration? Its last lines:\n{started.GetOutput()}"));
            }
        }
        finally
        {
            if (!isKept)
            {
                if (RunningApp.Find(folder).FirstOrDefault(app => app.StartedAs == id) is { } app)
                {
                    started.SetApp(app);
                }

                await started.StopAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>Waits until a process has ended.</summary>
    /// <returns>Whether it has. Otherwise it goes on.</returns>
    public static async Task<bool> WaitForEndAsync(int processId, CancellationToken cancellationToken)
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

    /// <summary>Gets the last lines that it has written.</summary>
    public string GetLines()
    {
        lock (_lines)
        {
            return string.Join('\n', _lines);
        }
    }

    /// <summary>Gets the last lines for a message.</summary>
    public string GetOutput() => GetLines() is { Length: > 0 } lines ? lines : "(none)";

    /// <summary>
    /// Finds out whether the application has ended, and with which code. Its endpoint is gone first, then its process. This process hears of the code a moment
    /// later, and the last lines come after that, so it waits for all of them.
    /// </summary>
    /// <returns>The end, or <see langword="null"/> while the application runs.</returns>
    public async Task<AppEnd?> FindEndAsync(CancellationToken cancellationToken)
    {
        if (IsAppRunning)
        {
            if (_goesOnAlone || RunningApp.Find(_folder).Any(app => app.Instance == App.Instance))
            {
                return null;
            }

            if (!await WaitForEndAsync(App.ProcessId, cancellationToken).ConfigureAwait(false))
            {
                // It has only closed its endpoint. Nobody waits for it again.
                _goesOnAlone = true;
                return null;
            }
        }

        try
        {
            // What it has started can keep its output open. Then the lines until now have to do.
            await _wholeEnd.WaitAsync(s_endTime, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
        }

        lock (_lock)
        {
            // The code of a starter that waits, such as "dotnet run", is that of the application.
            return new AppEnd(_isOnlyStarter || !_code.Task.IsCompletedSuccessfully ? null : _code.Task.Result);
        }
    }

    /// <summary>Ends the process, those that it has started, and the application, also when the process between them has ended before.</summary>
    /// <returns>Whether the process and the application have ended.</returns>
    public async Task<bool> StopAsync()
    {
        Kill(_process);
        var hasEnded = _code.Task.IsCompleted || await WaitForEndAsync(_processId, CancellationToken.None).ConfigureAwait(false);
        if (App is { } app && app.ProcessId != _processId && IsAppRunning)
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

        return hasEnded;
    }

    private void SetApp(RunningApp app)
    {
        lock (_lock)
        {
            App = app;
            _isOnlyStarter = _code.Task.IsCompleted && app.IsRunning();
        }
    }

    /// <summary>Keeps the code of the process that was started. When the application goes on without it, this is not the code of the application.</summary>
    private void End()
    {
        lock (_lock)
        {
            if (_code.Task.IsCompleted)
            {
                return;
            }

            _isOnlyStarter = IsAppRunning;
            _code.SetResult(_process.ExitCode);
        }
    }

    /// <summary>Waits for the end of the process and of its output, and then lets it go. Nobody else does this, because others can ask about it at any time.</summary>
    private async Task WaitForWholeEndAsync()
    {
        await _process.WaitForExitAsync().ConfigureAwait(false);
        End();
        _process.Dispose();
    }

    private static ProcessStartInfo CreateStartInfo(string path, IReadOnlyList<string> arguments, string? configuration, OfflineOptions? offline)
    {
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

            if (offline is not null)
            {
                // For the app, and not for the program that builds it.
                start.ArgumentList.Add("-e");
                start.ArgumentList.Add($"{StartupHook.HooksVariable}={StartupHook.Hooks}");
            }

            start.ArgumentList.Add("--");
        }
        else
        {
            if (extension.Equals(".dll", StringComparison.OrdinalIgnoreCase))
            {
                start.FileName = "dotnet";
                start.ArgumentList.Add(path);
            }

            if (offline is not null)
            {
                start.Environment[StartupHook.HooksVariable] = StartupHook.Hooks;
            }
        }

        if (offline is not null)
        {
            start.Environment[StartupHook.OptionsVariable] = offline.Write();
        }

        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        return start;
    }

    /// <summary>Gets whether an application has drawn something. One that starts is not ready, does not answer yet, or ends at this moment.</summary>
    private static async Task<bool> HasPictureAsync(RunningApp app, Func<RunningApp, CancellationToken, Task<IInspectedApp>> connect, CancellationToken cancellationToken)
    {
        try
        {
            var inspected = await connect(app, cancellationToken).ConfigureAwait(false);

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
        catch (Exception exception) when (exception is JsonRpcException or IOException)
        {
            return false;
        }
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

/// <summary>The end of an application.</summary>
/// <param name="Code">The code of its process, or <see langword="null"/> when nobody knows it, because the program that has started it was gone before.</param>
internal sealed record AppEnd(int? Code);

/// <summary>An application did not start. The message says why, and what it has written.</summary>
internal sealed class AppStartException(string message) : Exception(message);

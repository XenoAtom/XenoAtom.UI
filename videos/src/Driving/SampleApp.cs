// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Mcp;

namespace Videos.Driving;

/// <summary>A sample that runs, with its window, and that this tool uses through its endpoint for agents.</summary>
internal sealed class SampleApp : IAsyncDisposable
{
    private static readonly TimeSpan s_startTime = TimeSpan.FromSeconds(30);

    private readonly Process _process;
    private readonly RunningApp _app;
    private readonly JsonRpcConnection _connection;

    private SampleApp(Process process, RunningApp app, JsonRpcConnection connection, string window)
    {
        (_process, _app, _connection, Window) = (process, app, connection, window);
        Client = connection.GetClient<IInspectedApp>();
    }

    /// <summary>Gets what the app can be asked. What is done with it shows no pointer, and takes no time.</summary>
    public IInspectedApp Client { get; }

    /// <summary>Gets the node of its first window.</summary>
    public string Window { get; }

    /// <summary>Gets the window for the system.</summary>
    public nint WindowHandle
    {
        get
        {
            _process.Refresh();
            return _process.MainWindowHandle;
        }
    }

    /// <summary>Gets the names of the samples that have a program.</summary>
    public static IEnumerable<string> Names => Directory.EnumerateDirectories(Path.Join(Folders.Root, "src", "Demos")).Select(static folder => Path.GetExtension(folder)[1..]);

    /// <summary>Gets the program of a sample. It is that of the package, which has an endpoint for agents in Release.</summary>
    public static string GetProgram(string name)
    {
        var project = $"XenoAtom.UI.Demo.{name}";
        return Path.Join(Folders.Root, "src", "Demos", project, "bin", "Release", "net11.0", OperatingSystem.IsWindows() ? project + ".exe" : project);
    }

    /// <summary>Starts the sample of a scenario.</summary>
    public static Task<SampleApp> StartAsync(Scenario scenario, CancellationToken cancellationToken)
    {
        if (scenario.Folder is { } folder)
        {
            Folders.Clear(folder);
        }

        return StartAsync(scenario.App, scenario.Arguments, scenario.Size, cancellationToken);
    }

    /// <summary>Starts a sample, waits for its window, and gives it a size.</summary>
    /// <param name="name">The name, such as <c>Gallery</c>.</param>
    /// <param name="arguments">Its arguments.</param>
    /// <param name="size">The size of its window, in its units.</param>
    /// <param name="cancellationToken">Ends the start.</param>
    public static async Task<SampleApp> StartAsync(string name, IEnumerable<string> arguments, (int Width, int Height) size, CancellationToken cancellationToken)
    {
        var program = GetProgram(name);
        if (!File.Exists(program))
        {
            throw new VideosException($"{program} is not there. Run the command build first.");
        }

        var id = Guid.NewGuid().ToString("N");
        var start = ProcessRunner.CreateStart(program, [.. arguments, "--agent", "--wait"]);
        start.Environment[RunningApp.StartVariable] = id;
        var process = ProcessRunner.Start(start);
        var output = process.ReadAllTextAsync(CancellationToken.None);
        JsonRpcConnection? connection = null;
        try
        {
            using var end = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            end.CancelAfter(s_startTime);
            RunningApp? app;
            while ((app = RunningApp.Find(RunningApp.DefaultFolder).FirstOrDefault(app => app.StartedAs == id)) is null)
            {
                if (process.HasExited)
                {
                    var (text, error) = await output;
                    throw new VideosException($"{name} has ended at once:\n{ProcessRunner.GetEnd(error + text)}");
                }

                await Task.Delay(50, end.Token);
            }

            connection = await app.ConnectAsync(end.Token);
            var client = connection.GetClient<IInspectedApp>();
            await client.IntroduceAsync(new AgentRequest("videos", IsPerson: true), end.Token);
            NodePage tree;
            while ((tree = await client.GetTreeAsync(new TreeQuery(MaxNodes: 1, HasSemantics: true), end.Token)).Windows is not { Count: > 0 })
            {
                await Task.Delay(50, end.Token);
            }

            var window = tree.Windows[0].Window;
            await client.LookAsync(new LookRequest(window, Width: size.Width, Height: size.Height), end.Token);
            return new SampleApp(process, app, connection, window);
        }
        catch (Exception exception)
        {
            if (connection is not null)
            {
                await connection.DisposeAsync();
            }

            Kill(process);
            throw exception is OperationCanceledException && !cancellationToken.IsCancellationRequested ? new VideosException($"{name} has not opened a window after {s_startTime.TotalSeconds} seconds.", exception) : exception;
        }
    }

    /// <summary>Connects somebody who has a pointer, with a name and a color of its own.</summary>
    public async Task<JsonRpcConnection> ConnectAsync(string name, CancellationToken cancellationToken)
    {
        var connection = await _app.ConnectAsync(cancellationToken);
        try
        {
            await connection.GetClient<IInspectedApp>().IntroduceAsync(new AgentRequest(name), cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    /// <summary>Takes a picture of the window with its pointers, without the screen.</summary>
    public async Task TakePictureAsync(string path, CancellationToken cancellationToken)
    {
        await using var file = File.Create(path);
        await foreach (var part in Client.CaptureAsync(new CaptureRequest(Window, MaxPixels: 4_000_000, HasPointers: true), cancellationToken))
        {
            await file.WriteAsync(part.Data, cancellationToken);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _connection.DisposeAsync();
        Kill(_process);
    }

    private static void Kill(Process process)
    {
        // The samples with something to keep play it in memory, so nothing is lost.
        if (!process.HasExited)
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit(3000);
        }

        process.Dispose();
    }
}

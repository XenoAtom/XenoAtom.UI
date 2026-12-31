// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.CompilerServices;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp.Agents;
using XenoAtom.UI.Mcp.Offline;

namespace XenoAtom.UI.Mcp;

/// <summary>Lets an agent see and drive an application while it runs. Use it during development, and not in what users get.</summary>
/// <remarks>
/// <code>
/// #if DEBUG
/// McpEndpoint.Start(Application.Current);
/// #endif
/// </code>
/// Nothing listens before this call. The pipe has a random name and is for the same user only. There is no network port.
/// </remarks>
public sealed class McpEndpoint : IDisposable
{
    // One for an agent, and some for others such as an inspector. The next one waits.
    private const int MaxConnections = 8;

    // So long can an application that ends wait for those who follow it, and then for its connections to close. Both take some milliseconds. Nobody can hold it open for longer.
    private static readonly TimeSpan s_lastTime = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan s_closeTime = TimeSpan.FromMilliseconds(200);

    // Hot reload runs the function that starts it again.
    private static readonly ConditionalWeakTable<Application, McpEndpoint> s_endpoints = [];

    // When an application that ends stops waiting, in milliseconds of the computer. All its connections share it.
    private static readonly ConditionalWeakTable<Application, StrongBox<long>> s_waits = [];

    // The id of each application that serves a connection of somebody else. All of them tell the same one.
    private static readonly ConditionalWeakTable<Application, string> s_instances = [];

    private readonly CancellationTokenSource _end = new();
    private readonly Application _application;
    private readonly string _file;
    private readonly Task[] _listening;

    // Who creates a pipe or removes its file has it.
    private readonly Lock _pipeLock = new();
    private readonly List<InspectedApp> _readers = [];
    private int _isDisposed;

    private McpEndpoint(Application application, McpEndpointOptions options)
    {
        _application = application;
        using var process = Process.GetCurrentProcess();
        App = new RunningApp(
            Guid.NewGuid().ToString("N"),
            GetName(application),
            process.Id,
            process.StartTime.ToUniversalTime(),
            PipeFile.CreateName(),
            GetProgram(),
            Environment.GetEnvironmentVariable(RunningApp.StartVariable),
            (application.WindowLoop.Platform as OfflinePlatform)?.Offline);

        var pipes = new List<NamedPipeServerStream>();
        try
        {
            // The pipe is there before the file that names it.
            for (var i = 0; i < MaxConnections; i++)
            {
                pipes.Add(CreatePipe());
            }

            _file = App.Write(options.Folder ?? RunningApp.DefaultFolder);
        }
        catch
        {
            foreach (var pipe in pipes)
            {
                pipe.Dispose();
            }

            PipeFile.Delete(App.Pipe);
            throw;
        }

        application.Ended += OnEnded;
        _listening = [.. pipes.Select(pipe => Task.Run(() => ListenAsync(pipe, options)))];
    }

    /// <summary>Gets what others read about this application.</summary>
    public RunningApp App { get; }

    /// <summary>Opens a pipe for the same user, and writes the file by which a tool finds it. It ends with the application.</summary>
    /// <param name="application">The application.</param>
    /// <returns>The endpoint. <see cref="Dispose"/> closes it earlier.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="application"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    /// <exception cref="IOException">The pipe or the file cannot be created.</exception>
    public static McpEndpoint Start(Application application) => Start(application, new McpEndpointOptions());

    /// <summary>Opens a pipe for the same user, and writes the file by which a tool finds it. It ends with the application.</summary>
    /// <param name="application">The application.</param>
    /// <param name="options">How it works. When the application has an endpoint already, it goes on with its own options.</param>
    /// <returns>The endpoint: the one that is there, or a new one. <see cref="Dispose"/> closes it earlier.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    /// <exception cref="IOException">The pipe or the file cannot be created.</exception>
    public static McpEndpoint Start(Application application, McpEndpointOptions options)
    {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(options);
        application.Dispatcher.VerifyAccess();
        if (s_endpoints.TryGetValue(application, out var endpoint) && Volatile.Read(ref endpoint._isDisposed) == 0)
        {
            return endpoint;
        }

        endpoint = new McpEndpoint(application, options);
        (_, _) = (MessageLog.Get(application), AgentDesk.Get(application));
        s_endpoints.AddOrUpdate(application, endpoint);
        return endpoint;
    }

    /// <summary>Serves one reader over a connection that somebody else has opened. No pipe and no file is created.</summary>
    /// <param name="application">The application.</param>
    /// <param name="transport">The connection. It belongs to the result from now on.</param>
    /// <returns>The connection, which runs. It ends with the application, or when it is disposed.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public static JsonRpcConnection Serve(Application application, IJsonRpcTransport transport) => Serve(application, transport, new McpEndpointOptions());

    /// <summary>Serves one reader over a connection that somebody else has opened. No pipe and no file is created.</summary>
    /// <param name="application">The application.</param>
    /// <param name="transport">The connection. It belongs to the result from now on.</param>
    /// <param name="options">How it works.</param>
    /// <returns>The connection, which runs. It ends with the application, or when it is disposed.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public static JsonRpcConnection Serve(Application application, IJsonRpcTransport transport, McpEndpointOptions options)
    {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(options);
        application.Dispatcher.VerifyAccess();
        _ = MessageLog.Get(application);
        var (connection, reader) = Connect(application, transport, options, GetInstance(application));

        // The UI thread runs both, so the application cannot end in between.
        application.Ended += Close;
        connection.Closed.Register(() =>
        {
            try
            {
                application.Dispatcher.Post(() => application.Ended -= Close);
            }
            catch (InvalidOperationException)
            {
                // The application has ended.
            }
        });
        return connection;

        void Close()
        {
            WaitForLast(application, reader.WaitForLastAsync());
            _ = connection.CloseAsync();
        }
    }

    /// <summary>Gets the id of a run. A pipe has it from its file, and an application that has one tells no other.</summary>
    private static string GetInstance(Application application)
        => s_endpoints.TryGetValue(application, out var endpoint) ? endpoint.App.Instance : s_instances.GetValue(application, static _ => Guid.NewGuid().ToString("N"));

    /// <summary>Closes the pipe with all connections, and removes the file.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _isDisposed, 1) == 0)
        {
            RunningApp.Delete(_file);
            _end.Cancel();
            lock (_pipeLock)
            {
                PipeFile.Delete(App.Pipe);
            }
        }
    }

    /// <summary>Who follows the application gets its last moment. After this the process can end at any time.</summary>
    private void OnEnded()
    {
        Task last;
        lock (_readers)
        {
            last = Task.WhenAll([.. _readers.Select(static reader => reader.WaitForLastAsync())]);
        }

        WaitForLast(_application, last);
        Dispose();
        Task.WaitAll(_listening, s_closeTime);
    }

    /// <summary>Waits for a reader. All of them read at the same time, so the limit is one for the application and not one for each.</summary>
    private static void WaitForLast(Application application, Task last)
    {
        var end = s_waits.GetValue(application, static _ => new StrongBox<long>(Environment.TickCount64 + (long)s_lastTime.TotalMilliseconds)).Value;
        last.Wait((int)Math.Max(0, end - Environment.TickCount64));
    }

    internal static string GetName(Application application) => application.Info.Name ?? AppDomain.CurrentDomain.FriendlyName;

    /// <summary>An app that is not native can run in the process of dotnet, whose path says nothing.</summary>
    private static string GetProgram()
        => Environment.ProcessPath is { } path && !Path.GetFileNameWithoutExtension(path).Equals("dotnet", StringComparison.OrdinalIgnoreCase)
            ? path
            : Path.Combine(AppContext.BaseDirectory, AppDomain.CurrentDomain.FriendlyName + ".dll");

    private static (JsonRpcConnection Connection, InspectedApp Reader) Connect(Application application, IJsonRpcTransport transport, McpEndpointOptions options, string instance)
    {
        var connection = new JsonRpcConnection(transport);
        var desk = AgentDesk.Get(application);
        var agent = desk.Join();
        var reader = new InspectedApp(application, options, instance, agent);
        connection.Serve<IInspectedApp>(reader);
        connection.Closed.Register(() => desk.Leave(agent));
        Listen(application, connection);
        connection.Start();
        return (connection, reader);
    }

    /// <summary>The application writes down its frames and changes only while somebody is there who can ask.</summary>
    private static void Listen(Application application, JsonRpcConnection connection)
    {
        IDisposable? frames = null, changes = null;
        try
        {
            application.Dispatcher.Post(() =>
            {
                var inspector = AppInspector.Get(application);
                frames = inspector.Frames.Listen();
                changes = inspector.Changes.Listen();
            });
        }
        catch (InvalidOperationException)
        {
            // The application has ended. The connection ends too.
            return;
        }

        connection.Closed.Register(() => _ = RunLastAsync(application, () =>
        {
            frames?.Dispose();
            changes?.Dispose();
        }));
    }

    /// <summary>Takes something back on the UI thread, or here when the application has ended and has no such thread any more.</summary>
    /// <param name="application">The application.</param>
    /// <param name="action">It does not need the UI thread, and can run twice.</param>
    internal static async Task RunLastAsync(Application application, Action action)
    {
        try
        {
            await application.Dispatcher.InvokeAsync(action).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is InvalidOperationException or OperationCanceledException)
        {
            action();
        }
    }

    private NamedPipeServerStream CreatePipe() => new(App.Pipe, PipeDirection.InOut, MaxConnections, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

    private async Task ListenAsync(NamedPipeServerStream pipe, McpEndpointOptions options)
    {
        while (true)
        {
            try
            {
                await using (pipe.ConfigureAwait(false))
                {
                    await pipe.WaitForConnectionAsync(_end.Token).ConfigureAwait(false);
                    var (connection, reader) = Connect(_application, new JsonRpcStreamTransport(pipe, pipe, JsonRpcFraming.ContentLength), options, App.Instance);
                    lock (_readers)
                    {
                        _readers.Add(reader);
                    }

                    await using (connection.ConfigureAwait(false))
                    {
                        await connection.Completion.WaitAsync(_end.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                    }

                    lock (_readers)
                    {
                        _readers.Remove(reader);
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or OperationCanceledException or UnauthorizedAccessException)
            {
                // The reader has gone before it was served, or it is another user. The next one can come.
            }

            try
            {
                lock (_pipeLock)
                {
                    if (_end.IsCancellationRequested)
                    {
                        return;
                    }

                    pipe = CreatePipe();
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return;
            }
        }
    }
}

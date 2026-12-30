// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>An app that somebody looks at. It has a thread of its own, as an app in another process has.</summary>
internal sealed class WatchedApp : IDisposable
{
    private readonly BlockingCollection<Action> _work = [];
    private readonly Thread _thread;
    private readonly McpEndpointOptions _options;
    private TestApplication _app = null!;
    private volatile bool _runsClock;

    public WatchedApp(string name, Func<Window> create, bool isReadOnly = false)
    {
        _options = new McpEndpointOptions { IsReadOnly = isReadOnly, Patience = TimeSpan.FromSeconds(2) };
        Info = new RunningApp(Guid.NewGuid().ToString("N"), name, 4711, default, "none", $"/apps/{name}");
        using var isReady = new ManualResetEventSlim();
        _thread = new Thread(() =>
        {
            using (_app = new TestApplication(create))
            {
                isReady.Set();
                var last = Stopwatch.GetTimestamp();
                while (!_work.IsCompleted)
                {
                    if (_work.TryTake(out var action, 1))
                    {
                        action();
                    }

                    var now = Stopwatch.GetTimestamp();
                    if (RunsClock)
                    {
                        _app.Advance(Stopwatch.GetElapsedTime(last, now));
                    }

                    last = now;
                    _app.Turn();
                }
            }
        }) { IsBackground = true, Name = $"UI of {name}" };
        _thread.Start();
        Assert.IsTrue(isReady.Wait(TimeSpan.FromSeconds(15)), "The app did not start.");
    }

    public RunningApp Info { get; }

    /// <summary>Gets or sets whether its clock goes with the real time, as that of an app does that somebody uses.</summary>
    public bool RunsClock { get => _runsClock; set => _runsClock = value; }

    /// <summary>Does something on the thread of the app.</summary>
    public T Do<T>(Func<TestApplication, T> action)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _work.Add(() =>
        {
            try
            {
                done.SetResult(action(_app));
            }
            catch (Exception exception)
            {
                done.SetException(exception);
            }
        });
        return done.Task.WaitAsync(TimeSpan.FromSeconds(15)).GetAwaiter().GetResult();
    }

    public void Do(Action<TestApplication> action) => Do(app =>
    {
        action(app);
        return 0;
    });

    /// <summary>Lets the UI thread work until somebody ends it.</summary>
    public IDisposable Hang()
    {
        var end = new ManualResetEventSlim();
        _work.Add(() => end.Wait(TimeSpan.FromSeconds(30)));
        return new Hanging(end);
    }

    /// <summary>Opens a connection, as the pipe does.</summary>
    public JsonRpcConnection Connect()
    {
        var (one, two) = JsonRpcMemoryTransport.CreatePair();
        Do(app =>
        {
            McpEndpoint.Serve(app.Application, one, _options);
        });
        var connection = new JsonRpcConnection(two);
        connection.Start();
        return connection;
    }

    public void Dispose()
    {
        if (!_work.IsAddingCompleted)
        {
            _work.CompleteAdding();
            Assert.IsTrue(_thread.Join(TimeSpan.FromSeconds(15)), "The app did not end.");
        }
    }

    private sealed class Hanging(ManualResetEventSlim end) : IDisposable
    {
        public void Dispose() => end.Set();
    }
}

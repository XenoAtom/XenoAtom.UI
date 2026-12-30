// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>An app on a thread of its own with a clock that goes, and a test that reaches it only over memory.</summary>
internal sealed class RemoteHost : IDisposable
{
    private readonly Thread _thread;
    private volatile bool _isEnding;
    private Exception? _failure;

    public RemoteHost(Func<Window> create, TestOptions? options = null)
    {
        var (one, two) = JsonRpcMemoryTransport.CreatePair();
        _thread = new Thread(() =>
        {
            try
            {
                using var app = new TestApplication(create, options ?? new TestOptions());
                var endpoint = McpEndpoint.Serve(app.Application, one, new McpEndpointOptions());
                var start = Stopwatch.GetTimestamp();
                var time = TimeSpan.Zero;
                while (!_isEnding && app.IsRunning)
                {
                    var now = Stopwatch.GetElapsedTime(start);
                    app.Advance(now - time);
                    time = now;
                    Thread.Sleep(1);
                }

                endpoint.DisposeAsync().AsTask().Wait();
            }
            catch (Exception exception)
            {
                _failure = exception;
                one.DisposeAsync().AsTask().Wait();
            }
        });
        _thread.Start();
        App = RemoteApplication.Connect(two);
    }

    public RemoteApplication App { get; }

    public void Dispose()
    {
        App.Dispose();
        _isEnding = true;
        _thread.Join();
        Assert.IsNull(_failure, _failure?.ToString());
    }
}

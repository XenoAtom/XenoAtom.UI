// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Json;
using ModelContextProtocol.Protocol;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Mcp.Server;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>An app in the test, the endpoint over memory, and the tools on it. The thread of the test is the UI thread, so it runs the app while it waits.</summary>
internal sealed class ToolScope : IInspectedApps, IDisposable
{
    private readonly JsonRpcConnection _endpoint;
    private readonly JsonRpcConnection _reader;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "XenoAtom.UI.Mcp.Tests", Guid.NewGuid().ToString("N"));

    private bool _hasEnded;

    /// <summary>Creates one whose app waits at its end until all who follow it have the rest, also on a busy computer.</summary>
    public ToolScope(Func<Window> create) : this(create, new McpEndpointOptions { LastTime = TimeSpan.FromSeconds(20) })
    {
    }

    /// <summary>Creates one for a test in which everything moves as for a user.</summary>
    public ToolScope(Func<Window> create, TestOptions test) : this(create, new McpEndpointOptions { LastTime = TimeSpan.FromSeconds(20) }, test)
    {
    }

    public ToolScope(Func<Window> create, McpEndpointOptions options) : this(create, options, new TestOptions())
    {
    }

    private ToolScope(Func<Window> create, McpEndpointOptions options, TestOptions test)
    {
        // As in each real app, the windows have a thread of their own. A test on one thread does not see that this one uses what belongs to the other.
        App = new TestApplication(create, test with { Threads = TestThreads.Two });
        var (one, two) = JsonRpcMemoryTransport.CreatePair();
        _endpoint = McpEndpoint.Serve(App.Application, one, options);
        _reader = new JsonRpcConnection(two);
        _reader.Start();
        Client = _reader.GetClient<IInspectedApp>();
        Tools = new UITools(this, _folder);
    }

    public TestApplication App { get; }

    public IInspectedApp Client { get; }

    /// <summary>Gets a client for calls that the contract does not have.</summary>
    public JsonRpcDynamicClient Reader => new(_reader);

    public UITools Tools { get; }

    /// <summary>Gets or sets whether time passes for the app while a call runs, so that what moves comes to its end. Otherwise the clock stands still.</summary>
    public bool RunsClock { get; init; }

    /// <summary>Ends the app. The tools stay, and get no answer from it any more.</summary>
    public void EndApp()
    {
        _hasEnded = true;
        App.Dispose();
    }

    /// <summary>Runs the app until the task has ended.</summary>
    public T Wait<T>(Task<T> task)
    {
        var end = Environment.TickCount64 + 15_000;
        while (!task.IsCompleted)
        {
            Assert.IsLessThan(end, Environment.TickCount64, "The call did not end.");
            if (RunsClock && !_hasEnded)
            {
                App.Advance(TimeSpan.FromMilliseconds(16));
            }

            if (!_hasEnded)
            {
                App.Turn();
            }

            Thread.Sleep(1);
        }

        return task.GetAwaiter().GetResult();
    }

    public CallToolResult CallRaw(string tool, string arguments)
    {
        using var json = JsonDocument.Parse(arguments);
        var values = json.RootElement.EnumerateObject().ToDictionary(static property => property.Name, static property => property.Value.Clone());
        return Wait(Tools.CallAsync(tool, values, CancellationToken.None))!;
    }

    public string Call(string tool, string arguments)
    {
        var result = CallRaw(tool, arguments);
        Assert.AreNotEqual(true, result.IsError, GetText(result));
        return GetText(result);
    }

    public string CallWithError(string tool, string arguments)
    {
        var result = CallRaw(tool, arguments);
        Assert.AreEqual(true, result.IsError, GetText(result));
        return GetText(result);
    }

    public static string GetText(CallToolResult result) => string.Join('\n', result.Content.OfType<TextContentBlock>().Select(static block => block.Text));

    public Task<IReadOnlyList<InspectedAppEntry>> ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<InspectedAppEntry>>([new InspectedAppEntry("1", "Test")]);

    public Task<IInspectedApp> ConnectAsync(string key, CancellationToken cancellationToken) => Task.FromResult(Client);

    public void Dispose()
    {
        _ = _reader.DisposeAsync().AsTask();
        _ = _endpoint.DisposeAsync().AsTask();
        App.Dispose();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }
}

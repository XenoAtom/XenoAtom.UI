// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Json;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Mcp.Server;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>An app and a tool of two versions. The build compares the contract with its file, so here is only what happens beyond it.</summary>
[TestClass]
public class VersionTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void AnAppTellsItsVersion()
    {
        using var scope = new ToolScope(() => new Window("Test") { Content = new TextBlock("Hello") });
        Assert.AreEqual(JsonRpcContract<IInspectedApp>.Info.Minor, scope.Wait(scope.Client.GetInfoAsync()).Version);
    }

    [TestMethod]
    public async Task AnOlderAppIsToldAsSuch()
    {
        // It serves nothing at all, so it knows no call.
        var (one, two) = JsonRpcMemoryTransport.CreatePair();
        await using var app = new JsonRpcConnection(one);
        app.Start();
        await using var reader = new JsonRpcConnection(two);
        reader.Start();
        var tools = new UITools(new OneApp(reader.GetClient<IInspectedApp>()), Path.GetTempPath());
        var result = await tools.CallAsync("ui_messages", new Dictionary<string, JsonElement>(), TestContext.CancellationToken);
        Assert.AreEqual(true, result!.IsError);
        Assert.Contains("older than this tool", ToolScope.GetText(result));
    }

    [TestMethod]
    public async Task AMemberThatAnAppDoesNotKnowIsRefused()
    {
        // This is why a member that comes later is only sent when somebody uses it.
        using var scope = new ToolScope(() => new Window("Test") { Content = new TextBlock("Hello") });
        var call = scope.Reader.CallAsync(new JsonRpcDynamicMethod("xenoatom.ui.app/getTree"), JsonElement.Parse("""{ "query": { "later": 1 } }"""), TestContext.CancellationToken);
        var exception = await Assert.ThrowsExactlyAsync<JsonRpcException>(() => call);
        Assert.AreEqual(JsonRpcErrorCodes.InvalidParams, exception.Code);
    }

    private sealed class OneApp(IInspectedApp app) : IInspectedApps
    {
        public Task<IReadOnlyList<InspectedAppEntry>> ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<InspectedAppEntry>>([new InspectedAppEntry("1", "Test")]);

        public Task<IInspectedApp> ConnectAsync(string key, CancellationToken cancellationToken) => Task.FromResult(app);
    }
}

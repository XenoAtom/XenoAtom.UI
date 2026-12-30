// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Reflection;
using System.Text.Json;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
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

    /// <summary>The names that are known still count, and a number is no name.</summary>
    [TestMethod]
    public void ANewerNameDoesNotHideTheOthers()
    {
        Assert.IsFalse(EnumNames.TryParseFlags<SemanticActions>("Press, Blink", out var actions));
        Assert.AreEqual(SemanticActions.Press, actions);
        Assert.IsTrue(EnumNames.TryParseFlags("shift, Control", out KeyModifiers modifiers));
        Assert.AreEqual(KeyModifiers.Shift | KeyModifiers.Control, modifiers);
        Assert.IsFalse(EnumNames.TryParseFlags<KeyModifiers>(" 1024", out _));
        Assert.IsFalse(EnumNames.TryParse<Key>(" 999", out _));
        Assert.IsFalse(EnumNames.TryParse<Key>("A, B", out _));
    }

    /// <summary>The app has done it, so the tool must not fail, although it cannot write a step for it.</summary>
    [TestMethod]
    public void ANewerActionIsDone()
    {
        const string Window = "XenoAtom.UI.Mcp.Tests.VersionTests.CreateWindow()";
        using var scope = new ToolScope(CreateWindow) { RunsClock = true };
        var app = DispatchProxy.Create<IInspectedApp, NewerApp>();
        ((NewerApp)app).App = scope.Client;
        var tools = new UITools(new OneApp(app), Path.GetTempPath());
        Assert.Contains("Done.", Call("ui_act", """{ "node": "#go", "action": "blink" }"""));
        Assert.Contains("// The action blink", Call("ui_test", $$"""{ "window": "{{Window}}" }"""));

        string Call(string tool, string arguments)
        {
            using var json = JsonDocument.Parse(arguments);
            var values = json.RootElement.EnumerateObject().ToDictionary(static property => property.Name, static property => property.Value.Clone());
            return ToolScope.GetText(scope.Wait(tools.CallAsync(tool, values, TestContext.CancellationToken))!);
        }
    }

    public static Window CreateWindow() => new("Test") { Content = new Button("Go").Id("go") };

    /// <summary>An app with an action that this version does not have.</summary>
    public class NewerApp : DispatchProxy
    {
        internal IInspectedApp App { get; set; } = null!;

        protected override object? Invoke(MethodInfo? method, object?[]? arguments) => arguments is [ActRequest { Action: "blink" }, ..]
            ? Task.FromResult(new ActResult(IsDone: true, IsQuiet: true, "1", "1", [], OmittedChanges: 0, IsSecret: false))
            : method!.Invoke(App, arguments);
    }

    private sealed class OneApp(IInspectedApp app) : IInspectedApps
    {
        public Task<IReadOnlyList<InspectedAppEntry>> ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<InspectedAppEntry>>([new InspectedAppEntry("1", "Test")]);

        public Task<IInspectedApp> ConnectAsync(string key, CancellationToken cancellationToken) => Task.FromResult(app);
    }
}

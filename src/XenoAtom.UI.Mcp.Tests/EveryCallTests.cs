// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Reflection;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Mcp.Server;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>What a person can do in the inspector, an agent can do with the tools. Both have only the calls of the contract.</summary>
[TestClass]
public class EveryCallTests
{
    /// <summary>Calls that no tool needs, each with the reason. There is none today.</summary>
    private static readonly Dictionary<string, string> s_withoutTool = [];

    [TestMethod]
    public void EachCallOfTheEndpointHasATool()
    {
        using var scope = new ToolScope(static () => new Window("Test") { Width = 200, Height = 100, Content = new VStack(new Button("Click") { Id = "click" }, new CellGrid(CellSource.Create(2, 2, static _ => "x")) { Id = "cells", Name = "Cells", Height = 40 }) });
        var counted = DispatchProxy.Create<IInspectedApp, CountingApp>();
        var calls = ((CountingApp)counted).Start(scope.Client);
        var folder = Path.Combine(Path.GetTempPath(), "XenoAtom.UI.Mcp.Tests", Guid.NewGuid().ToString("N"));
        var tools = new UITools(new OneApp(counted), folder);
        var used = new HashSet<string>();
        try
        {
            Call("app_list", "{}");
            Call("ui_tree", "{}");
            Call("ui_find", """{ "x": 5, "y": 5 }""");
            Call("ui_find", """{ "under_pointer": true }""");
            Call("ui_get", """{ "node": "#click" }""");
            Call("ui_cells", """{ "node": "#cells" }""");
            Call("ui_screenshot", "{}");
            Call("ui_act", """{ "node": "#click", "action": "press" }""");
            Call("ui_input", """{ "kind": "click", "node": "#click" }""");
            Call("ui_set", """{ "node": "#click", "property": "IsEnabled", "value": "false" }""");
            Call("ui_look", "{}");
            Call("ui_wait", "{}");
            Call("ui_explain", "{}");
            Call("ui_explain", """{ "frames": "all" }""");
            Call("ui_record", """{ "action": "start" }""");
            Call("ui_record", """{ "action": "texts" }""");
            Call("ui_messages", "{}");
            Call("ui_test", """{ "window": "new Window()" }""");
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        foreach (var tool in UITools.Tools)
        {
            Assert.Contains(tool.Name, used, "This test has to use the new tool.");
        }

        foreach (var method in typeof(IInspectedApp).GetMethods())
        {
            Assert.IsTrue(calls.Contains(method.Name) != s_withoutTool.ContainsKey(method.Name), $"{method.Name} needs a tool, so that an agent can do what a person can, or a reason in this test why not.");
        }

        void Call(string tool, string arguments)
        {
            using var json = System.Text.Json.JsonDocument.Parse(arguments);
            var values = json.RootElement.EnumerateObject().ToDictionary(static property => property.Name, static property => property.Value.Clone());
            var result = scope.Wait(tools.CallAsync(tool, values, CancellationToken.None))!;
            Assert.AreNotEqual(true, result.IsError, $"{tool}: {ToolScope.GetText(result)}");
            used.Add(tool);
        }
    }

    /// <summary>Gives each call to the app, and notes its name.</summary>
    public class CountingApp : DispatchProxy
    {
        private readonly HashSet<string> _calls = [];
        private IInspectedApp? _app;

        internal HashSet<string> Start(IInspectedApp app)
        {
            _app = app;
            return _calls;
        }

        protected override object? Invoke(MethodInfo? method, object?[]? arguments)
        {
            lock (_calls)
            {
                _calls.Add(method!.Name);
            }

            return method.Invoke(_app, arguments);
        }
    }

    private sealed class OneApp(IInspectedApp app) : IInspectedApps
    {
        public Task<IReadOnlyList<InspectedAppEntry>> ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<InspectedAppEntry>>([new InspectedAppEntry("1", "Test")]);

        public Task<IInspectedApp> ConnectAsync(string key, CancellationToken cancellationToken) => Task.FromResult(app);
    }
}

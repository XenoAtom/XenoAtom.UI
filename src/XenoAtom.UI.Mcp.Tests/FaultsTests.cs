// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>
/// The faults of the sample, as an agent has found them that knew neither the source nor that there are six. Each test plays the calls that have told the reason.
/// When one fails, the tools tell less than before.
/// </summary>
[TestClass]
public sealed class FaultsTests
{
    [TestMethod]
    public void ALabelDoesNotUpdate()
    {
        using var scope = Create();
        scope.Call("ui_act", $$"""{ "node": "{{Find(scope, "TextBox", "Name")}}", "action": "fill", "value": "Pier 7" }""");
        var changes = scope.Call("ui_input", $$"""{ "kind": "click", "node": "{{Find(scope, "Button", "Add")}}" }""");
        Assert.DoesNotContain("ui_messages", changes);
        Assert.Contains("+ Button \"Pier 7\"", changes);
        Assert.DoesNotContain("stations", changes);

        // What does update has a source.
        var label = Get(scope, "Text", "60 stations");
        Assert.Contains("One without ← follows nothing", label);
        Assert.DoesNotContain("←", label.Split("follows nothing")[1].Split("Source")[0]);
        Assert.Contains("  Text = 60 stations (string?, default null)\n  Source", label);
        scope.Call("ui_input", $$"""{ "kind": "click", "node": "{{Find(scope, "Button", "Lighthouse")}}" }""");
        Assert.Contains("State<String> = \"Lighthouse\"", scope.Call("ui_get", $$"""{ "node": "{{FindType(scope, "Headline")}}" }"""));
    }

    [TestMethod]
    public void AButtonStaysDisabled()
    {
        using var scope = Create();
        scope.Call("ui_input", $$"""{ "kind": "click", "node": "{{Find(scope, "Button", "Lighthouse")}}" }""");
        var button = Get(scope, "Button", "Remove");
        Assert.Contains("(Disabled)", button);
        Assert.Contains("actions Focus, Press, but not while it is turned off", button);
        Assert.Contains("MainWindow.cs", button);
        Assert.Contains("= False (reads nothing that can change)", button);
        Assert.Contains("the node is disabled", scope.Call("ui_act", $$"""{ "node": "{{Find(scope, "Button", "Remove")}}", "action": "press" }"""));
    }

    [TestMethod]
    public void ATextIsCutOff()
    {
        using var scope = Create();
        var text = Get(scope, "Text", "Each station");
        Assert.Contains("its text is cut off", text);
        Assert.Contains("Width = 300 (double, default NaN)", text);
        Assert.Contains("MaxLines = 1 (int, default 0)", text);
        Assert.DoesNotContain("its text is cut off", Get(scope, "Text", "60 stations"));
    }

    [TestMethod]
    public void AColorHasNoContrast()
    {
        using var scope = Create();

        // The others have the name of a color of the theme.
        Assert.Contains("Color = #2a2f39 (ThemeColor, default Inherited)", Get(scope, "Text", "Last reading"));
        Assert.Contains("Color = Inherited (ThemeColor)", Get(scope, "Text", "60 stations"));
    }

    [TestMethod]
    public void ALayoutRepeats()
    {
        using var scope = Create();
        Assert.Contains("ui_messages", scope.Call("ui_input", $$"""{ "kind": "click", "node": "{{Find(scope, "Button", "Harbour")}}" }"""));
        var text = scope.Call("ui_explain", "{}");
        Assert.Contains("rounds, so the layout has changed itself", text);
        Assert.Contains("Again: Measure of TextBlock", text);
        Assert.Contains("written by Arrange Headline", scope.Call("ui_messages", "{}"));
    }

    [TestMethod]
    public void AListScrollsSlowly()
    {
        using var scope = Create();
        scope.Call("ui_input", $$"""{ "kind": "wheel", "node": "{{Find(scope, "Button", "Lighthouse")}}", "delta_y": 3 }""");
        var text = scope.Call("ui_explain", """{ "lines": 200 }""");

        // All rows in one line, below the value that has woken them
        Assert.Contains(".Offset: 0, 0 → ", text);
        Assert.Contains("× Button, 4 visuals each: [", text);
        Assert.Contains(".Offset", scope.Call("ui_explain", $$"""{ "node": "{{FindType(scope, "Trace")}}" }"""));
    }

    private static ToolScope Create() => new(Stations.MainWindow.Create) { RunsClock = true };

    private static string Find(ToolScope scope, string role, string name) => ToolTests.GetNumber(scope.Call("ui_find", $$"""{ "role": "{{role}}", "name": "{{name}}" }"""));

    private static string FindType(ToolScope scope, string type) => ToolTests.GetNumber(scope.Call("ui_find", $$"""{ "type": "{{type}}" }"""));

    private static string Get(ToolScope scope, string role, string name) => scope.Call("ui_get", $$"""{ "node": "{{Find(scope, role, name)}}" }""");
}

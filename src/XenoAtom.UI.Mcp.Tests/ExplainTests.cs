// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>Why something is as it is: where a value comes from, what has led to a frame, what can be done, and that none of it tells a secret.</summary>
[TestClass]
public sealed class ExplainTests
{
    [TestMethod]
    public void AValueTellsWhereItComesFrom()
    {
        var count = new State<int>(2) { Name = "count" };
        using var scope = new ToolScope(() => new Window("Test") { Content = new VStack(new TextBlock(() => $"Clicked {count.Value} times").Id("label"), CreateLabel(count)) });
        var details = scope.Call("ui_get", """{ "node": "#label" }""");
        Assert.Contains("its layout reads\n  State<Int32> \"count\" = 2\n", details);
        Assert.Contains("  Source = function in ExplainTests.cs:", details);
        details = scope.Call("ui_get", """{ "node": "#bound" }""");
        Assert.Contains("  Text = Clicked 2 times (string?, can only be overridden)\n    ← function in ExplainTests.cs:", details);
        Assert.Contains("    ←   State<Int32> \"count\" = 2\n", details);
        Assert.DoesNotContain("← TextBlock.Text", details, "The source does not repeat the property.");
    }

    [TestMethod]
    public void AnOverrideHoldsUntilTheReset()
    {
        var count = new State<int>(2);
        using var scope = new ToolScope(() => new Window("Test") { Content = CreateLabel(count) });
        Assert.Contains("InvalidOperationException", scope.CallWithError("ui_set", """{ "node": "#bound", "property": "Text", "value": "Other" }"""));
        Assert.Contains("~ Text \"Other\"", scope.Call("ui_set", """{ "node": "#bound", "property": "Text", "value": "Other", "mode": "override" }"""));
        var details = scope.Call("ui_get", """{ "node": "#bound" }""");
        Assert.Contains("Text = Other (string?, overridden by a tool)", details);
        Assert.Contains("= \"Clicked 2 times\"", details, "What it follows without the override.");
        count.Value = 3;
        scope.App.Turn();
        Assert.Contains("\"Other\"", scope.Call("ui_tree", "{}"));
        Assert.Contains("~ Text \"Clicked 3 times\"", scope.Call("ui_set", """{ "node": "#bound", "property": "Text", "mode": "reset" }"""));
        Assert.Contains("There was no override", scope.Call("ui_set", """{ "node": "#bound", "property": "Text", "mode": "reset" }"""));
        Assert.Contains("A reset has no value", scope.CallWithError("ui_set", """{ "node": "#bound", "property": "Text", "mode": "reset", "value": "a" }"""));
        Assert.Contains("There are set, override and reset", scope.CallWithError("ui_set", """{ "node": "#bound", "property": "Text", "mode": "other" }"""));
    }

    [TestMethod]
    public void AReadOnlyEndpointTakesNoOverride()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter, new McpEndpointOptions { IsReadOnly = true });
        Assert.Contains("only lets you look", scope.CallWithError("ui_set", """{ "node": "#click", "property": "IsEnabled", "value": "false", "mode": "override" }"""));
        Assert.Contains("only lets you look", scope.CallWithError("ui_set", """{ "node": "#click", "property": "IsEnabled", "mode": "reset" }"""));
    }

    [TestMethod]
    public void WhatLiesOverANodeIsNamed()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        Assert.DoesNotContain("lies over it", scope.Call("ui_get", """{ "node": "#click" }"""));
        scope.App.Run(() => _ = new Dialog("Sure?", null, DialogButton.Ok).ShowAsync(scope.App.Window));
        scope.App.Turn();
        Assert.Contains("which lies over it", scope.Call("ui_get", """{ "node": "#click" }"""));
        Assert.Contains("lies over it, and is in the picture", ToolScope.GetText(scope.CallRaw("ui_screenshot", """{ "node": "#click" }""")));
    }

    [TestMethod]
    public void AWindowTellsItsCommands()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        scope.App.Window.Commands.Add(new Command("Save", static () => { }) { Gesture = KeyGesture.Primary(Key.S), Description = "To the disk", CanExecute = static () => false });
        var window = scope.App.Inspector.GetNode(scope.App.Window);
        var details = scope.Call("ui_get", $$"""{ "node": "{{window}}" }""");
        Assert.Contains($"commands that can be used now\n  \"Save\" Ctrl+S (Disabled), of [{window}]: To the disk", details);
        Assert.DoesNotContain("commands", scope.Call("ui_get", """{ "node": "#click" }"""));
    }

    [TestMethod]
    public void ManyCommandsLeaveRoomForTheProperties()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        for (var i = 0; i < 300; i++)
        {
            scope.App.Window.Commands.Add(new Command(new string('語', 300), static () => { }) { Description = new string('語', 300) });
        }

        var details = scope.Call("ui_get", $$"""{ "node": "{{scope.App.Inspector.GetNode(scope.App.Window)}}" }""");
        Assert.Contains("  Title = Counter", details);
        Assert.Contains(" more", details);
    }

    [TestMethod]
    public void ANodeTellsWhyItWasDrawn()
    {
        var (count, other) = (new State<int>(0) { Name = "count" }, new State<int>(0) { Name = "other" });
        using var scope = new ToolScope(() => new Window("Test")
        {
            Content = new VStack(new TextBlock(() => $"Clicked {count.Value} times").Id("label"), new TextBlock(() => $"Other {other.Value}").Id("other"), new Button("Go").Id("go").Click(() => count.Value++)),
        });
        Assert.Contains("Nothing was measured or drawn again", scope.Call("ui_explain", """{ "node": "#label" }"""));
        scope.Call("ui_act", """{ "node": "#go", "action": "press", "way": "direct" }""");
        other.Value++;
        scope.App.Turn();
        var text = scope.Call("ui_explain", """{ "node": "#label" }""");
        Assert.Contains("Press on Button #go", text);
        Assert.Contains("State<Int32> \"count\".Value: 0 → 1", text);
        Assert.Contains("Scene ", text);
        Assert.Contains("reads, and runs again when one of them changes:", text);
        Assert.Contains("\"other\"", scope.Call("ui_explain", """{ "node": "#other" }"""));
    }

    [TestMethod]
    public void TheNewestFramesHaveAPlace()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        for (var i = 0; i < 20; i++)
        {
            scope.Call("ui_act", """{ "node": "#click", "action": "press" }""");
        }

        var text = scope.Call("ui_explain", """{ "lines": 10 }""");
        Assert.Contains("→ \"Clicked 20 times\"", text);
        Assert.DoesNotContain("→ \"Clicked 1 times\"", text);
        Assert.Contains("earlier frames", text);
        Assert.Contains("→ \"Clicked 1 times\"", scope.Call("ui_explain", """{ "lines": 500 }"""));

        // The start of a frame that is too long has its cause. The press and the release of the click can have a frame of their own.
        var cut = scope.Call("ui_explain", """{ "lines": 2 }""");
        Assert.Contains("ed on Button #click", cut);
        Assert.Contains("more lines", cut);
    }

    /// <summary>While a list scrolls, the pointer goes over other rows. Those frames come last and cost nothing.</summary>
    [TestMethod]
    public void TheSlowestFrameIsToldBeforeTheNewestOnes()
    {
        ChangeEntry[] entries =
        [
            .. Enumerable.Range(1, 40).SelectMany(static i => new ChangeEntry[]
            {
                new() { Number = i * 2, Kind = ChangeKind.Input, Subject = "", Name = i == 7 ? "PointerScrolled" : $"Hover{i}" },
                new() { Number = (i * 2) + 1, Kind = ChangeKind.Scene, Subject = "Window", Scene = i, Time = TimeSpan.FromMilliseconds(i switch { 1 => 500, 7 => 80, _ => 2 }) },
            }),
        ];
        var lines = Write(20);
        Assert.IsLessThan(lines.IndexOf("Newest:"), lines.IndexOf("  PointerScrolled"));
        Assert.AreEqual("  Hover40", lines[^1]);
        Assert.DoesNotContain("  Hover1", lines, "The first frame makes the whole window, and is always slow.");
        Assert.HasCount(1, Write(200).FindAll(static line => line == "  PointerScrolled"), "When all have a place, none is there twice.");
        entries = [.. entries.Select(static entry => entry with { Time = TimeSpan.Zero })];
        Assert.DoesNotContain("  PointerScrolled", Write(20), "No frame was slow.");

        List<string> Write(int maxLines)
        {
            var lines = new List<string>();
            ExplanationWriter.WriteChanges(lines, "Newest:", [.. entries], maxLines);
            return lines;
        }
    }

    /// <summary>An agent can think for longer than the ten seconds that are the default, and a slow computer needs them for the call alone.</summary>
    [TestMethod]
    [DataRow("ui_input", """{ "kind": "click", "node": "#click" }""")]
    [DataRow("ui_act", """{ "node": "#click", "action": "press" }""")]
    [DataRow("ui_look", """{ "theme": "Aubade" }""")]
    public void TheFramesOfTheLastActionAreNotTooOld(string tool, string arguments)
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        scope.Call(tool, arguments);
        scope.App.Advance(TimeSpan.FromSeconds(100));
        Assert.Contains("groups drawn again", scope.Call("ui_explain", "{}"));

        // Who says how far gets this.
        var text = scope.Call("ui_explain", """{ "seconds": 10 }""");
        Assert.Contains("In the last 10 seconds:", text);
        Assert.DoesNotContain("groups drawn again", text);
    }

    [TestMethod]
    public void ATextFromAFunctionDoesNotLookFixed()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        var node = ToolTests.GetNumber(scope.Call("ui_find", """{ "role": "Text", "name": "Clicked" }"""));
        var text = scope.Call("ui_get", $$"""{ "node": "{{node}}" }""");
        Assert.Contains("its layout reads\n  State<Int32>", text);
        Assert.Contains("Text = Clicked 0 times (string?, read only)\n    ← the Source, which has written this text", text);
        Assert.Contains("    ← this function, which the layout runs", text);

        // It would change nothing that somebody sees.
        Assert.Contains("the Source writes the text", scope.CallWithError("ui_set", $$"""{ "node": "{{node}}", "property": "Text", "value": "Other" }"""));
        Assert.Contains("the Source writes the text", scope.CallWithError("ui_set", $$"""{ "node": "{{node}}", "property": "Text", "value": "Other", "mode": "override" }"""));
    }

    [TestMethod]
    public void ATextThatNobodyHasWrittenYetSaysSo()
    {
        using var scope = new ToolScope(static () => new Window("Test") { Content = new VStack(new TextBlock("Seen"), new TextBlock(static () => "Hidden").Id("label").IsVisible(false)) });
        var text = scope.Call("ui_get", """{ "node": "#label" }""");
        Assert.Contains("    ← the Source, which has written nothing yet", text);
        Assert.DoesNotContain("Hidden", text, "Nobody runs the function of the app to look at it.");
    }

    [TestMethod]
    public void AnInputTellsItsWay()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        scope.Call("ui_input", """{ "kind": "click", "node": "#click" }""");
        var text = scope.Call("ui_explain", "{}");
        Assert.Contains("From an input to its picture", text);
        Assert.Contains("the slowest group", text);
        Assert.Contains("The UI thread ran", text);
    }

    [TestMethod]
    public void NoAnswerTellsAValueOfASecret()
    {
        var typed = new State<string>("hunter1") { Name = "typed" };
        using var scope = new ToolScope(() => new Window("Test")
        {
            Width = 200,
            Height = 200,
            Content = new VStack(
                new Field(() => typed.Value).Id("secret"),
                new TextBlock(() => typed.Value.Length > 5 ? "Strong" : "Weak").Id("label"),
                CreateLabel(new Computed<string?>(() => typed.Value.Length > 5 ? "Strong" : "Weak")),
                new Button("Clear").Id("clear").Click(() => typed.Value = "hunter2")),
        });
        var copy = new Command("Copy", static () => { });
        copy.Bind.Description.BindTo(new Computed<string?>(() => $"Copy {typed.Value}"));
        scope.App.Window.Commands.Add(copy);
        scope.App.Turn();
        scope.Call("ui_act", """{ "node": "#clear", "action": "press" }""");
        string[] answers =
        [
            scope.Call("ui_explain", "{}"),
            scope.Call("ui_explain", """{ "node": "#secret" }"""),
            scope.Call("ui_explain", """{ "node": "#label" }"""),
            scope.Call("ui_get", """{ "node": "#secret" }"""),
            scope.Call("ui_get", """{ "node": "#label" }"""),
            scope.Call("ui_get", """{ "node": "#bound" }"""),
            scope.Call("ui_get", $$"""{ "node": "{{scope.App.Inspector.GetNode(scope.App.Window)}}" }"""),
            scope.CallWithError("ui_set", """{ "node": "#secret", "property": "Width", "value": "1", "mode": "override" }"""),
        ];
        foreach (var answer in answers)
        {
            Assert.DoesNotContain("hunter", answer);
        }

        Assert.Contains("\"typed\".Value: a secret", answers[0]);
        Assert.Contains("State<String> \"typed\" is a secret", answers[4]);
        Assert.Contains("Text is a secret (string?, read only)\n    ← the Source, which has written this text", answers[4]);
        Assert.Contains("State<String> \"typed\" is a secret", answers[5]);
        Assert.DoesNotContain("commands", answers[6]);
    }

    /// <summary>A function that runs only for a later part of the answer makes a secret of what an earlier part has told.</summary>
    [TestMethod]
    public void NoAnswerTellsAValueThatBecomesASecretMeanwhile()
    {
        var (first, second, isSecond) = (new State<string>("public"), new State<string>("hunter1"), new State<bool>(false));
        var shared = new Computed<string>(() => isSecond.Value ? second.Value : first.Value);
        using var scope = new ToolScope(() =>
        {
            var window = new Window("Test") { Width = 200, Height = 200, Content = new Field(() => shared.Value) };
            window.Bind.Title.BindTo(new Computed<string>(() => second.Value.Length > 5 ? "Strong" : "Weak"));
            return window;
        });
        var node = scope.App.Inspector.GetNode(scope.App.Window).ToString();
        Assert.Contains("hunter1", scope.Call("ui_get", $$"""{ "node": "{{node}}" }"""), "It is no secret yet.");

        // Nothing of a window that nobody can see runs, so the field has not read the second text when the answer begins.
        scope.App.ChangeState(WindowState.Hidden);
        scope.App.Run(() =>
        {
            isSecond.Value = true;
            var show = new Command("x", static () => { });
            show.Bind.Text.BindTo(new Computed<string>(() => $"Show {shared.Value}"));
            scope.App.Window.Commands.Add(show);
        });
        Assert.DoesNotContain("hunter", scope.Call("ui_get", $$"""{ "node": "{{node}}" }"""));
    }

    private static TextBlock CreateLabel(State<int> count) => CreateLabel(new Computed<string?>(() => $"Clicked {count.Value} times"));

    private static TextBlock CreateLabel(Computed<string?> text)
    {
        var label = new TextBlock().Id("bound");
        label.Bind.Text.BindTo(text);
        return label;
    }

    private sealed class Field(Func<string> getValue) : Visual
    {
        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.IsSecret) = (Role.PasswordBox, true);

        protected override void OnRender(Rendering.DrawContext context) => context.Fill(context.Bounds, getValue().Length > 3 ? ThemeColor.Accent : ThemeColor.Signal);
    }
}

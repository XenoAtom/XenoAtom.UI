// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>An agent writes a text: with keys, as a person does, or at once.</summary>
[TestClass]
public sealed class WritingTests
{
    private readonly TextBox _name = new TextBox().Name("Name").Id("name");
    private readonly PasswordBox _password = new PasswordBox().Name("Password").Id("password");
    private readonly Button _save = new Button("Save").Id("save");

    [TestMethod]
    public void ATextGoesToAField()
    {
        using var scope = Create();
        var answer = scope.Call("ui_input", """{ "kind": "text", "node": "#name", "text": "Ada L 42 é👍🏽" }""");
        Assert.AreEqual("Ada L 42 é👍🏽", _name.Text);
        Assert.IsTrue(_name.IsFocused);
        Assert.Contains("= \"Ada L 42 é👍🏽\"", answer);

        // Without a node it goes on where the keyboard is.
        scope.Call("ui_input", """{ "kind": "text", "text": "!" }""");
        Assert.AreEqual("Ada L 42 é👍🏽!", _name.Text);
    }

    [TestMethod]
    public void EachLetterIsAKeyOfAProgram()
    {
        using var scope = Create();
        var keys = new List<string>();
        scope.App.Application.PreviewKey = (_, input) =>
        {
            keys.Add($"{input.Kind} {input.Modifiers} {input.Key} {input.IsFromProgram}");
            return false;
        };
        scope.Call("ui_input", """{ "kind": "text", "node": "#name", "text": "aB" }""");
        Assert.AreEqual("aB", _name.Text);
        Assert.AreEqual("KeyDown None A True, KeyUp None A True, KeyDown Shift B True, KeyUp Shift B True", string.Join(", ", keys));
    }

    [TestMethod]
    public void AKeyGoesToItsNode()
    {
        using var scope = Create();
        var clicks = 0;
        _save.Clicked += (_, _) => clicks++;
        scope.App.Run(() => _name.Focus());
        scope.Call("ui_input", """{ "kind": "key", "node": "#save", "key": "Enter" }""");
        Assert.AreEqual(1, clicks);
    }

    [TestMethod]
    public void FillReplacesTheText()
    {
        using var scope = Create();
        scope.App.Run(() => _name.Text = "Before");
        Assert.Contains("= \"After\"", scope.Call("ui_act", """{ "node": "#name", "action": "fill", "value": "After" }"""));
        Assert.AreEqual("After", _name.Text);
    }

    [TestMethod]
    public void WhatIsWrittenIntoASecretIsNeverTold()
    {
        using var scope = Create();
        string[] answers =
        [
            scope.Call("ui_input", """{ "kind": "text", "node": "#password", "text": "Zq7Zq7" }"""),
            scope.Call("ui_explain", "{}"),
            scope.Call("ui_explain", """{ "node": "#password" }"""),
            scope.Call("ui_get", """{ "node": "#password" }"""),
            scope.Call("ui_tree", "{}"),
            scope.CallWithError("ui_input", """{ "kind": "text", "node": "#password", "text": "Zq7\n" }"""),
            scope.CallWithError("ui_input", $$"""{ "kind": "text", "node": "#password", "text": "{{string.Concat(Enumerable.Repeat("Zq7", 400))}}" }"""),
        ];
        Assert.IsTrue(_password.Use(static text => text is "Zq7Zq7"));
        var filled = scope.Call("ui_act", """{ "node": "#password", "action": "fill", "value": "Zq7Zq" }""");
        Assert.IsTrue(_password.Use(static text => text is "Zq7Zq"));
        foreach (var answer in answers.Append(filled).Append(scope.Call("ui_explain", "{}")))
        {
            Assert.DoesNotContain("Zq", answer);

            // The keys tell the text as well.
            Assert.DoesNotContain("D7", answer);
            Assert.DoesNotContain("Shift", answer);
        }
    }

    [TestMethod]
    public void ATextNeedsAField()
    {
        using var scope = Create();
        Assert.Contains("Give the node of a field", scope.CallWithError("ui_input", """{ "kind": "text", "text": "a" }"""));
        Assert.Contains("Give the node of a field", scope.CallWithError("ui_input", """{ "kind": "text", "node": "#save", "text": "a" }"""));
        Assert.Contains("text is missing", scope.CallWithError("ui_input", """{ "kind": "text", "node": "#name" }"""));
        scope.App.Run(() => _name.IsEnabled = false);
        scope.CallWithError("ui_input", """{ "kind": "text", "node": "#name", "text": "a" }""");
        Assert.AreEqual("", _name.Text);
    }

    [TestMethod]
    public void NothingIsWrittenBehindADialog()
    {
        using var scope = Create();
        scope.App.Run(() =>
        {
            _name.Focus();
            _ = new Dialog("Sure?", null, DialogButton.OK).ShowAsync(scope.App.Window);
        });
        scope.App.Turn();
        scope.CallWithError("ui_input", """{ "kind": "text", "node": "#name", "text": "a" }""");
        Assert.AreEqual("", _name.Text);
    }

    [TestMethod]
    public void AnAppThatOnlyShowsTakesNoText()
    {
        using var scope = new ToolScope(CreateWindow, new McpEndpointOptions { IsReadOnly = true });
        scope.CallWithError("ui_input", """{ "kind": "text", "node": "#name", "text": "a" }""");
        Assert.AreEqual("", _name.Text);
        Assert.IsFalse(_name.IsFocused);
    }

    [TestMethod]
    public void TheFramesOfAnInputAreTold()
    {
        using var scope = Create();
        scope.Call("ui_input", """{ "kind": "text", "node": "#name", "text": "a" }""");
        var before = GetScene(scope);
        var answer = scope.Call("ui_input", """{ "kind": "text", "text": "b" }""");
        Assert.Contains($"frame {GetScene(scope)}, before it {before}", answer);
        Assert.Contains(", no new one", scope.Call("ui_input", """{ "kind": "key", "key": "F9" }"""));
    }

    private static long GetScene(ToolScope scope) => scope.App.Inspector.Capture(new SnapshotOptions()).Windows[0].Scene;

    private ToolScope Create() => new(CreateWindow);

    private Window CreateWindow() => new("Test") { Width = 300, Height = 200, Content = new VStack(_name, _password, _save) };
}

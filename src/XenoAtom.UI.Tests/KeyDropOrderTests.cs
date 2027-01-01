// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A copy never moves, a cut goes to one place, and the answers of a slow clipboard belong to the key that has asked for them.</summary>
[TestClass]
public sealed class KeyDropOrderTests
{
    private readonly List<string> _said = [];
    private readonly BindableList<string> _items = new(["a", "b", "c"]);

    [TestMethod]
    public void ACopyOfOwnRows_DoesNotMoveThem()
    {
        using var app = Show(List(DropEffect.Copy).CanMoveItems());
        CopyAndPaste(app, "a", "c");
        Assert.AreEqual("a b c", string.Join(' ', _items));
    }

    [TestMethod]
    public void ACopyOnARow_GoesThere_AlsoWhenRowsCanMove()
    {
        using var app = Show(List(DropEffect.Copy | DropEffect.Move).CanMoveItems().DropOnItems(static (DropEvent _, string _, string? _) => { }, (DropEvent e, string item, string text) => _said.Add($"{text} on {item} {e.Effect}")));
        CopyAndPaste(app, "a", "c");
        AssertSaid("a on c Copy");

        // A cut goes to another place in the list.
        app.Find(Role.ListItem, "a").Click();
        app.PressKey(Key.X, KeyModifiers.Control);
        app.Find(Role.ListItem, "c").Click();
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("b c a", string.Join(' ', _items));
    }

    [TestMethod]
    public void ATarget_CannotMakeAMoveOfACopy()
    {
        var target = new Button("Target").Drop((DropEvent e, string? _) => e.Effect = DropEffect.Move, (DropEvent e, string text) => _said.Add($"{text} {e.Effect} {e.Allowed}"));
        using var app = Show(List(DropEffect.Copy | DropEffect.Move), target);
        app.Find(Role.ListItem, "a").Click();
        app.PressKey(Key.C, KeyModifiers.Control);
        app.Find(Role.Button, "Target").Focus();
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.IsFalse(_said.Exists(static text => text.Contains("Move", StringComparison.Ordinal)), string.Join('|', _said));
    }

    [TestMethod]
    public void WhatWasCutAndPasted_DoesNotComeBack_WhenTheClipboardRefusesTheNext()
    {
        var target = new Button("Target").Drop((DropEvent e, string text) => _said.Add($"{text} {e.Effect}"));
        using var app = Show(List(DropEffect.Copy | DropEffect.Move), target);
        app.Find(Role.ListItem, "a").Click();
        app.PressKey(Key.X, KeyModifiers.Control);
        Paste();
        AssertSaid("a Move", "ended Move");

        app.System.Clipboard.Fails = true;
        app.Find(Role.ListItem, "b").Click();
        app.PressKey(Key.C, KeyModifiers.Control);
        app.System.Clipboard.Fails = false;
        Paste();
        AssertSaid("a Move", "ended Move");

        void Paste()
        {
            app.Find(Role.Button, "Target").Focus();
            app.PressKey(Key.V, KeyModifiers.Control);
        }
    }

    [TestMethod]
    public void APasteThatWaits_LeavesANewerCutAlone()
    {
        var target = new Button("Target").Drop((DropEvent e, string text) => _said.Add($"{text} {e.Effect}"));
        using var app = Show(List(DropEffect.Copy | DropEffect.Move), target);
        app.Find(Role.ListItem, "a").Click();
        app.PressKey(Key.C, KeyModifiers.Control);
        app.Find(Role.Button, "Target").Focus();
        app.System.Clipboard.IsBusy = true;
        app.PressKey(Key.V, KeyModifiers.Control);
        app.Find(Role.ListItem, "b").Click();
        app.PressKey(Key.X, KeyModifiers.Control);
        app.System.Clipboard.IsBusy = false;
        AssertSaid("a Copy");

        app.Find(Role.Button, "Target").Focus();
        app.PressKey(Key.V, KeyModifiers.Control);
        AssertSaid("a Copy", "b Move", "ended Move");
    }

    /// <summary>What the clipboard had is gone, and what was cut meanwhile is not something from another application.</summary>
    [TestMethod]
    public void APasteOfAnotherApp_DoesNotTakeWhatIsCutMeanwhile()
    {
        var target = new Button("Target").Drop((DropEvent e, string text) => _said.Add($"{text} {e.Effect}"));
        using var app = Show(List(DropEffect.Copy | DropEffect.Move), target);
        app.System.Clipboard.Text = "other";
        app.Find(Role.Button, "Target").Focus();
        app.System.Clipboard.IsBusy = true;
        app.PressKey(Key.V, KeyModifiers.Control);
        app.Find(Role.ListItem, "a").Click();
        app.PressKey(Key.X, KeyModifiers.Control);
        app.System.Clipboard.IsBusy = false;
        AssertSaid();

        app.Find(Role.Button, "Target").Focus();
        app.PressKey(Key.V, KeyModifiers.Control);
        app.PressKey(Key.V, KeyModifiers.Control);
        AssertSaid("a Move", "ended Move");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ACutStays_WhenTheClipboardRefusesTheNext(bool isBusy)
    {
        var target = new Button("Target").Drop((DropEvent e, string text) => _said.Add($"{text} {e.Effect}"));
        using var app = Show(List(DropEffect.Copy | DropEffect.Move), target);
        app.Find(Role.ListItem, "a").Click();
        app.PressKey(Key.X, KeyModifiers.Control);

        // The second one refuses only a copy, and the third one a cut, which has its own end.
        app.System.Clipboard.Fails = true;
        app.System.Clipboard.IsBusy = isBusy;
        app.Find(Role.ListItem, "b").Click();
        app.PressKey(Key.C, KeyModifiers.Control);
        app.Find(Role.ListItem, "c").Click();
        app.PressKey(Key.X, KeyModifiers.Control);
        app.System.Clipboard.IsBusy = false;
        app.System.Clipboard.Fails = false;
        AssertSaid("ended None");

        app.Find(Role.Button, "Target").Focus();
        app.PressKey(Key.V, KeyModifiers.Control);
        app.PressKey(Key.V, KeyModifiers.Control);
        AssertSaid("ended None", "a Move", "ended Move");
    }

    [TestMethod]
    public void ACut_EndsWithTheNextCopy()
    {
        using var app = Show(List(DropEffect.Copy | DropEffect.Move));
        app.Find(Role.ListItem, "a").Click();
        app.PressKey(Key.X, KeyModifiers.Control);
        AssertSaid();
        app.Find(Role.ListItem, "b").Click();
        app.PressKey(Key.C, KeyModifiers.Control);
        AssertSaid("ended None");
        app.PressKey(Key.C, KeyModifiers.Control);
        AssertSaid("ended None");
    }

    [TestMethod]
    public void ACommandOfTheApp_ComesBeforeThePasteOfAList()
    {
        using var app = Show(List(DropEffect.Copy).DropOnItems(static (DropEvent _, string _, string? _) => { }, (DropEvent _, string _, string text) => _said.Add(text)));
        app.Window.Commands.Add(new Command("Paste", () => _said.Add("command")) { Gesture = KeyGesture.Primary(Key.V) });
        app.System.Clipboard.Text = "text";
        app.Find(Role.ListItem, "a").Click();
        app.PressKey(Key.V, KeyModifiers.Control);
        AssertSaid("command");
    }

    private static void CopyAndPaste(TestApplication app, string from, string to)
    {
        app.Find(Role.ListItem, from).Click();
        app.PressKey(Key.C, KeyModifiers.Control);
        app.Find(Role.ListItem, to).Click();
        app.PressKey(Key.V, KeyModifiers.Control);
    }

    private ListView<string, string> List(DropEffect allowed)
        => new ListView<string, string>(_items, static item => item) { ItemContent = static (item, _) => new TextBlock(() => item.Value), Name = "List" }
            .DragItems(rows => new DragData(string.Join(' ', rows)) { Allowed = allowed, Ended = effect => _said.Add($"ended {effect}") });

    private static TestApplication Show(params Visual[] content)
        => new(() => new Window("Test") { Width = 400, Height = 300, Content = new HStack(content) { Spacing = 20 } }, new TestOptions { KeyboardStyle = KeyboardStyle.Windows });

    private void AssertSaid(params string[] expected) => Assert.AreEqual(string.Join("\n", expected), string.Join("\n", _said));
}

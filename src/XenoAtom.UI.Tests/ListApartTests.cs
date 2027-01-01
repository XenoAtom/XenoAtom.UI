// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Somebody opens an item of a list beside what is open, such as in a new tab.</summary>
[TestClass]
public sealed class ListApartTests
{
    private readonly List<string> _said = [];

    [TestMethod]
    public void MiddleButtonAndCtrlEnter_OpenAnItemApart_AndLeaveTheSelection()
    {
        var list = Create(SelectionMode.Several);
        using var app = Show(list);
        app.Find(Role.ListItem, "a").Click();
        Click(app, "b", PointerButton.Middle);
        AssertSaid("apart b");
        Assert.AreEqual("a", string.Join(' ', list.Selection.Keys));

        app.PressKey(Key.Enter, KeyModifiers.Control);
        app.PressKey(Key.Enter);
        AssertSaid("apart b", "apart a", "open a");

        // Here a click with Ctrl selects one more.
        Click(app, "c", PointerButton.Left, KeyModifiers.Control);
        Assert.AreEqual("a c", string.Join(' ', list.Selection.Keys.Order()));
        AssertSaid("apart b", "apart a", "open a");
    }

    [TestMethod]
    public void WhereOnlyOneIsSelected_AClickWithCtrlOpensItApart()
    {
        var list = Create(SelectionMode.One);
        using var app = Show(list);
        app.Find(Role.ListItem, "a").Click();
        Click(app, "b", PointerButton.Left, KeyModifiers.Control);
        AssertSaid("apart b");
        Assert.AreEqual("a", string.Join(' ', list.Selection.Keys));

        // Beside the row it is no click.
        Click(app, "b", PointerButton.Left, KeyModifiers.Control, end: "c");
        AssertSaid("apart b");
    }

    [TestMethod]
    public void WithoutAListener_NothingIsDifferent()
    {
        var list = new ListView<string, string>(new BindableList<string>(["a", "b"]), static item => item) { ItemContent = static (item, _) => new TextBlock(() => item.Value), SelectionMode = SelectionMode.One };
        using var app = Show(list);
        Click(app, "a", PointerButton.Middle);
        Assert.IsTrue(list.Selection.IsEmpty);
        Click(app, "b", PointerButton.Left, KeyModifiers.Control);
        Assert.AreEqual("b", string.Join(' ', list.Selection.Keys));
    }

    private ItemsView<string, string> Create(SelectionMode mode)
        => new ListView<string, string>(new BindableList<string>(["a", "b", "c"]), static item => item) { ItemContent = static (item, _) => new TextBlock(() => item.Value), ItemText = static item => item, SelectionMode = mode }
            .OnActivated(e => _said.Add($"open {e.Value}"))
            .OnActivatedApart(e => _said.Add($"apart {e.Value}"));

    private static TestApplication Show(Visual content)
        => new(() => new Window("Test") { Width = 300, Height = 300, Content = content }, new TestOptions { KeyboardStyle = KeyboardStyle.Windows });

    private static void Click(TestApplication app, string item, PointerButton button, KeyModifiers modifiers = KeyModifiers.None, string? end = null)
    {
        var held = button == PointerButton.Left ? PointerButtons.Left : PointerButtons.Middle;
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = app.Find(Role.ListItem, item).Bounds.Center, Button = button, HeldButtons = held, Modifiers = modifiers });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = app.Find(Role.ListItem, end ?? item).Bounds.Center, Button = button, Modifiers = modifiers });
    }

    private void AssertSaid(params string[] expected) => Assert.AreEqual(string.Join("\n", expected), string.Join("\n", _said));
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using static XenoAtom.UI.Tests.HotReloadTests;

namespace XenoAtom.UI.Tests;

/// <summary>How the keyboard goes through a window: with Tab, the arrows and F6, and when its visual goes away.</summary>
[TestClass]
public sealed class FocusTests
{
    [TestMethod]
    public void Tab_VisitsEachStopOnce_ForthAndBack()
    {
        using var app = Show(new VStack(B("a"), Bar("b", "c"), new VStack(B("hidden")).IsVisible(false), new VStack(B("disabled")).IsEnabled(false), B("d")));
        Assert.AreEqual("a b d a ", Press(app, Key.Tab, 4));
        Assert.AreEqual("d b a d ", Press(app, Key.Tab, 4, KeyModifiers.Shift));
    }

    [TestMethod]
    public void Tab_ComesBackToTheLastOneOfAGroup()
    {
        using var app = Show(new VStack(B("a"), Bar("b", "c", "d"), B("e")));
        Assert.AreEqual("a b ", Press(app, Key.Tab, 2));
        Assert.AreEqual("c ", Press(app, Key.Right));
        Assert.AreEqual("e ", Press(app, Key.Tab));
        Assert.AreEqual("c a ", Press(app, Key.Tab, 2, KeyModifiers.Shift));

        // It cannot have the keyboard now, so the first one gets it.
        Find(app, "c").IsEnabled = false;
        Assert.AreEqual("b ", Press(app, Key.Tab));
    }

    [TestMethod]
    public void Arrows_GoAroundInAGroup_AndNotOutOfIt()
    {
        using var app = Show(new VStack(B("a"), Bar("b", "c", "d"), B("e")));
        Find(app, "b").Focus();
        Assert.AreEqual("c d b ", Press(app, Key.Right, 3));
        Assert.AreEqual("d ", Press(app, Key.Left));
        Assert.AreEqual("d d ", Press(app, Key.Up) + Press(app, Key.Down), "There is no other line.");
        Assert.AreEqual("b b ", Press(app, Key.Home, 2));
        Assert.AreEqual("d d ", Press(app, Key.End, 2));

        // Outside of a group they do nothing.
        Find(app, "a").Focus();
        Assert.AreEqual("a a a ", Press(app, Key.Right) + Press(app, Key.Down) + Press(app, Key.End));
    }

    [TestMethod]
    public void Arrows_GoWhereTheyPoint_FromRightToLeft()
    {
        var bar = Bar("a", "b", "c");
        bar.FlowDirection = FlowDirection.RightToLeft;
        using var app = Show(bar);
        Find(app, "a").Focus();
        Assert.IsLessThan(Find(app, "a").GetPositionInWindow().X, Find(app, "b").GetPositionInWindow().X);
        Assert.AreEqual("b c a ", Press(app, Key.Left, 3));
        Assert.AreEqual("c ", Press(app, Key.Right));
    }

    [TestMethod]
    public void Arrows_GoThroughLines()
    {
        var lines = new VStack(new HStack(B("a"), B("b"), B("c")), new HStack(B("d"), B("e"), B("f"))).FocusScope(FocusScope.Group);
        using var app = Show(lines);
        Find(app, "b").Focus();
        Assert.AreEqual("e ", Press(app, Key.Down));
        Assert.AreEqual("f d ", Press(app, Key.Right, 2));
        Assert.AreEqual("a ", Press(app, Key.Up));
        Assert.AreEqual("d ", Press(app, Key.Up));
    }

    [TestMethod]
    public void F6_GoesThroughThePanes_AndBackToTheirLastControl()
    {
        var side = new VStack(B("a"), B("b")).FocusScope(FocusScope.Pane);
        var main = new VStack(B("c"), B("d")).FocusScope(FocusScope.Pane);
        var empty = new VStack(B("x")).FocusScope(FocusScope.Pane).IsEnabled(false);
        using var app = Show(new HStack(side, empty, main));
        Assert.AreEqual("a ", Press(app, Key.F6));
        Assert.AreEqual("b ", Press(app, Key.Tab));
        Assert.AreEqual("c ", Press(app, Key.F6));
        Assert.AreEqual("d ", Press(app, Key.Tab));
        Assert.AreEqual("b d b ", Press(app, Key.F6, 3));
        Assert.AreEqual("d ", Press(app, Key.F6, 1, KeyModifiers.Shift));
    }

    [TestMethod]
    public void ADialog_KeepsTabAndF6()
    {
        using var app = Show(new VStack(B("a").FocusScope(FocusScope.Pane), B("b").FocusScope(FocusScope.Pane)));
        Find(app, "a").Focus();
        var layer = new Layer { IsModal = true, Content = new HStack(B("yes"), B("no")) };
        layer.Open(Find(app, "a"));
        app.Turn();
        Assert.AreEqual("yes", app.Window.FocusedVisual?.Name);
        Assert.AreEqual("no yes no ", Press(app, Key.Tab, 3));
        Assert.AreEqual("yes no ", Press(app, Key.Tab, 2, KeyModifiers.Shift));
        Assert.AreEqual("no no ", Press(app, Key.F6, 2));
        layer.Close();
        app.Turn();
        Assert.AreEqual("a", app.Window.FocusedVisual?.Name);
    }

    [TestMethod]
    public void AClosedLayer_WhoseControlHasGone_GivesTheKeyboardToItsOwner()
    {
        var (gone, owner) = (B("gone"), B("owner"));
        var stack = new VStack(B("a"), gone, owner);
        using var app = Show(stack);
        gone.Focus();
        var layer = new Layer { IsModal = true, Content = B("yes") };
        layer.Open(owner);
        app.Turn();
        stack.Remove(gone);
        app.Turn();
        layer.Close();
        app.Turn();
        Assert.AreEqual("owner", app.Window.FocusedVisual?.Name);
    }

    [TestMethod]
    [DataRow("b", "c")]
    [DataRow("d", "c")]
    public void ControlThatGoes_GivesTheKeyboardToItsNeighbor(string gone, string expected)
    {
        var stack = new VStack(B("a"), B("b"), B("c"), B("d"));
        using var app = Show(stack);
        var visual = Find(app, gone);
        visual.Focus();
        stack.Remove(visual);
        Assert.IsNull(app.Window.FocusedVisual);
        Assert.IsFalse(visual.IsFocused);
        app.Turn();
        Assert.AreEqual(expected, app.Window.FocusedVisual?.Name);
    }

    [TestMethod]
    [DataRow("b", "c")]
    [DataRow("c", "b")]
    public void ControlThatIsHidden_GivesTheKeyboardToItsNeighbor(string hidden, string expected)
    {
        using var app = Show(new VStack(B("a"), Bar("b", "c"), B("d")));
        var visual = Find(app, hidden);
        visual.Focus();
        visual.IsVisible = false;
        app.Turn();
        Assert.AreEqual(expected, app.Window.FocusedVisual?.Name);
    }

    [TestMethod]
    public void LastControlOfAScope_KeepsThePlace()
    {
        var bar = Bar("b");
        using var app = Show(new VStack(B("a"), bar, B("c")));
        var keys = 0;
        bar.KeyDown += (_, ref _) => keys++;
        Find(app, "b").Focus();
        bar.Remove(bar.Children[0]);
        app.Turn();
        Assert.IsNull(app.Window.FocusedVisual, "Nobody typed for what is outside of the bar.");
        Assert.AreEqual("c ", Press(app, Key.Tab));
        Assert.AreEqual(1, keys, "The key began where the keyboard was.");
    }

    [TestMethod]
    public void ParentThatGoesAfterItsChild_KeepsThePlace()
    {
        var inner = new VStack(B("b"));
        var outer = new VStack(B("a"), inner, B("c"));
        using var app = Show(outer);
        Find(app, "b").Focus();
        inner.Remove(inner.Children[0]);
        outer.Remove(inner);
        app.Turn();
        Assert.AreEqual("c", app.Window.FocusedVisual?.Name);
    }

    [TestMethod]
    public void ControlThatOnlyMoves_KeepsTheKeyboard()
    {
        var (visual, other) = (B("b"), B("a"));
        var stack = new VStack(other, visual, B("c"));
        using var app = Show(stack);
        visual.Focus();
        stack.Remove(visual);
        stack.Insert(0, visual);
        app.Turn();
        Assert.AreSame(visual, app.Window.FocusedVisual);

        // Who asks for it meanwhile gets it.
        stack.Remove(visual);
        other.Focus();
        stack.Add(visual);
        app.Turn();
        Assert.AreSame(other, app.Window.FocusedVisual);
    }

    [TestMethod]
    public void DisabledControl_KeepsTheKeyboard_AndTabGoesOn()
    {
        using var app = Show(new VStack(B("a"), B("b"), B("c")));
        Find(app, "b").Focus();
        Find(app, "b").IsEnabled = false;
        app.Turn();
        Assert.AreEqual("b", app.Window.FocusedVisual?.Name);
        Assert.AreEqual("c a ", Press(app, Key.Tab, 2));
    }

    [TestMethod]
    [DataRow(KeyModifiers.None)]
    [DataRow(KeyModifiers.Shift)]
    public void GroupWhoseLastControlIsOff_GivesTheKeyboardToAnother(KeyModifiers modifiers)
    {
        var (first, last) = (new Button("First").Name("First"), new Button("Last").Name("Last"));
        var beside = new Button("Beside").Name("Beside");
        using var app = Show(new VStack(new HStack(first, last).FocusScope(FocusScope.Group), beside));
        last.Focus();
        last.IsEnabled = false;
        app.Turn();
        Assert.AreEqual("Beside ", Press(app, Key.Tab, modifiers: modifiers));
        Assert.AreEqual("First ", Press(app, Key.Tab, modifiers: modifiers));
    }

    [TestMethod]
    public void Ring_IsForKeysThatGoThroughTheWindow()
    {
        using var app = Show(new VStack(B("a")));
        Find(app, "a").Focus();
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, PhysicalKey = PhysicalKey.ShiftLeft, Modifiers = KeyModifiers.Shift });
        app.PressKey(Key.S, KeyModifiers.Control);
        Assert.IsFalse(app.Window.IsFocusVisible);
        app.PressKey(Key.Tab);
        Assert.IsTrue(app.Window.IsFocusVisible);
        app.Find(Role.Button).Click();
        Assert.IsFalse(app.Window.IsFocusVisible);
    }

    [TestMethod]
    public void Escape_ClosesWhatIsOnTop_AndThenLeavesAField()
    {
        var field = new Field { Name = "field", Width = 20, Height = 20 };
        using var app = Show(new VStack(B("a"), field, B("c")));
        field.Focus();
        var layer = new Layer { IsDismissedOutside = true, Content = new Probe(10, 10) };
        layer.Open(field);
        app.Turn();
        app.PressKey(Key.Escape);
        Assert.IsEmpty(app.Window.Layers);
        Assert.AreSame(field, app.Window.FocusedVisual);
        app.PressKey(Key.Escape);
        Assert.IsNull(app.Window.FocusedVisual);
        Assert.AreEqual("field ", Press(app, Key.Tab, 1, KeyModifiers.Shift));
        app.PressKey(Key.Escape);
        Assert.AreEqual("c ", Press(app, Key.Tab));
        app.PressKey(Key.Escape);
        Assert.AreEqual("c", app.Window.FocusedVisual?.Name, "It is no field.");
    }

    [TestMethod]
    public void ArrowsInAField_AreForTheField()
    {
        var field = new Field { Name = "field", Width = 20, Height = 20 };
        using var app = Show(new HStack(field, B("b")).FocusScope(FocusScope.Group));
        field.Focus();
        Assert.AreEqual("field field ", Press(app, Key.Right) + Press(app, Key.End));
    }

    [TestMethod]
    public void FocusedVisual_TellsWhoReadsIt()
    {
        var text = new TextBlock();
        using var app = Show(new VStack(B("a"), B("b"), text));
        text.Text(() => app.Window.FocusedVisual?.Name ?? "nobody");
        app.Turn();
        Assert.AreEqual("nobody", text.Text);
        Press(app, Key.Tab, 2);
        app.Turn();
        Assert.AreEqual("b", text.Text);
    }

    [TestMethod]
    public void HotReload_KeepsTheLastControlOfAGroup()
    {
        using var app = new Reloaded(static () => new Window("Test") { Content = new VStack(B("a"), Bar("b", "c")) });
        app.Window.Content!.Children[1].Children[1].Focus();
        app.Window.Content.Children[0].Focus();
        Assert.IsTrue(app.Reload());
        app.Turn();
        Assert.AreEqual("a", app.Window.FocusedVisual?.Name);
        app.Screen.Sink.Input(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Tab, PhysicalKey = PhysicalKey.Tab });
        app.Turn();
        Assert.AreEqual("c", app.Window.FocusedVisual?.Name);
    }

    [TestMethod]
    [DoNotParallelize] // It counts allocations.
    public void WaysThroughAWindow_AllocateNothing()
    {
        using var app = Show(new VStack(B("a").FocusScope(FocusScope.Pane), Bar("b", "c", "d"), B("e").FocusScope(FocusScope.Pane)));
        Steps();
        Steps();
        Assert.AreEqual(0, app.Allocations(Steps));

        void Steps()
        {
            app.PressKey(Key.Tab);
            app.PressKey(Key.Tab);
            app.PressKey(Key.Right);
            app.PressKey(Key.End);
            app.PressKey(Key.F6);
        }
    }

    private static Button B(string name) => new() { Name = name, Width = 20, Height = 20, HorizontalAlignment = HorizontalAlignment.Start };

    private static HStack Bar(params string[] names) => new HStack([.. names.Select(static name => (Visual)B(name))]).FocusScope(FocusScope.Group);

    private static Visual Find(TestApplication app, string name) => Find(app.Window, name) ?? throw new AssertFailedException(name);

    private static Visual? Find(Visual visual, string name)
    {
        if (visual.Name == name)
        {
            return visual;
        }

        foreach (var child in visual.Children)
        {
            if (Find(child, name) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private static string Press(TestApplication app, Key key, int count = 1, KeyModifiers modifiers = KeyModifiers.None)
    {
        var names = "";
        for (var i = 0; i < count; i++)
        {
            app.PressKey(key, modifiers);
            names += (app.Window.FocusedVisual?.Name ?? "nobody") + " ";
        }

        return names;
    }

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 300, Height = 200, Content = content });

    private sealed class Field : Visual
    {
        protected internal override bool IsFocusable => true;

        protected internal override bool IsTextTarget => true;
    }
}

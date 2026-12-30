// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class InputTests
{
    [TestMethod]
    public void Button_ActsWhenItIsReleasedOverIt()
    {
        var clicks = 0;
        var button = new Button("Go").Click(() => clicks++);
        using var app = Show(button);
        var center = app.Find(Role.Button).Bounds.Center;

        app.MovePointer(center);
        Assert.IsTrue(button.IsHovered);
        Send(app, InputEventKind.PointerPressed, center);
        Assert.IsTrue(button.IsPressed);
        app.MovePointer(new PointF64(190, 90));
        Assert.IsFalse(button.IsPressed);
        Assert.IsFalse(button.IsHovered);
        Send(app, InputEventKind.PointerReleased, new PointF64(190, 90));
        Assert.AreEqual(0, clicks);

        Send(app, InputEventKind.PointerPressed, center);
        app.MovePointer(new PointF64(190, 90));
        app.MovePointer(center);
        Assert.IsTrue(button.IsPressed);
        Send(app, InputEventKind.PointerReleased, center);
        Assert.IsFalse(button.IsPressed);
        Assert.AreEqual(1, clicks);
    }

    [TestMethod]
    public void Button_IgnoresOtherButtonsAndRepeats()
    {
        var clicks = 0;
        var button = new Button("Go").Click(() => clicks++);
        using var app = Show(button);
        var center = app.Find(Role.Button).Bounds.Center;
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = center, Button = PointerButton.Right });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = center, Button = PointerButton.Right });
        Assert.AreEqual(0, clicks);

        // The right button goes up while the left one is down.
        Send(app, InputEventKind.PointerPressed, center);
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = center, Button = PointerButton.Right });
        Assert.IsTrue(button.IsPressed);
        Send(app, InputEventKind.PointerReleased, center);
        Assert.AreEqual(1, clicks);

        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter });
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter, IsRepeat = true });
        Assert.AreEqual(2, clicks);
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Enter, Modifiers = KeyModifiers.Control });
        Assert.AreEqual(2, clicks);
    }

    [TestMethod]
    public void WhileAButtonIsDown_NoOtherOneIsHovered()
    {
        var (first, second) = (new Button("First"), new Button("Second"));
        using var app = Show(new HStack(first, second));
        Send(app, InputEventKind.PointerPressed, app.Find(Role.Button, "First").Bounds.Center);
        app.MovePointer(app.Find(Role.Button, "Second").Bounds.Center);
        Assert.IsFalse(first.IsHovered);
        Assert.IsFalse(second.IsHovered);
        Send(app, InputEventKind.PointerReleased, app.Find(Role.Button, "Second").Bounds.Center);
        Assert.IsTrue(second.IsHovered);
    }

    [TestMethod]
    public void SecondFinger_DoesNotTakeThePressOfTheFirstOne()
    {
        var clicks = 0;
        var button = new Button("Go").Click(() => clicks++);
        using var app = Show(button);
        var center = app.Find(Role.Button).Bounds.Center;
        Touch(InputEventKind.PointerPressed, 1);
        foreach (var kind in new[] { InputEventKind.PointerPressed, InputEventKind.PointerMoved, InputEventKind.PointerReleased, InputEventKind.PointerLeft, InputEventKind.PointerCanceled })
        {
            Touch(kind, 2);
            Assert.IsTrue(button.IsPressed, $"{kind}");
            Assert.AreEqual(0, clicks);
        }

        Touch(InputEventKind.PointerReleased, 1);
        Assert.AreEqual(1, clicks);
        Assert.IsFalse(button.IsPressed);

        void Touch(InputEventKind kind, long id) => app.Send(new InputEvent
        {
            Kind = kind,
            Position = center,
            PointerId = id,
            PointerKind = PointerKind.Touch,
            Button = kind is InputEventKind.PointerPressed or InputEventKind.PointerReleased ? PointerButton.Left : PointerButton.None,
        });
    }

    [TestMethod]
    public void Window_WithoutTheUser_LetsTheButtonGo()
    {
        var clicks = 0;
        var button = new Button("Go").Click(() => clicks++);
        using var app = Show(button);
        var center = app.Find(Role.Button).Bounds.Center;
        app.ChangeState(WindowState.Active);
        Send(app, InputEventKind.PointerPressed, center);
        app.ChangeState(WindowState.None);
        Assert.IsFalse(button.IsPressed);
        Send(app, InputEventKind.PointerReleased, center);

        app.ChangeState(WindowState.Active);
        Assert.IsTrue(app.Window.IsActive);
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Space });
        Assert.IsTrue(button.IsPressed);
        app.ChangeState(WindowState.None);
        Assert.IsFalse(button.IsPressed);
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Space });
        Assert.AreEqual(0, clicks);
    }

    [TestMethod]
    public void Button_CanRemoveItself()
    {
        var stack = new VStack();
        var button = new Button("Go");
        button.Click(() => stack.Remove(button));
        stack.Add(button);
        stack.Add(new Button("Other"));
        using var app = Show(stack);
        app.Find(Role.Button, "Go").Click();
        Assert.AreEqual("Window \"Test\"\n  Button \"Other\" (Focused)", app.Window.GetSemanticTree().ToString());
        Assert.IsFalse(button.IsHovered);
        Assert.IsFalse(button.IsFocused);
        Assert.AreSame(stack.Children[0], app.Window.FocusedVisual, "The keyboard goes to the neighbor.");

        // Another one has come under the pointer, which has not moved.
        Assert.IsTrue(stack.Children[0].IsHovered);
    }

    [TestMethod]
    public void Button_ThatLeavesWhileItIsDown_IsUp()
    {
        var button = new Button("Go");
        var stack = new VStack(button);
        using var app = Show(stack);
        Send(app, InputEventKind.PointerPressed, app.Find(Role.Button).Bounds.Center);
        stack.Remove(button);
        app.Turn();
        Assert.IsFalse(button.IsPressed);
        Assert.IsFalse(button.IsHovered);
        Assert.IsFalse(stack.IsHovered);
        Send(app, InputEventKind.PointerReleased, new PointF64(10, 10));
        stack.Add(button);
        app.Turn();
        app.Find(Role.Button).Click();
        Assert.IsFalse(button.IsPressed);
    }

    [TestMethod]
    public void Disabled_DoesNothing()
    {
        var clicks = 0;
        var button = new Button("Go").Click(() => clicks++);
        var stack = new VStack(button) { IsEnabled = false };
        using var app = Show(stack);
        var node = app.Find(Role.Button);
        Assert.IsFalse(button.IsEffectivelyEnabled);
        Assert.AreEqual(SemanticStates.Disabled, node.States);
        node.Click();
        Assert.ThrowsExactly<TestFailedException>(node.Press);
        Assert.IsFalse(button.Focus());
        Assert.AreEqual(0, clicks);
        stack.IsEnabled = true;
        node.Click();
        Assert.AreEqual(1, clicks);
    }

    [TestMethod]
    public void Button_ThatIsDisabledWhileItIsDown_DoesNotAct()
    {
        var clicks = 0;
        var button = new Button("Go").Click(() => clicks++);
        using var app = Show(button);
        var center = app.Find(Role.Button).Bounds.Center;
        Send(app, InputEventKind.PointerPressed, center);
        button.IsEnabled = false;
        Send(app, InputEventKind.PointerReleased, center);
        Assert.IsFalse(button.IsPressed);
        Assert.AreEqual(0, clicks);
    }

    [TestMethod]
    public void Tab_GoesInTheOrderOfTheTree()
    {
        var (first, off, second, third) = (new Button("1"), new Button("off") { IsEnabled = false }, new Button("2"), new Button("3"));
        using var app = Show(new VStack(new HStack(first, off), new TextBlock("text"), new VStack(new VStack(second)), third));
        foreach (var expected in (Button[])[first, second, third, first])
        {
            app.PressKey(Key.Tab);
            Assert.AreSame(expected, app.Window.FocusedVisual);
            Assert.IsTrue(expected.IsFocused);
        }

        foreach (var expected in (Button[])[third, second, first, third])
        {
            app.PressKey(Key.Tab, KeyModifiers.Shift);
            Assert.AreSame(expected, app.Window.FocusedVisual);
        }

        Assert.IsFalse(first.IsFocused);
    }

    [TestMethod]
    public void Tab_WithoutAnythingToFocus_Ends()
    {
        using var app = Show(new VStack(new TextBlock("text")));
        app.PressKey(Key.Tab);
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        Assert.IsNull(app.Window.FocusedVisual);
    }

    [TestMethod]
    public void FocusRing_IsThereAfterAKeyOnly()
    {
        var button = new Button("Go");
        using var app = Show(button);
        app.Find(Role.Button).Click();
        Assert.IsTrue(button.IsFocused);
        Assert.IsFalse(app.Window.IsFocusVisible);
        app.PressKey(Key.Tab);
        Assert.IsTrue(app.Window.IsFocusVisible);
        app.Find(Role.Button).Click();
        Assert.IsFalse(app.Window.IsFocusVisible);
    }

    private static void Send(TestApplication app, InputEventKind kind, PointF64 position)
        => app.Send(new InputEvent { Kind = kind, Position = position, Button = PointerButton.Left });

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 200, Height = 100, Content = content });
}

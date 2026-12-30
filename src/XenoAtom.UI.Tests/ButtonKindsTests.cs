// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A button that stays down, and one that acts again while it is held.</summary>
[TestClass]
public sealed class ButtonKindsTests
{
    [TestMethod]
    public void CheckedButton_IsAToggleButton_AndTheAppChangesIt()
    {
        var isBold = new State<bool>(false);
        using var app = TestApplication.Show(new Button("Bold").IsChecked(() => isBold.Value).Click(() => isBold.Value = !isBold.Value));
        var bold = app.Find(Role.ToggleButton, "Bold");
        Assert.IsFalse(bold.IsChecked);
        bold.Click();
        Assert.IsTrue(bold.IsChecked);
        bold.Toggle();
        Assert.IsFalse(bold.IsChecked);
    }

    [TestMethod]
    public void ButtonOfACommand_IsCheckedAsTheCommand()
    {
        var isGrid = new State<bool>(true);
        var command = new Command("Show the grid", () => isGrid.Value = !isGrid.Value) { CheckedWhen = () => isGrid.Value };
        using var app = TestApplication.Show(new Button(command));
        var button = app.Find(Role.ToggleButton, "Show the grid");
        Assert.IsTrue(button.IsChecked);
        button.Click();
        Assert.IsFalse(button.IsChecked);
    }

    [TestMethod]
    public void UsualButton_CannotBeToggled()
    {
        using var app = TestApplication.Show(new Button("Save"));
        Assert.AreEqual(SemanticActions.None, app.Find(Role.Button, "Save").Node.Actions & SemanticActions.Toggle);
    }

    [TestMethod]
    public void RepeatingButton_ActsWhenItGoesDown_AndWhileItIsHeld()
    {
        var count = 0;
        using var app = TestApplication.Show(new Button("More") { IsRepeating = true }.Click(() => count++));
        var more = app.Find(Role.Button, "More");
        more.Hover();
        Pointer(app, InputEventKind.PointerPressed);
        Assert.AreEqual(1, count);
        app.Advance(TimeSpan.FromMilliseconds(390));
        Assert.AreEqual(1, count);
        app.Advance(TimeSpan.FromMilliseconds(20));
        Assert.AreEqual(2, count);
        for (var i = 0; i < 5; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(60));
        }

        Assert.AreEqual(7, count);
        Pointer(app, InputEventKind.PointerReleased);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(7, count);
    }

    [TestMethod]
    public void RepeatingButton_Waits_WhileThePointerIsBesideIt()
    {
        var count = 0;
        using var app = TestApplication.Show(new Button("More") { IsRepeating = true }.Click(() => count++));
        var more = app.Find(Role.Button, "More");
        more.Hover();
        Pointer(app, InputEventKind.PointerPressed);
        app.MovePointer(new PointF64(more.Bounds.Right + 50, more.Bounds.Bottom + 50));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(1, count);
        more.Hover();
        app.Advance(TimeSpan.FromMilliseconds(60));
        Assert.AreEqual(2, count);
        Pointer(app, InputEventKind.PointerReleased);
    }

    [TestMethod]
    [DataRow(Key.Space)]
    [DataRow(Key.Enter)]
    public void RepeatingButton_ActsWithEachKeyOfTheSystem(Key key)
    {
        var count = 0;
        using var app = TestApplication.Show(new Button("More") { IsRepeating = true }.Click(() => count++));
        app.Find(Role.Button, "More").Focus();
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = key });
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = key, IsRepeat = true });
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = key, IsRepeat = true });
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = key });
        Assert.AreEqual(3, count);
    }

    [TestMethod]
    public void RepeatingButton_ThatTheAppRemoves_Stops()
    {
        var (count, isThere) = (0, new State<bool>(true));
        using var app = TestApplication.Show(new If(() => isThere.Value, () => new Button("More") { IsRepeating = true }.Click(() =>
        {
            count++;
            isThere.Value = count < 2;
        })));
        app.Find(Role.Button, "More").Hover();
        Pointer(app, InputEventKind.PointerPressed);
        app.Advance(TimeSpan.FromSeconds(1));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(2, count);
    }

    [TestMethod]
    public void HeldButton_ThatStopsToRepeat_DoesNothingMore()
    {
        var count = 0;
        var button = new Button("More") { IsRepeating = true }.Click(() => count++);
        using var app = TestApplication.Show(button);
        app.Find(Role.Button, "More").Hover();
        Pointer(app, InputEventKind.PointerPressed);
        app.Run(() => button.IsRepeating = false);
        app.Advance(TimeSpan.FromSeconds(1));
        Pointer(app, InputEventKind.PointerReleased);
        Assert.AreEqual(1, count);
        Assert.IsFalse(button.IsPressed);
    }

    private static void Pointer(TestApplication app, InputEventKind kind) => app.Send(new InputEvent { Kind = kind, Button = PointerButton.Left, Position = app.Window.PointerPosition ?? default });
}

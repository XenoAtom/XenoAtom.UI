// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Popups with any content, each time in the window of the owner and in a window of their own.</summary>
[TestClass]
public sealed class FloatTests
{
    private readonly Button _button = new("Settings");
    private int _clicks;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Popup_TakesTheKeyboard_AndGivesItBack(bool hasWindows)
    {
        var (first, second) = (new Button("First"), new Button("Second"));
        var closed = 0;
        var popup = new Popup(new VStack(first, second));
        popup.Closed += (_, _) => closed++;
        using var app = Show(hasWindows, popup);
        _button.Focus();
        app.PressKey(Key.Enter);
        app.Turn();
        Assert.AreEqual(hasWindows, app.Window.Layers[0].HasWindow);
        Assert.IsTrue(first.IsFocused);
        app.PressKey(Key.Tab);
        Assert.IsTrue(second.IsFocused);
        app.PressKey(Key.Tab);
        Assert.IsTrue(first.IsFocused, "Tab stays in it.");
        Assert.IsTrue(popup.IsOpen);
        app.PressKey(Key.Escape);
        Assert.AreEqual((false, 1, true), (popup.IsOpen, closed, _button.IsFocused));

        // The same one opens again.
        app.PressKey(Key.Enter);
        app.Turn();
        Assert.IsTrue(first.IsFocused);
        popup.Close();
        popup.Close();
        Assert.AreEqual(2, closed);
        Assert.AreEqual(2, _clicks);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void PressBesideAPopup_DoesNothingElse(bool hasWindows)
    {
        var popup = new Popup(new Button("First"));
        using var app = Show(hasWindows, popup);
        app.Find(Role.Button, "Settings").Click();
        app.Turn();
        Assert.IsTrue(popup.IsOpen);

        // The edge of the plate is a part of it.
        var plate = popup.Content.GetPositionInWindow();
        Click(app, new PointF64(plate.X - 4, plate.Y - 4));
        Assert.IsTrue(popup.IsOpen);
        var place = _button.GetPositionInWindow();
        Click(app, new PointF64(place.X + 4, place.Y + 4));
        Assert.IsFalse(popup.IsOpen);
        Assert.AreEqual(1, _clicks);
    }

    [TestMethod]
    public void PopupWithAStructure_GetsTheKeyboardWithItsContent()
    {
        var items = new BindableList<string> { "a", "b" };
        var popup = new Popup(new ForEach<string, string>(items, static item => item, static item => new Button(item.Value)));
        using var app = Show(hasWindows: false, popup);
        _button.Focus();
        app.PressKey(Key.Enter);
        app.Turn();
        Assert.IsTrue(app.Find(Role.Button, "a").IsFocused);
    }

    [TestMethod]
    public void PopupWithoutTheKeyboard_LeavesItToTheOwner()
    {
        var popup = new Popup(new Button("First")) { TakesKeyboard = false, IsDismissedOutside = false };
        using var app = Show(hasWindows: false, popup);
        _button.Focus();
        app.PressKey(Key.Enter);
        app.Turn();
        Assert.IsTrue(_button.IsFocused);
        app.PressKey(Key.Escape);
        Assert.IsTrue(popup.IsOpen);
        Click(app, new PointF64(200, 200));
        Assert.IsTrue(popup.IsOpen);
        popup.Close();
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void OpenAgain_StaysOrMoves(bool isMenu)
    {
        // A tool and a screen reader press the button of an open popup: no press beside it has closed it before.
        var (other, closed) = (new Button("Other"), 0);
        var popup = new Popup(new TextBlock("Volume"));
        popup.Closed += (_, _) => closed++;
        var menu = new Menu(new MenuItem("Volume", static () => { }));
        Action<Visual> open = isMenu ? menu.Open : popup.Open;
        _button.Clicked += (_, _) => open(_button);
        other.Clicked += (_, _) => open(other);
        using var app = new TestApplication(() => new Window("Test") { Width = 500, Height = 300, Content = new VStack(_button, other) });
        app.Find(Role.Button, "Settings").Press();
        var first = app.Window.Layers.Single();
        app.Find(Role.Button, "Settings").Press();
        Assert.AreSame(first, app.Window.Layers.Single(), "It stays as it is.");
        Assert.AreEqual(0, closed);

        app.Find(Role.Button, "Other").Press();
        Assert.AreSame(other, app.Window.Layers.Single().Anchor);
        Assert.AreEqual(isMenu ? 0 : 1, closed);
    }

    [TestMethod]
    public void PopupThatCannotOpen_CanOpenLater()
    {
        var popup = new Popup(new Button("First"));
        Assert.ThrowsExactly<InvalidOperationException>(() => popup.Open(new Button("Nowhere")));
        Assert.IsFalse(popup.IsOpen);
        using var app = Show(hasWindows: false, popup);
        popup.Open(_button);
        Assert.IsTrue(popup.IsOpen);
    }

    [TestMethod]
    public void PopupWhoseOwnerGoesWhileItOpens_Closes()
    {
        Popup popup = null!;
        var content = new Leaver();
        popup = new Popup(content);
        using var app = Show(hasWindows: false, popup);
        var stack = (VStack)app.Window.Content!;
        content.Action = () => stack.Remove(_button);
        _button.Press();
        app.Turn();
        Assert.IsFalse(popup.IsOpen);
        Assert.IsEmpty(app.Window.Layers);
        content.Action = null;
        stack.Add(_button);
        _button.Press();
        Assert.IsTrue(popup.IsOpen);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Popup_GoesWithItsOwner_AndClosesWhenItIsScrolledAway(bool hasWindows)
    {
        var popup = new Popup(new Probe(60, hasWindows ? 200 : 20));
        _button.Click(() => popup.Open(_button));
        var before = new Probe(20, 10);
        var viewer = new ScrollViewer(new VStack(before, _button, new Probe(20, 600)));
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 150, Content = viewer });
        _button.Press();
        app.Turn();
        var place = popup.Content.GetPositionInWindow();
        before.Wanted = new SizeF64(20, 25);
        app.Turn();
        Assert.AreEqual(new PointF64(place.X, place.Y + 15), popup.Content.GetPositionInWindow());
        viewer.ScrollTo(new PointF64(0, 20), Motion.None);
        app.FinishMotion();
        app.Turn();
        Assert.IsTrue(popup.IsOpen);
        viewer.ScrollTo(new PointF64(0, 200), Motion.None);
        app.FinishMotion();
        app.Turn();
        Assert.IsFalse(popup.IsOpen);
    }

    /// <summary>A layout can move the owner away as well as a scroll, such as when the window gets another width and its lines wrap in another way.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Popup_ClosesWhenTheLayoutMovesItsOwnerOutOfSight(bool hasWindows)
    {
        var popup = new Popup(new Probe(60, hasWindows ? 200 : 20));
        _button.Click(() => popup.Open(_button));
        var before = new Probe(20, 10);
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 150, Content = new ScrollViewer(new VStack(before, _button, new Probe(20, 600))) });
        _button.Press();
        app.Turn();
        Assert.IsTrue(popup.IsOpen);
        before.Wanted = new SizeF64(20, 400);
        app.Turn();
        Assert.IsFalse(popup.IsOpen);
    }

    private TestApplication Show(bool hasWindows, Popup popup)
    {
        _button.Click(() =>
        {
            _clicks++;
            popup.Open(_button);
        });
        return new TestApplication(() => new Window("Test") { Width = hasWindows ? 130 : 400, Height = hasWindows ? 60 : 300, Content = new VStack(_button) });
    }

    private static void Click(TestApplication app, PointF64 position)
    {
        app.MovePointer(position);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = position, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = position, Button = PointerButton.Left });
    }

    private sealed class Leaver : Visual
    {
        public Action? Action { get; set; }

        protected override void OnAttached() => Action?.Invoke();
    }
}

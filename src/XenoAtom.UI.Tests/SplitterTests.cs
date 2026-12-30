// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Two parts and the seam that a user moves.</summary>
[TestClass]
public sealed class SplitterTests
{
    [TestMethod]
    public void Splitter_KeepsTheContract()
    {
        var options = new ContractOptions { Change = static splitter => ((Splitter)splitter).Share = ((Splitter)splitter).Share == .3 ? .6 : .3 };
        ControlContract.Verify(static () => new Splitter(new Plate("Files"), new Plate("Text")) { Width = 300, Height = 80 }, options);
        ControlContract.Verify(static () => new Splitter(new Plate("Files"), new Plate("Text")) { Width = 200, Height = 200, IsVertical = true }, options);
    }

    [TestMethod]
    public void Splitter_LooksLikeTimbre() => StateSheet.Capture(
        static () => new Splitter(new Plate("Files"), new Plate("Text")) { Width = 160, Height = 56, Share = .6 },
        new StateSheetOptions
        {
            Scale = 1,
            Densities = [Density.Regular],
            Themes = [Theme.Nocturne, Theme.Aubade, Theme.Marcato],
            Skins = [Skin.Default, new DraftSkin()],
            States = [ControlState.Normal, new("Hovered", static (app, splitter) => splitter.Find(Role.Splitter).Hover()), ControlState.Focused, new("Both", static (app, splitter) =>
            {
                app.PressKey(Key.Tab);
                splitter.Find(Role.Splitter).Hover();
            }), ControlState.Disabled],
        }).Verify();

    /// <summary>The parts need 40 and 30, and the first one is never longer than 150.</summary>
    [TestMethod]
    [DataRow(203, .5, 100, DisplayName = "The half")]
    [DataRow(203, .1, 40, DisplayName = "The first part needs more")]
    [DataRow(203, .95, 150, DisplayName = "The first part is long enough")]
    [DataRow(123, .95, 90, DisplayName = "The second part needs more")]
    [DataRow(73, .1, 40, DisplayName = "Just enough")]
    [DataRow(38, .9, 20, DisplayName = "Not enough for both")]
    [DataRow(203, double.NaN, 100, DisplayName = "No number")]
    [DataRow(203, -7, 40, DisplayName = "Less than nothing")]
    [DataRow(2, .5, 0, DisplayName = "Not even the seam")]
    public void Places(double room, double share, double first)
    {
        foreach (var isVertical in new[] { false, true })
        {
            var (one, other) = (new Plate { MinWidth = 40, MinHeight = 40, MaxWidth = 150, MaxHeight = 150, Padding = default, Shrink = 1 }, new Plate { MinWidth = 30, MinHeight = 30, Padding = default, Shrink = 1 });
            var splitter = new Splitter(one, other) { IsVertical = isVertical, Share = share };
            using var app = Show(splitter, isVertical ? 90 : room, isVertical ? room : 90);
            if (room >= 73)
            {
                // With less room its frame cuts a part off, because no visual is smaller than its MinWidth.
                Assert.AreEqual(first, GetLength(one.Size));
                Assert.AreEqual(room - 3 - first, GetLength(other.Size));
            }

            Assert.AreEqual(90, isVertical ? one.Size.Width : one.Size.Height);
            Assert.AreEqual(first + 3, isVertical ? other.GetPositionInWindow().Y : other.GetPositionInWindow().X);

            double GetLength(SizeF64 size) => isVertical ? size.Height : size.Width;
        }
    }

    [TestMethod]
    public void HiddenPart_LeavesAllToTheOtherOne()
    {
        var (one, other) = (new Plate("Files"), new Plate("Text"));
        var splitter = new Splitter(one, other) { Share = .25 };
        using var app = Show(splitter, 203, 60);
        one.IsVisible = false;
        app.Turn();
        Assert.AreEqual(new SizeF64(203, 60), other.Size);
        Assert.IsFalse(app.Exists(Role.Splitter));
        app.PressKey(Key.Tab);
        Assert.IsNull(app.Window.FocusedVisual);
        one.IsVisible = true;
        app.Turn();
        Assert.AreEqual(new SizeF64(50, 60), one.Size);
        splitter.Second = null;
        app.Turn();
        Assert.AreEqual(new SizeF64(203, 60), one.Size);
        splitter.First = null;
        app.Turn();
        splitter.Second = one;
        splitter.First = other;
        app.Turn();
        Assert.AreEqual(new SizeF64(50, 60), other.Size);
        Assert.AreEqual(53, one.GetPositionInWindow().X);
    }

    [TestMethod]
    public void TextGetsTheHeightForItsWidth()
    {
        const string text = "A text that needs several lines as soon as it gets less room than it wants to have.";
        var splitter = new Splitter(new TextBlock(text), new Plate()) { Share = .3, VerticalAlignment = VerticalAlignment.Top };
        using var app = Show(splitter, 300, 300);
        var high = splitter.Size.Height;
        Assert.AreEqual(high, splitter.First!.Size.Height);
        splitter.Share = .9;
        app.Turn();
        Assert.IsLessThan(high, splitter.Size.Height);
    }

    [TestMethod]
    public void Pointer_MovesTheSeam()
    {
        var splitter = new Splitter(new Plate { MinWidth = 40 }, new Plate { MinWidth = 40 });
        using var app = Show(splitter, 203, 60);

        // The seam is 3 wide, and the pointer finds it 3 beside it.
        app.MovePointer(new PointF64(97.5, 30));
        Assert.AreEqual(CursorShape.ResizeHorizontal, app.Cursor);
        app.MovePointer(new PointF64(105.5, 30));
        Assert.AreEqual(CursorShape.ResizeHorizontal, app.Cursor);
        app.MovePointer(new PointF64(107, 30));
        Assert.AreEqual(CursorShape.Default, app.Cursor);

        Press(app, 98);
        Assert.AreEqual(.5, splitter.Share, "A press alone does nothing.");
        Move(app, 118);
        Assert.AreEqual(120, splitter.First!.Size.Width);
        Assert.AreEqual(.6, splitter.Share, 1e-9);
        Assert.AreEqual(CursorShape.ResizeHorizontal, app.Cursor);

        // Beyond the end it waits for the pointer.
        Move(app, 500);
        Assert.AreEqual(160, splitter.First.Size.Width);
        Move(app, 178);
        Assert.AreEqual(160, splitter.First.Size.Width);
        Move(app, 148);
        Assert.AreEqual(150, splitter.First.Size.Width);
        Release(app, 148);
        Move(app, 60);
        Assert.AreEqual(.75, splitter.Share, 1e-9);
    }

    [TestMethod]
    public void Pointer_LeavesTheKeyboardWhereItIs()
    {
        var box = new TextBox { Name = "Text" };
        using var app = Show(new Splitter(new Plate(), new Plate(box)), 303, 60);
        app.Activate();
        box.Focus();
        app.Find(Role.Splitter).Click();
        Assert.AreEqual(box, app.Window.FocusedVisual);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Finger_MovesTheSeamInAScrollViewer(bool isVertical)
    {
        var splitter = new Splitter(new Plate(), new Plate()) { IsVertical = isVertical, Width = 203, Height = 203 };
        var viewer = new ScrollViewer(new VStack(splitter, new Plate { Height = 500 })) { Directions = ScrollDirections.Both };
        using var app = Show(viewer, 300, 150);
        var center = new PointF64(isVertical ? 20 : 101, isVertical ? 101 : 20);
        Touch(app, InputEventKind.PointerPressed, center);
        for (var way = 10; way <= 40; way += 10)
        {
            Touch(app, InputEventKind.PointerMoved, isVertical ? new PointF64(20, 101 - way) : new PointF64(101 - way, 20));
        }

        Touch(app, InputEventKind.PointerReleased, isVertical ? new PointF64(20, 61) : new PointF64(61, 20));
        app.FinishMotion();
        Assert.AreEqual(.3, splitter.Share, 1e-9);
        Assert.AreEqual(default, viewer.Offset);
    }

    [TestMethod]
    [DataRow(false, FlowDirection.LeftToRight, Key.Right, Key.Left)]
    [DataRow(false, FlowDirection.RightToLeft, Key.Left, Key.Right)]
    [DataRow(true, FlowDirection.LeftToRight, Key.Down, Key.Up)]
    public void Keys_MoveTheSeam(bool isVertical, FlowDirection direction, Key more, Key less)
    {
        var splitter = new Splitter(new Plate { MinWidth = 40, MinHeight = 40 }, new Plate { MinWidth = 30, MinHeight = 30 }) { IsVertical = isVertical };
        using var app = Show(splitter, 203, 203);
        app.Window.FlowDirection(direction);
        app.Turn();
        app.PressKey(Key.Tab);
        Assert.IsTrue(app.Find(Role.Splitter).IsFocused);
        app.PressKey(more);
        Assert.AreEqual(.58, splitter.Share, 1e-9);
        app.PressKey(less);
        app.PressKey(less);
        Assert.AreEqual(.42, splitter.Share, 1e-9);
        app.PressKey(Key.End);
        Assert.AreEqual(.85, splitter.Share, 1e-9);
        app.PressKey(Key.Home);
        Assert.AreEqual(.2, splitter.Share, 1e-9);
        app.PressKey(isVertical ? Key.Right : Key.Down);
        app.PressKey(more, KeyModifiers.Shift);
        Assert.AreEqual(.2, splitter.Share, 1e-9);
    }

    [TestMethod]
    public void FromRightToLeft_ThePointerMovesTheSameWay()
    {
        var splitter = new Splitter(new Plate(), new Plate()) { Share = .25 };
        using var app = Show(splitter, 203, 60);
        app.Window.FlowDirection(FlowDirection.RightToLeft);
        app.Turn();
        Assert.AreEqual(153, splitter.First!.GetPositionInWindow().X);
        Press(app, 151);
        Move(app, 131);
        Assert.AreEqual(.35, splitter.Share, 1e-9);
    }

    [TestMethod]
    public void ScreenReader_HearsAndMovesIt()
    {
        var share = new State<double>(.5);
        var splitter = new Splitter(new Plate { MinWidth = 40 }, new Plate { MinWidth = 40 }).Share(share);
        using var app = Show(splitter, 203, 60);
        var seam = app.Find(Role.Splitter, "Resize");
        Assert.AreEqual(new SemanticRange(.5, .2, .8, .08), seam.Node.Range);
        seam.Increase();
        Assert.AreEqual(.58, share.Value, 1e-9);
        seam.Decrease();
        seam.Decrease();
        Assert.AreEqual(.42, share.Value, 1e-9);
        seam.Fill("0.7");
        Assert.AreEqual(.7, share.Value, 1e-9);
        Assert.ThrowsExactly<TestFailedException>(() => seam.Fill("wide"));
        splitter.Name = "Files and text";
        app.Turn();
        app.ExpectTree("""
            Window "Splitter"
              Group "Files and text"
                Splitter "Resize" = 0.7 in 0.2..0.8
            """);
    }

    [TestMethod]
    public void ShareThatFollowsAFunction_CannotBeMoved()
    {
        var isWide = new State<bool>(false);
        var splitter = new Splitter(new Plate(), new Plate()).Share(() => isWide.Value ? .8 : .5);
        using var app = Show(splitter, 203, 60);
        Assert.AreEqual(SemanticActions.None, app.Find(Role.Splitter).Node.Actions & (SemanticActions.Increase | SemanticActions.SetValue | SemanticActions.Focus));
        app.MovePointer(new PointF64(101, 30));
        Assert.AreEqual(CursorShape.Default, app.Cursor);
        Press(app, 101);
        Move(app, 140);
        Assert.AreEqual(100, splitter.First!.Size.Width);
        isWide.Value = true;
        app.Turn();
        Assert.AreEqual(160, splitter.First.Size.Width);
    }

    [TestMethod]
    public void DisabledWhileItIsHeld_GoesBack()
    {
        var splitter = new Splitter(new Plate(), new Plate());
        using var app = Show(splitter, 203, 60);
        Press(app, 101);
        Move(app, 121);
        Assert.AreEqual(.6, splitter.Share, 1e-9);
        splitter.IsEnabled = false;
        app.Turn();
        Move(app, 151);
        Assert.AreEqual(.5, splitter.Share);
        splitter.IsEnabled = true;
        app.Turn();
        Move(app, 161);
        Assert.AreEqual(.5, splitter.Share);
    }

    [TestMethod]
    public void AFingerThatScrolls_LeavesTheSeam()
    {
        var splitter = new Splitter(new Plate(), new Plate()) { Width = 203, Height = 203 };
        var viewer = new ScrollViewer(new VStack(splitter, new Plate { Height = 500 }));
        using var app = Show(viewer, 300, 150);
        Touch(app, InputEventKind.PointerPressed, new PointF64(101, 100));
        Touch(app, InputEventKind.PointerMoved, new PointF64(105, 95));
        for (var y = 85; y > 40; y -= 10)
        {
            Touch(app, InputEventKind.PointerMoved, new PointF64(105, y));
        }

        Touch(app, InputEventKind.PointerReleased, new PointF64(105, 45));
        app.FinishMotion();
        Assert.IsGreaterThan(0, viewer.Offset.Y);
        Assert.AreEqual(.5, splitter.Share);
    }

    [TestMethod]
    public void AWindowThatIsTooSmall_KeepsTheShare_AndCutsBothPartsOff()
    {
        var clicks = "";
        var (one, other) = (new Button("1") { MinWidth = 80 }.Click(() => clicks += "1"), new Button("2") { MinWidth = 80 }.Click(() => clicks += "2"));
        var splitter = new Splitter(one, other) { Share = .75 };
        using var app = Show(splitter, 120, 40);
        app.SetScale(1.25);
        Assert.IsFalse(splitter.Children[2].IsFocusable);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Right);
        Assert.IsFalse(app.Find(Role.Splitter).Node.Actions.HasFlag(SemanticActions.Increase));
        Assert.AreEqual(.75, splitter.Share);

        // The first one is 80 wide, and is seen up to the seam at about 58.
        Assert.AreEqual(80, one.Size.Width);
        foreach (var x in new[] { 50, 70 })
        {
            app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = new PointF64(x, 20), Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
            app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = new PointF64(x, 20), Button = PointerButton.Left });
        }

        Assert.AreEqual("12", clicks);
        app.Resize(new SizeF64(403, 40));
        Assert.AreEqual(300, one.Size.Width);
    }

    [TestMethod]
    public void ASeamThatGoes_LosesTheKeyboardAndThePointer()
    {
        var (one, other) = (new Plate(), new Button("Other"));
        var splitter = new Splitter(one, other);
        using var app = Show(splitter, 203, 60);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Tab);
        Assert.IsInstanceOfType<SplitterHandle>(app.Window.FocusedVisual);
        one.IsVisible = false;
        app.Turn();
        Assert.IsNotInstanceOfType<SplitterHandle>(app.Window.FocusedVisual);
        one.IsVisible = true;
        app.Turn();
        Press(app, 101);
        Move(app, 121);
        one.IsVisible = false;
        app.Turn();
        one.IsVisible = true;
        app.Turn();
        Move(app, 141);
        Assert.AreEqual(.5, splitter.Share);
        Release(app, 141);
    }

    [TestMethod]
    public void HotReload_KeepsWhatAUserHasMoved()
    {
        var share = .5;
        using var app = new TestApplication(() => new Window("Splitter") { Width = 203, Height = 60, Content = new Splitter(new Plate(), new Plate()) { Share = share } }, scale: 1);
        share = .25;
        app.Run(() => HotReload.Reload(app.Application));
        Assert.AreEqual(.25, app.Find<Splitter>().Visual.Share);
        app.Find(Role.Splitter).Increase();
        share = .5;
        app.Run(() => HotReload.Reload(app.Application));
        Assert.AreEqual(.33, app.Find<Splitter>().Visual.Share, 1e-9);
    }

    [TestMethod]
    public void ASplitterWithoutRoomForItsParts_CutsThemOff()
    {
        var clicks = 0;
        var splitter = new Splitter(new Button("1") { MinWidth = 80 }.Click(() => clicks++), new Button("2") { MinWidth = 80 }.Click(() => clicks++)) { Width = 3, HorizontalAlignment = HorizontalAlignment.Start };
        using var app = Show(splitter, 200, 60);
        Assert.AreEqual(3, splitter.Size.Width);
        Press(app, 30);
        Release(app, 30);
        Assert.AreEqual(0, clicks);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhatTheAppSetsMeanwhile_Stays_WhenAPressIsCanceled(bool hasMoved)
    {
        var splitter = new Splitter(new Plate(), new Plate());
        using var app = Show(splitter, 203, 60);
        Press(app, 101);
        if (hasMoved)
        {
            Move(app, 121);
        }

        splitter.Share = .8;
        app.Turn();
        splitter.IsEnabled = false;
        app.Turn();
        Assert.AreEqual(.8, splitter.Share);
    }

    private static TestApplication Show(Visual content, double width, double height)
        => new(() => new Window("Splitter") { Width = width, Height = height, MinSize = default, Content = content }, scale: 1);

    private static void Press(TestApplication app, double x)
        => app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = new PointF64(x, 30), Button = PointerButton.Left, HeldButtons = PointerButtons.Left });

    private static void Move(TestApplication app, double x)
        => app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(x, 30), HeldButtons = PointerButtons.Left });

    private static void Release(TestApplication app, double x)
        => app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = new PointF64(x, 30), Button = PointerButton.Left });

    private static void Touch(TestApplication app, InputEventKind kind, PointF64 position) => app.Send(new InputEvent
    {
        Kind = kind,
        Position = position,
        PointerKind = PointerKind.Touch,
        PointerId = 3,
        Button = kind == InputEventKind.PointerMoved ? PointerButton.None : PointerButton.Left,
        HeldButtons = kind == InputEventKind.PointerReleased ? PointerButtons.None : PointerButtons.Left,
    });
}

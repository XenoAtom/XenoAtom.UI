// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Scrolling with everything that can do it.</summary>
[TestClass]
public sealed class ScrollTests
{
    private const double Step = 54;
    private static readonly PointF64 s_middle = new(50, 50);

    [TestMethod]
    public void Wheel_ScrollsToTheEnd()
    {
        var viewer = CreateRows(20);
        using var app = Show(viewer);
        Assert.AreEqual(new SizeF64(188, 100), viewer.Viewport.Size);
        Assert.AreEqual(new PointF64(0, 300), viewer.MaxOffset);
        Wheel(app, 0, 1);

        // The value is there at once, and the picture comes later.
        Assert.AreEqual(new PointF64(0, Step), viewer.Offset);
        var row = Row(viewer, 5);
        app.Advance(TimeSpan.FromMilliseconds(30));
        Assert.IsTrue(row.GetSeenBounds().Top is > 100 - Step and < 100, $"{row.GetSeenBounds()}");
        Assert.AreEqual(100 - Step, row.GetPositionInWindow().Y);
        app.FinishMotion();
        Assert.AreEqual(100 - Step, row.GetSeenBounds().Top);
        Assert.IsFalse(app.Window.View!.IsMoving);
        for (var i = 0; i < 10; i++)
        {
            Wheel(app, 0, 1);
        }

        Assert.AreEqual(300, viewer.Offset.Y);
        app.FinishMotion();
        Assert.AreEqual(80, Row(viewer, 19).GetSeenBounds().Top);
        Wheel(app, 0, -100);
        Assert.AreEqual(0, viewer.Offset.Y);
        app.FinishMotion();
        Assert.AreEqual(0, Row(viewer, 0).GetSeenBounds().Top);
    }

    [TestMethod]
    public void Pointer_FindsWhatIsSeen()
    {
        var viewer = CreateRows(20);
        using var app = Show(viewer);
        app.MovePointer(s_middle);
        Assert.IsTrue(Row(viewer, 2).IsHovered);
        viewer.Offset = new PointF64(0, 200);
        app.Turn();
        Assert.IsTrue(Row(viewer, 12).IsHovered, "The pointer rests, and another row has come below it.");
        Assert.IsFalse(Row(viewer, 2).IsHovered);

        // Beside the viewport nothing of the content takes the pointer.
        app.MovePointer(new PointF64(50, 130));
        Assert.IsFalse(Row(viewer, 16).IsHovered);
    }

    [TestMethod]
    public void Picture_IsCutAtTheViewport()
    {
        var viewer = CreateRows(20);
        using var app = Show(viewer);
        var before = app.Capture();
        viewer.Offset = new PointF64(0, 10);
        app.Turn();
        var bounds = BitmapComparison.Compare(before, app.Capture()).Bounds;
        Assert.IsTrue(bounds.Bottom <= 100, $"{bounds}");
        Assert.IsTrue(bounds.Top <= 1, $"{bounds}");
    }

    [TestMethod]
    public void ScrollRecordsNothing()
    {
        var viewer = CreateRows(100);
        using var app = Show(viewer);
        app.MovePointer(new PointF64(150, 130));
        var work = app.CountWork(() =>
        {
            viewer.ScrollTo(new PointF64(0, 500), Motion.Eighth);
            app.FinishMotion();
        });
        Assert.AreEqual(0, work.RecordedGroups);
        Assert.AreEqual(0, work.Measured);
        Assert.AreEqual(1, work.Scenes);
        Assert.IsGreaterThan(5, work.Frames);
    }

    [TestMethod]
    public void InnerOne_ScrollsUntilItsEnd_AndANewGestureScrollsTheOuterOne()
    {
        var inner = CreateRows(6);
        inner.Height = 60;
        var outer = new ScrollViewer(new VStack(inner, new Probe(50, 400))) { Height = 100 };
        using var app = Show(outer);
        Wheel(app, 0, 1);
        Wheel(app, 0, 1);
        Wheel(app, 0, 1);
        Assert.AreEqual(inner.MaxOffset, inner.Offset);
        Assert.AreEqual(default, outer.Offset, "The same gesture does not go on in the outer one.");
        app.Advance(TimeSpan.FromMilliseconds(500));
        Wheel(app, 0, 1);
        Assert.AreEqual(Step, outer.Offset.Y);
    }

    [TestMethod]
    public void NestedOne_CanTurnBackAtOnce()
    {
        var inner = CreateRows(6);
        inner.Height = 60;
        var outer = new ScrollViewer(new VStack(inner, new Probe(50, 400))) { Height = 100 };
        using var app = Show(outer);
        Wheel(app, 0, 10);
        Wheel(app, 0, -.5);
        Assert.AreEqual(inner.MaxOffset.Y - (Step / 2), inner.Offset.Y);
    }

    [TestMethod]
    public void VisualThatTakesTheWheel_GetsIt()
    {
        var taker = new WheelTaker { Width = 100, Height = 80 };
        var viewer = new ScrollViewer(new VStack(taker, new Probe(50, 400))) { Height = 100 };
        using var app = Show(viewer);
        Wheel(app, 0, 1);
        Assert.AreEqual(1, taker.Steps);
        Assert.AreEqual(default, viewer.Offset);

        // What it does not want goes to the scroll viewer.
        taker.IsFull = true;
        Wheel(app, 0, 1);
        Assert.AreEqual(1, taker.Steps);
        Assert.AreEqual(Step, viewer.Offset.Y);
    }

    [TestMethod]
    public void WheelWithControl_DoesNotScroll()
    {
        var viewer = CreateRows(20);
        using var app = Show(viewer);
        app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = s_middle, Scroll = new ScrollDelta(0, 1), Modifiers = KeyModifiers.Control });
        Assert.AreEqual(default, viewer.Offset);
    }

    [TestMethod]
    public void TouchPad_FollowsAtOnce()
    {
        var viewer = CreateRows(20);
        using var app = Show(viewer);
        Wheel(app, 0, .25, ScrollSource.Unknown);
        Assert.AreEqual(14, viewer.Offset.Y, "A quarter of a step, at a whole pixel.");
        Assert.AreEqual(-14, Row(viewer, 0).GetSeenBounds().Top);
        Assert.IsFalse(app.Window.View!.IsMoving);
        Wheel(app, 0, .25, ScrollSource.Unknown);
        Assert.AreEqual(27, viewer.Offset.Y, "What was cut off by the pixel is not lost.");
    }

    [TestMethod]
    public void Fingers_GiveALittleAtTheEnd()
    {
        var viewer = CreateRows(20);
        using var app = Show(viewer);
        for (var i = 0; i < 10; i++)
        {
            Wheel(app, 0, -.5, ScrollSource.Fingers, ScrollPhase.Touching);
        }

        Assert.AreEqual(default, viewer.Offset, "The app hears nothing of it.");
        var top = Row(viewer, 0).GetSeenBounds().Top;
        Assert.IsTrue(top is > 20 and < 100, $"{top}");
        Wheel(app, 0, 0, ScrollSource.Fingers, ScrollPhase.Ended);
        app.FinishMotion();
        Assert.AreEqual(0, Row(viewer, 0).GetSeenBounds().Top);
    }

    [TestMethod]
    public void Finger_PullsTheContentAndThrowsIt()
    {
        var clicks = 0;
        var viewer = new ScrollViewer(new VStack([.. Enumerable.Range(0, 100).Select(_ => (Visual)new Button("Row") { Height = 20 }.Click(() => clicks++))])) { Height = 100 };
        using var app = Show(viewer);
        Touch(app, InputEventKind.PointerPressed, 90);
        for (var i = 1; i <= 8; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(8));
            Touch(app, InputEventKind.PointerMoved, 90 - (i * 10));
        }

        // The way until it is clear that it scrolls is not a part of it.
        Assert.AreEqual(72, viewer.Offset.Y);
        app.Advance(TimeSpan.FromMilliseconds(8));
        Touch(app, InputEventKind.PointerReleased, 10);
        Assert.AreEqual(0, clicks, "It was no click.");
        var target = viewer.Offset.Y;
        Assert.IsTrue(target is > 300 and < 600, $"{target}");
        app.Advance(TimeSpan.FromMilliseconds(200));

        // A finger stops it.
        Touch(app, InputEventKind.PointerPressed, 50);
        var stopped = viewer.Offset.Y;
        Assert.IsTrue(stopped > 100 && stopped < target, $"{stopped}");
        app.Turn();
        Assert.IsFalse(app.Window.View!.IsMoving);
        Touch(app, InputEventKind.PointerReleased, 50);
        Assert.AreEqual(1, clicks, "A finger that does not move presses.");
    }

    [TestMethod]
    public void Thumb_FollowsTheHand()
    {
        var viewer = CreateRows(20);
        using var app = Show(viewer);
        var bar = viewer.VerticalBar!;
        Assert.AreEqual(RectF64.FromSize(0, 2, 12, 24), bar.Thumb);
        app.MovePointer(new PointF64(194, 10));
        Press(app, InputEventKind.PointerPressed, 10);
        Assert.IsTrue(bar.IsPressed);
        Press(app, InputEventKind.PointerMoved, 46);
        Assert.AreEqual(150, viewer.Offset.Y, "The half of the way.");
        Assert.IsFalse(app.Window.View!.IsMoving);
        Press(app, InputEventKind.PointerMoved, 500);
        Assert.AreEqual(300, viewer.Offset.Y);
        Press(app, InputEventKind.PointerMoved, 10);
        Assert.AreEqual(0, viewer.Offset.Y);
        Press(app, InputEventKind.PointerReleased, 10);
        Assert.IsFalse(bar.IsPressed);
        Press(app, InputEventKind.PointerMoved, 50);
        Assert.AreEqual(0, viewer.Offset.Y);

        // Beside the thumb, a press goes on by a page.
        Press(app, InputEventKind.PointerPressed, 90);
        Press(app, InputEventKind.PointerReleased, 90);
        Assert.AreEqual(50, viewer.Offset.Y);
        app.FinishMotion();
    }

    [TestMethod]
    public void Thumb_IsSeenWhereItIs()
    {
        var viewer = CreateRows(20);
        using var app = Show(viewer);
        Assert.IsTrue(IsThumb(3) && !IsThumb(96));
        viewer.Offset = new PointF64(0, 300);
        app.Turn();
        Assert.IsTrue(!IsThumb(3) && IsThumb(96));

        bool IsThumb(int y)
        {
            var bitmap = app.Capture();
            var row = bitmap.Pixels[(y * bitmap.Stride)..];
            return !row.Slice(194 * 4, 4).SequenceEqual(row.Slice(189 * 4, 4));
        }
    }

    [TestMethod]
    public void Keys_Scroll()
    {
        var viewer = CreateRows(20);
        using var app = Show(viewer);
        Assert.IsTrue(viewer.Focus(), "Nothing in it can have the keyboard, so it has it itself.");
        app.PressKey(Key.Down);
        Assert.AreEqual(Step, viewer.Offset.Y);
        app.PressKey(Key.PageDown);
        Assert.AreEqual(Step + 50, viewer.Offset.Y);
        app.PressKey(Key.End);
        Assert.AreEqual(300, viewer.Offset.Y);
        app.PressKey(Key.PageUp);
        Assert.AreEqual(250, viewer.Offset.Y);
        app.PressKey(Key.Home);
        Assert.AreEqual(0, viewer.Offset.Y);
        app.FinishMotion();
        Assert.AreEqual(0, Row(viewer, 0).GetSeenBounds().Top);
    }

    [TestMethod]
    public void WhatIsDisabledInside_LeavesTheKeyboardToTheViewer()
    {
        var panel = new VStack(new Button("Go") { Height = 400 }) { IsEnabled = false };
        var viewer = new ScrollViewer(panel) { Height = 100 };
        using var app = Show(viewer);
        Assert.IsTrue(viewer.IsFocusable);
        app.PressKey(Key.Tab);
        Assert.AreSame(viewer, app.Window.FocusedVisual);
        panel.IsEnabled = true;
        app.Turn();
        Assert.IsFalse(viewer.IsFocusable);
    }

    [TestMethod]
    public void Tab_ScrollsToTheControl()
    {
        var viewer = CreateButtons(10);
        using var app = Show(viewer);
        Assert.IsFalse(viewer.IsFocusable);
        for (var i = 0; i < 6; i++)
        {
            app.PressKey(Key.Tab);
        }

        app.FinishMotion();
        var button = app.Find(Role.Button, "Row 5");
        Assert.IsTrue(button.IsFocused);
        Assert.AreEqual(100 - 12, button.Bounds.Bottom, "With room around it.");
        for (var i = 0; i < 5; i++)
        {
            app.PressKey(Key.Tab, KeyModifiers.Shift);
        }

        app.FinishMotion();
        Assert.AreEqual(0, viewer.Offset.Y);
    }

    [TestMethod]
    public void Click_ScrollsFirst()
    {
        var viewer = CreateButtons(30);
        using var app = Show(viewer);
        var button = app.Find(Role.Button, "Row 20");
        Assert.IsFalse(button.IsVisible);
        button.Click();
        Assert.IsTrue(button.IsVisible);
        Assert.AreEqual("Row 20", viewer.Name);
        app.Find(Role.Button, "Row 0").Click();
        Assert.AreEqual("Row 0", viewer.Name);
    }

    [TestMethod]
    public void ScrollIntoView_GoesThroughAll()
    {
        var inner = CreateButtons(20);
        inner.Height = 70;
        var outer = new ScrollViewer(new VStack(new Probe(50, 300), inner, new Probe(50, 300))) { Height = 100 };
        using var app = Show(outer);
        var button = app.Find(Role.Button, "Row 15");
        button.ScrollIntoView();
        Assert.IsTrue(button.IsVisible);
        Assert.IsGreaterThan(0, inner.Offset.Y);
        Assert.IsGreaterThan(0, outer.Offset.Y);
        Assert.IsTrue(button.Bounds.Top >= 0 && button.Bounds.Bottom <= 100, $"{button.Bounds}");
    }

    [TestMethod]
    public void ScrollIntoView_FindsWhatWasJustAdded()
    {
        var stack = new VStack(new Probe(50, 500));
        var viewer = new ScrollViewer(stack) { Height = 100 };
        using var app = Show(viewer);
        app.Run(() =>
        {
            var added = new Probe(50, 20);
            stack.Add(added);
            added.ScrollIntoView();
        });
        Assert.AreEqual(420, viewer.Offset.Y);
        app.FinishMotion();
    }

    [TestMethod]
    public void WriteOfTheApp_Wins()
    {
        var viewer = CreateRows(100);
        using var app = Show(viewer);
        Wheel(app, 0, 5);
        app.Advance(TimeSpan.FromMilliseconds(30));
        viewer.Offset = new PointF64(0, 1000);
        app.Turn();
        Assert.AreEqual(-1000, Row(viewer, 0).GetSeenBounds().Top);
        Assert.IsFalse(app.Window.View!.IsMoving);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(1000, viewer.Offset.Y);
        viewer.Offset = new PointF64(-5, double.PositiveInfinity);
        app.Turn();
        Assert.AreEqual(viewer.MaxOffset, viewer.Offset);
        viewer.Offset = new PointF64(double.NaN, double.NaN);
        app.Turn();
        Assert.AreEqual(viewer.MaxOffset, viewer.Offset);
    }

    [TestMethod]
    public void Offset_CanBeAState_OrCalculated()
    {
        var state = new State<PointF64>(new PointF64(0, 100));
        var viewer = CreateRows(20);
        viewer.Bind.Offset.BindTo(state);
        using var app = Show(viewer);
        Assert.AreEqual(-100, Row(viewer, 0).GetSeenBounds().Top);
        Wheel(app, 0, 1);
        Assert.AreEqual(100 + Step, state.Value.Y);
        state.Value = default;
        app.FinishMotion();
        Assert.AreEqual(0, Row(viewer, 0).GetSeenBounds().Top);

        // The user cannot change what the app calculates.
        var twice = new State<double>(20);
        viewer.Bind.Offset.BindTo(new Computed<PointF64>(() => new PointF64(0, twice.Value * 2)));
        app.FinishMotion();
        Wheel(app, 0, 1);
        app.FinishMotion();
        Assert.AreEqual(-40, Row(viewer, 0).GetSeenBounds().Top);
        twice.Value = 30;
        app.Turn();
        Assert.AreEqual(-60, Row(viewer, 0).GetSeenBounds().Top);
    }

    [TestMethod]
    public void ContentThatShrinks_StaysAtItsEnd()
    {
        var probe = new Probe(50, 500);
        var viewer = new ScrollViewer(probe) { Height = 100 };
        using var app = Show(viewer);
        viewer.Offset = new PointF64(0, 400);
        app.Turn();
        probe.Wanted = new SizeF64(50, 200);
        app.Turn();
        Assert.AreEqual(100, viewer.Offset.Y);
        Assert.AreEqual(-100, probe.GetSeenBounds().Top);
        probe.Wanted = new SizeF64(50, 80);
        app.Turn();
        Assert.AreEqual(default, viewer.Offset);
        Assert.AreEqual(200, viewer.Viewport.Width, "No bar is necessary.");
        Assert.AreEqual(0, probe.GetSeenBounds().Top);
    }

    [TestMethod]
    public void OffsetBeforeTheFirstFrame_Counts_AlsoWhenItComesBack()
    {
        var viewer = CreateRows(20);
        viewer.Offset = new PointF64(0, 120);
        using var app = Show(new Around(viewer));
        Assert.AreEqual(120, viewer.Offset.Y);
        Assert.AreEqual(-120, Row(viewer, 0).GetSeenBounds().Top);
        viewer.IsVisible = false;
        app.Turn();
        viewer.IsVisible = true;
        app.Turn();
        Assert.AreEqual(-120, Row(viewer, 0).GetSeenBounds().Top);
        app.Window.Content = null;
        app.Turn();
        app.Window.Content = new Around(viewer);
        app.Turn();
        Assert.AreEqual(-120, Row(viewer, 0).GetSeenBounds().Top);
        Wheel(app, 0, 1);
        Assert.AreEqual(120 + Step, viewer.Offset.Y);
        viewer.Offset = default;
        app.Turn();
        Assert.AreEqual(0, Row(viewer, 0).GetSeenBounds().Top);
    }

    [TestMethod]
    public void BothDirections_AndRightToLeft()
    {
        var probe = new Probe(500, 400);
        var viewer = new ScrollViewer(probe) { Height = 100, Directions = ScrollDirections.Both };
        using var app = Show(viewer);
        Assert.AreEqual(new PointF64(500 - 188, 400 - 88), viewer.MaxOffset);
        Wheel(app, 1, 0);
        app.FinishMotion();
        Assert.AreEqual(-Step, probe.GetSeenBounds().Left);
        app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = s_middle, Scroll = new ScrollDelta(0, 1) { Source = ScrollSource.Wheel }, Modifiers = KeyModifiers.Shift });
        Assert.AreEqual(new PointF64(2 * Step, 0), viewer.Offset);
        viewer.FlowDirection = FlowDirection.RightToLeft;
        viewer.Offset = default;
        app.FinishMotion();
        Assert.AreEqual(200, probe.GetSeenBounds().Right);
        Assert.AreEqual(12, viewer.Viewport.Left, "The bar is at the left side.");
        Wheel(app, -1, 0);
        app.FinishMotion();
        Assert.AreEqual(Step, viewer.Offset.X);
        Assert.AreEqual(200 + Step, probe.GetSeenBounds().Right);
    }

    [TestMethod]
    public void LessMotion_IsThereAtOnce()
    {
        var viewer = CreateRows(20);
        using var app = Show(viewer);
        app.System.HasReducedMotion = true;
        Wheel(app, 0, 1);
        Assert.AreEqual(-Step, Row(viewer, 0).GetSeenBounds().Top);
        viewer.ScrollTo(new PointF64(0, 200), Motion.Quarter);
        app.Turn();
        Assert.AreEqual(-200, Row(viewer, 0).GetSeenBounds().Top);
        Assert.IsFalse(app.Window.View!.IsMoving);
    }

    [TestMethod]
    public void RowThatLeaves_StaysInItsPlaceInTheList()
    {
        var rows = new BindableList<int>(Enumerable.Range(0, 20));
        var viewer = new ScrollViewer(new VStack(new ForEach<int, int>(rows, static row => row, static _ => new Probe(60, 20) { Fill = ThemeColor.Ink }).Transition(Transition.Fade, Motion.Quarter))) { Height = 100 };
        using var app = Show(viewer);
        viewer.Offset = new PointF64(0, 200);
        app.Turn();
        rows.RemoveAt(12);
        app.Turn();
        app.Advance(TimeSpan.FromMilliseconds(30));
        var scene = app.Window.View!.Scenes.Shown;
        var found = 0;
        foreach (ref readonly var group in scene.Groups)
        {
            if (group.IsLeaving)
            {
                found++;
                Assert.AreEqual(240, group.Offset.Y);
                Assert.IsTrue(scene.Groups[scene.Groups[group.Parent].Parent].IsScrolled, "In the list, which is in the content.");
            }
        }

        Assert.AreEqual(1, found);
        app.FinishMotion();
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Pulse_ThatIsScrolledAway_DrawsNothing(bool isSoft)
    {
        var pulse = isSoft ? Pulse.Breathe(Motion.Quarter, 0) : Pulse.Blink(Motion.Quarter);
        var viewer = new ScrollViewer(new VStack(new Lamp(pulse), new Probe(20, 1000))) { Height = 100 };
        using var app = Show(viewer);
        var frames = app.FrameCount;
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsGreaterThan(frames, app.FrameCount);
        app.Run(() => viewer.Offset = new PointF64(0, 300));
        app.Advance(TimeSpan.FromMilliseconds(100));
        frames = app.FrameCount;
        app.Advance(TimeSpan.FromSeconds(5));
        Assert.AreEqual(frames, app.FrameCount);

        // It goes on when it is back.
        app.Run(() => viewer.Offset = default);
        app.Advance(TimeSpan.FromMilliseconds(100));
        frames = app.FrameCount;
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsGreaterThan(frames, app.FrameCount);
    }

    [TestMethod]
    public void Popup_GoesWithItsAnchor_AndClosesWithIt()
    {
        var viewer = CreateButtons(20);
        using var app = Show(viewer);
        var anchor = Row(viewer, 2);
        var menu = new Probe(30, 10) { Fill = ThemeColor.Ink };
        var layer = new Layer { Content = menu, Anchor = anchor, Side = PopupSide.Right };
        app.Run(() => layer.Open(anchor));
        var distance = menu.GetSeenBounds().Top - anchor.GetSeenBounds().Top;
        app.MovePointer(new PointF64(20, 95));
        app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(20, 95), Scroll = new ScrollDelta(0, 1) { Source = ScrollSource.Wheel } });
        for (var i = 0; i < 5; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(20));
            Assert.IsTrue(app.Window.View!.IsMoving);
            Assert.AreEqual(distance, menu.GetSeenBounds().Top - anchor.GetSeenBounds().Top, 1e-9);
            var scene = app.Window.View!.Scenes.Shown;
            var top = -1d;
            foreach (ref readonly var node in scene.Nodes)
            {
                if (node.Group >= 0 && scene.Groups[node.Group].Part == -4)
                {
                    top = scene.GetShownPlace(node.Group).Transform(node.Bounds).Top + 4;
                }
            }

            Assert.AreEqual(menu.GetSeenBounds().Top, top, 1, "What is drawn is where the tree says.");
        }

        app.FinishMotion();
        Assert.IsTrue(layer.IsOpen);
        Assert.AreEqual(60 - Step + distance, menu.GetSeenBounds().Top);
        viewer.Offset = new PointF64(0, 200);
        app.Turn();
        Assert.IsFalse(layer.IsOpen);
    }

    [TestMethod]
    public void Secret_IsCoveredOnItsWay()
    {
        var secret = new Secret { Width = 40, Height = 20 };
        var viewer = new ScrollViewer(new VStack(new Probe(40, 60), secret, new Probe(40, 400))) { Height = 100 };
        using var app = Show(viewer);
        Wheel(app, 0, .5);
        for (var i = 0; i < 5; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(20));
            var seen = app.Inspector.Render(new PictureRequest { ShowSecrets = true }).Bitmap!;
            var bounds = BitmapComparison.Compare(seen, app.Inspector.Render(default).Bitmap!).Bounds;
            var place = secret.GetSeenBounds();
            Assert.AreEqual(place.Top, bounds.Top, 1);
            Assert.AreEqual(place.Bottom, bounds.Bottom, 1);
        }
    }

    [TestMethod]
    public void Tree_SaysWhatCanBeSeen()
    {
        var viewer = CreateButtons(10);
        using var app = Show(viewer);
        Assert.IsTrue(app.Find(Role.Button, "Row 0").IsVisible);
        Assert.IsFalse(app.Find(Role.Button, "Row 9").IsVisible);
        var bar = app.Find(Role.ScrollBar);
        Assert.AreEqual(new SemanticRange(0, 0, 200, Step), bar.Node.Range);
        app.Find(Role.ScrollArea);
    }

    [TestMethod]
    [DoNotParallelize]
    public void Scroll_AllocatesNothing()
    {
        var viewer = CreateRows(200);
        using var app = Show(viewer);
        app.MovePointer(s_middle);
        var way = 1;
        Assert.AreEqual(0, app.Allocations(() =>
        {
            Wheel(app, 0, way);
            app.Advance(TimeSpan.FromMilliseconds(600));
            way = -way;
        }));
    }

    internal static ScrollViewer CreateRows(int count)
        => new(new VStack([.. Enumerable.Range(0, count).Select(i => (Visual)new Hoverable { Width = 60, Height = 20 })])) { Height = 100 };

    private static ScrollViewer CreateButtons(int count)
    {
        var viewer = new ScrollViewer { Height = 100 };
        viewer.Content = new VStack([.. Enumerable.Range(0, count).Select(i => (Visual)new Button($"Row {i}") { Height = 30 }.Click(() => viewer.Name = $"Row {i}"))]);
        return viewer;
    }

    private static Visual Row(ScrollViewer viewer, int index) => viewer.Content!.UntrackedChildren[index];

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 200, Height = 150, Content = new VStack(content) { HorizontalAlignment = HorizontalAlignment.Stretch } }.WithSoftScrolling(), Moving.Options);

    private static void Wheel(TestApplication app, double x, double y, ScrollSource source = ScrollSource.Wheel, ScrollPhase phase = ScrollPhase.Unknown)
        => app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = s_middle, Scroll = new ScrollDelta(x, y) { Source = source, Phase = phase } });

    private static void Touch(TestApplication app, InputEventKind kind, double y) => app.Send(new InputEvent
    {
        Kind = kind,
        Position = new PointF64(20, y),
        PointerKind = PointerKind.Touch,
        PointerId = 7,
        Button = kind == InputEventKind.PointerMoved ? PointerButton.None : PointerButton.Left,
    });

    private static void Press(TestApplication app, InputEventKind kind, double y)
        => app.Send(new InputEvent { Kind = kind, Position = new PointF64(194, y), Button = kind == InputEventKind.PointerMoved ? PointerButton.None : PointerButton.Left });

    private sealed class Around : Visual
    {
        public Around(Visual child)
        {
            (child.Parent as Around)?.RemoveChild(child);
            AddChild(child);
        }
    }

    private sealed class Hoverable : Visual
    {
        protected internal override bool IsPointerTarget => true;

        protected override void OnRender(Rendering.DrawContext context) => context.Fill(context.Bounds.Deflate(1), ThemeColor.Key);
    }

    private sealed class Lamp(Pulse pulse) : Visual
    {
        protected override SizeHints OnMeasure(Rendering.MeasureContext context) => new(new SizeF64(20, 20));

        protected override void OnRender(Rendering.DrawContext context)
        {
            using (context.Pulsing(pulse))
            {
                context.Fill(context.Bounds, ThemeColor.Signal);
            }
        }
    }

    private sealed class Secret : Visual
    {
        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.IsSecret) = (Role.PasswordBox, true);

        protected override void OnRender(Rendering.DrawContext context) => context.Fill(context.Bounds, ThemeColor.Accent);
    }

    private sealed class WheelTaker : Visual
    {
        public double Steps { get; private set; }

        public bool IsFull { get; set; }

        protected internal override bool IsPointerTarget => true;

        protected internal override bool IsScrollTarget => true;

        protected internal override void OnPointerScrolled(ref PointerEvent e)
        {
            if (!IsFull)
            {
                Steps += e.Scroll.Y;
                e.IsHandled = true;
            }
        }
    }
}

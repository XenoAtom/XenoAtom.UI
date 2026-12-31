// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Tests;

/// <summary>Both threads mean the same place in the end, whatever comes between a scroll and the frame that shows it.</summary>
[TestClass]
public sealed class ScrollAgreementTests : IDisposable
{
    private readonly ManualTime _time = new();
    private readonly Probe _content = new(50, 1000);
    private readonly ScrollViewer _viewer;
    private ScriptedRun? _run;

    public ScrollAgreementTests() => _viewer = new ScrollViewer(_content) { Height = 100 };

    private ScriptedRun Run => _run!;

    private Application App => _viewer.Window!.Application!;

    private double Top => _content.GetSeenBounds().Top;

    public void Dispose() => _run?.Dispose();

    [TestMethod]
    public void SceneThatWasNeverDrawn_IsNoLoss()
    {
        Start();
        ScrollAtOnce(300);
        _content.Wanted = new SizeF64(50, 200);
        TurnApp();
        Assert.AreEqual(100, _viewer.Offset.Y);
        _content.Wanted = new SizeF64(50, 1000);
        TurnApp();
        Settle();
        AssertAgree(100);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void HeldViewerThatIsDisabledWhileTheAppScrolls_GoesWhereTheAppWants(bool isSameTurn)
    {
        Start();
        Pan(90, 60);
        _viewer.ScrollTo(new PointF64(0, 300), Motion.Quarter);
        if (!isSameTurn)
        {
            Tick(3);
        }

        _viewer.IsEnabled = false;
        Tick(3);
        _content.Fill = ThemeColor.Ink;
        Tick(3);
        Touch(InputEventKind.PointerReleased, 60);
        _viewer.IsEnabled = true;
        Settle();
        AssertAgree(300);
    }

    [TestMethod]
    public void WhatIsToldOfAViewerThatWasHiddenSince_IsIgnored()
    {
        Start();
        var late = new ToldScroll(_viewer.Number, _viewer.ScrollVersion, 1, new PointF64(0, 54));
        _viewer.IsVisible = false;
        Run.Turn();
        _viewer.IsVisible = true;
        Run.Turn();
        _viewer.Scroller!.OnScrolled(late);
        Settle();
        AssertAgree(0);
    }

    [TestMethod]
    public void ContentThatShrinksWhileTheAppScrolls_IsNeverSeenBeyondItsEnd()
    {
        Start();
        ScrollAtOnce(300);
        Pan(90, 20);
        Touch(InputEventKind.PointerReleased, 20);
        Tick(2);
        _content.Wanted = new SizeF64(50, 200);
        _viewer.ScrollTo(new PointF64(0, 50), Motion.Quarter);
        for (var i = 0; i < 100; i++)
        {
            Tick();
            Assert.IsGreaterThanOrEqualTo(-100, Top);
        }

        Settle();
        AssertAgree(50);
    }

    [TestMethod]
    public void FingerOnADisabledViewer_StopsNothing()
    {
        Start();
        _viewer.IsEnabled = false;
        _viewer.ScrollTo(new PointF64(0, 300), Motion.Quarter);
        Tick(3);
        Touch(InputEventKind.PointerPressed, 50);
        Touch(InputEventKind.PointerReleased, 50);
        Settle();
        AssertAgree(300);
    }

    [TestMethod]
    public void FingerThatHasLostItsViewer_DoesNotGetItBack()
    {
        Start();
        Pan(90, 60);
        _viewer.Offset = new PointF64(0, 100);
        _viewer.IsEnabled = false;
        Run.Turn();
        _viewer.IsEnabled = true;
        Run.Turn();
        Touch(InputEventKind.PointerMoved, 20);
        Settle();
        AssertAgree(100);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void LessMotionThatIsWantedMeanwhile_EndsAScroll(bool isHeld)
    {
        Start();
        if (isHeld)
        {
            Pan(90, 60);
        }

        _viewer.ScrollTo(new PointF64(0, 300), Motion.Quarter);
        if (isHeld)
        {
            Tick(3);
        }
        else
        {
            TurnApp();
        }

        Run.Platform.Sink.SettingsChanged(new SystemSettings { HasReducedMotion = true });
        TurnApp();
        Tick();
        AssertAgree(300);
    }

    [TestMethod]
    public void AnotherTargetWhileFramesAreRejected_IsStillAWay()
    {
        Start();
        Run.Window.Answers.Enqueue(PresentResult.Later);
        _viewer.ScrollTo(new PointF64(0, 100), Motion.Quarter);
        Run.Turn();
        _viewer.ScrollTo(new PointF64(0, 300), Motion.Quarter);
        Run.Turn();
        AssertBeginsAfterASecond();
        Settle();
        AssertAgree(300);
    }

    [TestMethod]
    public void WheelWhileThereIsNoImageForAFrame_IsStillAWay()
    {
        Start();
        Run.Window.Answers.Enqueue(PresentResult.Later);
        _content.Fill = ThemeColor.Ink;
        Run.Turn();
        Wheel(3);
        Run.Turn();
        AssertBeginsAfterASecond();
        Settle();
        AssertAgree(162);
    }

    [TestMethod]
    public void AnotherTargetAfterAHitch_IsStillAWay()
    {
        Start();
        _viewer.ScrollTo(new PointF64(0, 300), Motion.Quarter);
        Tick(2);
        Assert.IsTrue(Run.Window.IsFrameWanted);
        _time.Advance(TimeSpan.FromSeconds(1));
        _viewer.ScrollTo(new PointF64(0, 500), Motion.Quarter);
        TurnApp();
        Run.Window.TellFrame(Now);
        Run.Turn();
        Assert.IsGreaterThan(-150, Top);
        Settle();
        AssertAgree(500);
    }

    [TestMethod]
    public void DirectionThatWasSeen_DoesNotWaitForTheOther()
    {
        _content.Wanted = new SizeF64(1000, 1000);
        _viewer.Directions = ScrollDirections.Both;
        Start();
        _viewer.ScrollTo(new PointF64(0, 300), Motion.Quarter);
        Tick(8);
        var seen = Top;
        Run.Window.Answers.Enqueue(PresentResult.Later);
        _viewer.ScrollTo(new PointF64(300, 300), Motion.Quarter);
        Tick();
        _time.Advance(TimeSpan.FromSeconds(2));
        Run.Window.TellFrame(Now);
        Run.Turn();
        var bounds = _content.GetSeenBounds();
        Assert.IsTrue(seen > -300 && bounds.Top == -300 && bounds.Left > -100, $"{seen} {bounds}");
    }

    [TestMethod]
    public void FirstFrameThatTakesLong_IsNotTheWholeWay()
    {
        Start();
        _time.Advance(TimeSpan.FromMilliseconds(100));
        Run.Window.Presenting = () =>
        {
            Run.Window.Presenting = null;
            _time.Advance(TimeSpan.FromMilliseconds(400));
        };
        Wheel(3);
        Run.Turn();
        var first = Top;
        Tick();
        Assert.IsTrue(first < 0 && Top < first && Top > -60, $"{first} {Top}");
        Settle();
        AssertAgree(162);
    }

    [TestMethod]
    public void EndOfTheFingersWithAKey_LetsTheContentGo()
    {
        Start();
        Pull();
        Assert.IsGreaterThan(10, Top);
        Wheel(0, ScrollPhase.Ended, modifiers: KeyModifiers.Control);
        Settle();
        AssertAgree(0);
    }

    [TestMethod]
    public void TouchPad_KeepsItsViewerOnlyUntilItsEnd()
    {
        var other = new ScrollViewer(new Probe(50, 1000)) { Height = 100 };
        Start(other);
        Wheel(1, ScrollPhase.Touching);
        Wheel(1, ScrollPhase.Gliding, y: 150);
        Wheel(1, ScrollPhase.Gliding, y: 150);
        Run.Turn();
        Assert.AreEqual((162, 0), (_viewer.Offset.Y, other.Offset.Y));

        // Nobody tells the end of this one.
        Wheel(1, ScrollPhase.Touching);
        _time.Advance(TimeSpan.FromSeconds(2));
        Wheel(1, ScrollPhase.Touching, y: 150);
        Run.Turn();
        Assert.AreEqual((216, 54), (_viewer.Offset.Y, other.Offset.Y));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Dialog_TakesTheContentFromTheFinger(bool isLayer)
    {
        Start();
        Pan(50, 90);
        Assert.IsGreaterThan(10, Top);
        Action close;
        if (isLayer)
        {
            var layer = new Layer { Content = new Probe(20, 20), IsModal = true };
            layer.Open(_viewer.Window!);
            close = layer.Close;
        }
        else
        {
            var dialog = new Window("Dialog") { Width = 100, Height = 50, Owner = _viewer.Window, IsModal = true };
            App.Show(dialog);
            close = dialog.Close;
        }

        Settle();
        Assert.AreEqual(0, Top);
        close();
        Run.Turn();
        Touch(InputEventKind.PointerMoved, 20);
        Settle();
        AssertAgree(0);
    }

    [TestMethod]
    public void ThumbOfContentThatComesBack_FollowsAtOnce()
    {
        Start();
        Pull();
        Wheel(0, ScrollPhase.Ended);
        Tick();
        Assert.IsGreaterThan(5, Top);
        Mouse(InputEventKind.PointerPressed, 3);
        Mouse(InputEventKind.PointerMoved, 5);
        Mouse(InputEventKind.PointerReleased, 5);
        Settle();
        Assert.IsGreaterThan(5, _viewer.Offset.Y);
        AssertAgree(_viewer.Offset.Y);
    }

    [TestMethod]
    public void MotionOfAScrollThatChangesNothing_IsNotForALaterOne()
    {
        Start();
        ScrollAtOnce(900);
        _viewer.ScrollTo(new PointF64(0, 1000), Motion.Quarter);
        Settle();
        Wheel(-1);
        Settle();
        AssertAgree(846);
        _viewer.Offset = new PointF64(0, 1000);
        Run.Turn();
        AssertAgree(900);
    }

    [TestMethod]
    public void HeldContentThatFitsNow_IsAtItsStart()
    {
        Start();
        Pull();
        Assert.IsGreaterThan(10, Top);
        _content.Wanted = new SizeF64(50, 60);
        Run.Turn();
        Assert.AreEqual(0, Top);
    }

    [TestMethod]
    public void FingerThatPressesAgain_LetsTheContentGo()
    {
        Start();
        Pan(50, 90);
        Assert.IsGreaterThan(10, Top);
        Touch(InputEventKind.PointerPressed, 50);
        Touch(InputEventKind.PointerReleased, 50);
        Settle();
        AssertAgree(0);
    }

    [TestMethod]
    public void ScrollWhileAFrameIsShown_ComesAfterIt()
    {
        Start();
        var seen = double.NaN;
        Run.Window.Presenting = () =>
        {
            Run.Window.Sink.Input(CreateWheel(.5, ScrollPhase.Touching));
            Run.Window.Presenting = () =>
            {
                Run.Window.Presenting = null;
                seen = Top;
            };
        };
        _content.Fill = ThemeColor.Ink;
        Run.Turn();
        Assert.AreEqual(0, seen, "The user has seen the frame without it.");
        Settle();
        AssertAgree(27);
    }

    private double Now => TimeSpan.FromTicks(_time.GetTimestamp()).TotalMilliseconds;

    private void Start(params ReadOnlySpan<Visual> more)
    {
        _run = new ScriptedRun(new ScriptedPlatform(), new Window("Test") { Width = 200, Height = 220, Content = new VStack([_viewer, .. more]) { Spacing = 0, HorizontalAlignment = HorizontalAlignment.Stretch } }, _time, hasSoftScrolling: true);
        _run.Turn();
    }

    /// <summary>The app works and publishes, and the window thread does nothing.</summary>
    private void TurnApp() => App.Loop.Turn();

    private void ScrollAtOnce(double offset)
    {
        _viewer.Offset = new PointF64(0, offset);
        Run.Turn();
        AssertAgree(offset);
    }

    private void AssertAgree(double offset)
    {
        Assert.AreEqual((offset, -offset), (_viewer.Offset.Y, Top));
        Assert.IsFalse(_viewer.Window!.View!.IsMoving);
    }

    private void AssertBeginsAfterASecond()
    {
        Assert.AreEqual(0, Top);
        _time.Advance(TimeSpan.FromSeconds(1));
        Run.Window.TellFrame(Now);
        Run.Turn();
        Assert.IsTrue(Top is < 0 and > -40, $"{Top}");
    }

    private void Tick(int count = 1)
    {
        for (var i = 0; i < count; i++)
        {
            _time.Advance(TimeSpan.FromMilliseconds(8));
            if (Run.Window.IsFrameWanted)
            {
                Run.Window.TellFrame(Now);
            }

            Run.Turn();
        }
    }

    private void Settle()
    {
        Run.Turn();
        for (var i = 0; i < 400 && Run.Window.IsFrameWanted; i++)
        {
            Tick();
        }
    }

    private void Pull()
    {
        for (var i = 0; i < 4; i++)
        {
            Wheel(-.5, ScrollPhase.Touching);
        }

        Run.Turn();
    }

    private void Pan(double from, double to)
    {
        Touch(InputEventKind.PointerPressed, from);
        for (var i = 1; i <= 5; i++)
        {
            Tick();
            Touch(InputEventKind.PointerMoved, from + ((to - from) * i / 5));
        }
    }

    private void Wheel(double steps, ScrollPhase phase = ScrollPhase.Unknown, double y = 50, KeyModifiers modifiers = KeyModifiers.None)
    {
        Run.Window.Sink.Input(CreateWheel(steps, phase, y) with { Modifiers = modifiers });
        Run.Turn();
    }

    private static InputEvent CreateWheel(double steps, ScrollPhase phase, double y = 50) => new()
    {
        Kind = InputEventKind.PointerScrolled,
        Position = new PointF64(20, y),
        Scroll = new ScrollDelta(0, steps) { Source = phase == ScrollPhase.Unknown ? ScrollSource.Wheel : ScrollSource.Fingers, Phase = phase },
    };

    private void Touch(InputEventKind kind, double y) => Send(kind, new PointF64(20, y), PointerKind.Touch);

    private void Mouse(InputEventKind kind, double y) => Send(kind, new PointF64(194, y), PointerKind.Mouse);

    private void Send(InputEventKind kind, PointF64 position, PointerKind pointer)
    {
        Run.Window.Sink.Input(new InputEvent
        {
            Kind = kind,
            Position = position,
            PointerKind = pointer,
            PointerId = pointer == PointerKind.Touch ? 7 : 0,
            Button = kind == InputEventKind.PointerMoved ? PointerButton.None : PointerButton.Left,
        });
        Run.Turn();
    }
}

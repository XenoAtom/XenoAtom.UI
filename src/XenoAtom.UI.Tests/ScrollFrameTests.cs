// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Tests;

/// <summary>A scroll whose frames are not shown, or that nobody may see or use.</summary>
[TestClass]
public sealed class ScrollFrameTests
{
    private readonly ManualTime _time = new();
    private readonly Probe _content = new(50, 1000);
    private readonly ScrollViewer _viewer;

    public ScrollFrameTests() => _viewer = new ScrollViewer(_content) { Height = 100 };

    [TestMethod]
    [DataRow(PresentResult.Later)]
    [DataRow(PresentResult.Again)]
    [DataRow(PresentResult.Hidden)]
    public void RejectedFrame_StillMovesTheHover(PresentResult result)
    {
        var rows = new VStack(new Target(), new Target(), new Target(), new Target(), new Target(), new Target(), new Target(), new Target()) { Spacing = 0 };
        _viewer.Content = rows;
        using var run = Start();
        run.Window.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(20, 10) });
        run.Turn();
        Assert.IsTrue(rows.Children[0].IsHovered);
        run.Window.Answers.Enqueue(result);
        Wheel(run, .5, ScrollSource.Unknown);
        run.Turn();
        if (result == PresentResult.Hidden)
        {
            run.Window.Sink.Exposed();
            run.Turn();
        }

        Tick(run);
        Assert.AreEqual(27, _viewer.Offset.Y);
        Assert.IsTrue(rows.Children[1].IsHovered);
        Assert.IsFalse(rows.Children[0].IsHovered);
    }

    [TestMethod]
    public void OffsetThatNobodyHasSeen_IsNotSeen()
    {
        using var run = Start();
        run.Window.Answers.Enqueue(PresentResult.Later);
        _viewer.Offset = new PointF64(0, 100);
        run.Turn();
        Assert.AreEqual(0, _content.GetSeenBounds().Top);
        Tick(run);
        Assert.AreEqual(-100, _content.GetSeenBounds().Top);
    }

    [TestMethod]
    [DataRow(false, 1)]
    [DataRow(true, 1)]
    [DataRow(false, 3)]
    public void WayWhoseFirstFramesAreRejected_BeginsWithTheFirstOneThatIsSeen(bool isWheel, int rejected)
    {
        using var run = Start();
        for (var i = 0; i < rejected; i++)
        {
            run.Window.Answers.Enqueue(PresentResult.Later);
        }

        if (isWheel)
        {
            Wheel(run, 3, ScrollSource.Wheel);
        }
        else
        {
            _viewer.ScrollTo(new PointF64(0, 162), Motion.Quarter);
        }

        run.Turn();
        for (var i = 0; i < rejected; i++)
        {
            Assert.AreEqual(0, _content.GetSeenBounds().Top);
            _time.Advance(TimeSpan.FromSeconds(1));
            run.Window.TellFrame(Now);
            run.Turn();
        }

        Assert.IsTrue(_content.GetSeenBounds().Top is < 0 and > -40, $"{_content.GetSeenBounds().Top}");
        for (var i = 0; i < 200 && run.Window.IsFrameWanted; i++)
        {
            Tick(run);
        }

        Assert.AreEqual(-162, _content.GetSeenBounds().Top);
    }

    [TestMethod]
    public void WindowBehindAModalOne_DoesNotScroll()
    {
        using var run = Start();
        var dialog = new Window("Dialog") { Width = 100, Height = 50, Owner = _viewer.Window, IsModal = true };
        _viewer.Window!.Application!.Show(dialog);
        run.Turn();
        Wheel(run, 1, ScrollSource.Wheel);
        run.Turn();
        Assert.AreEqual(0, _viewer.Offset.Y);
        dialog.Close();
        run.Turn();
        Wheel(run, 1, ScrollSource.Wheel);
        run.Turn();
        Assert.AreEqual(54, _viewer.Offset.Y);
    }

    [TestMethod]
    public void ScrollInAHiddenWindow_IsThereWhenItComesBack()
    {
        using var run = Start();
        run.Window.Sink.StateChanged(WindowState.Hidden);
        run.Turn();
        _viewer.ScrollTo(new PointF64(0, 200), Motion.Quarter);
        run.Turn();
        run.Window.Sink.StateChanged(WindowState.Active);
        run.Turn();
        Assert.AreEqual(-200, _content.GetSeenBounds().Top);
        Assert.IsFalse(_viewer.Window!.View!.IsMoving);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(25)]
    [DataRow(1_666_667)]
    public void TimedCurve_EndsAtTheTick(long ticks)
    {
        var duration = TimeSpan.FromTicks(ticks);
        var start = TimeSpan.FromDays(3);
        Assert.AreEqual(start + duration, MotionCurve.Linear(0, 1, start, duration).End);
        Assert.AreEqual(start + duration, MotionCurve.Ease(0, 1, 0, start, duration).End);
        Assert.AreEqual(TimeSpan.MaxValue, MotionCurve.Linear(0, 1, TimeSpan.MaxValue - TimeSpan.FromTicks(1), TimeSpan.FromTicks(5)).End);
    }

    private double Now => TimeSpan.FromTicks(_time.GetTimestamp()).TotalMilliseconds;

    private ScriptedRun Start()
    {
        var run = new ScriptedRun(new ScriptedPlatform(), new Window("Test") { Width = 200, Height = 150, Content = new VStack(_viewer) }, _time, hasSoftScrolling: true);
        run.Turn();
        return run;
    }

    private void Tick(ScriptedRun run)
    {
        _time.Advance(TimeSpan.FromMilliseconds(8));
        if (run.Window.IsFrameWanted)
        {
            run.Window.TellFrame(Now);
        }

        run.Turn();
    }

    private static void Wheel(ScriptedRun run, double y, ScrollSource source)
        => run.Window.Sink.Input(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(20, 10), Scroll = new ScrollDelta(0, y) { Source = source } });

    private sealed class Target : Visual
    {
        public Target() => (Width, Height) = (60, 20);

        protected internal override bool IsPointerTarget => true;
    }
}

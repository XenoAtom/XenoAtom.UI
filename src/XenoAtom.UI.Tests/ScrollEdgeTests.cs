// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.Reactive;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What can go wrong while the content, the app or the hardware changes in the middle of a scroll.</summary>
[TestClass]
public sealed class ScrollEdgeTests
{
    private const double Step = 54;

    private static readonly PointF64 s_middle = new(50, 50);

    private readonly Probe _content = new(50, 1000);

    [TestMethod]
    public void ContentThatShrinksWhileItGlides_StopsAtItsEnd()
    {
        var viewer = CreateViewer();
        using var app = Show(viewer);
        Throw(app);
        Assert.IsGreaterThan(200, viewer.Offset.Y);
        _content.Wanted = new SizeF64(50, 200);
        app.Turn();
        AssertNeverBeyond(app, 100);
        Assert.AreEqual((100, -100), (viewer.Offset.Y, Top));
        Assert.IsFalse(app.Window.View!.IsMoving);
    }

    [TestMethod]
    public void ContentThatShrinksAfterAGlide_StopsAtItsEnd()
    {
        var viewer = CreateViewer();
        using var app = Show(viewer);
        Throw(app);
        app.FinishMotion();
        _content.Wanted = new SizeF64(50, 200);
        app.Turn();
        Assert.AreEqual((100, -100), (viewer.Offset.Y, Top));
    }

    [TestMethod]
    public void ContentThatShrinksUnderTheFinger_GivesAtTheNewEnd()
    {
        var viewer = CreateViewer();
        using var app = Show(viewer);
        viewer.Offset = new PointF64(0, 300);
        app.Turn();
        Touch(app, InputEventKind.PointerPressed, 90);
        Touch(app, InputEventKind.PointerMoved, 60);
        _content.Wanted = new SizeF64(50, 200);
        app.Turn();
        Assert.IsTrue(Top is < -100 and > -200, $"{Top}");
        Assert.AreEqual(100, viewer.Offset.Y);
        app.Advance(TimeSpan.FromMilliseconds(100));
        Touch(app, InputEventKind.PointerReleased, 60);
        app.FinishMotion();
        Assert.AreEqual((100, -100), (viewer.Offset.Y, Top));
    }

    [TestMethod]
    [DataRow(1000, 900)]
    [DataRow(-10, 0)]
    [DataRow(50.3, 50)]
    [DataRow(double.NaN, 0)]
    [DataRow(double.PositiveInfinity, 900)]
    public void CalculatedOffset_AlwaysGoesBack(double offset, double expected)
    {
        var viewer = CreateViewer();
        viewer.Bind.Offset.BindTo(new Computed<PointF64>(() => new PointF64(0, offset)));
        using var app = Show(viewer);
        Assert.AreEqual(-expected, Top);
        for (var i = 0; i < 2; i++)
        {
            Wheel(app, 0, expected > 0 ? -1 : 1);
            app.FinishMotion();
            Assert.AreEqual(-expected, Top);
        }
    }

    [TestMethod]
    public void CalculatedOffset_IsFollowedWhenThereIsMoreRoom()
    {
        var viewer = CreateViewer();
        viewer.Bind.Offset.BindTo(new Computed<PointF64>(() => new PointF64(0, 500)));
        using var app = Show(viewer);
        _content.Wanted = new SizeF64(50, 200);
        app.Turn();
        Assert.AreEqual(-100, Top);
        _content.Wanted = new SizeF64(50, 1000);
        app.Turn();
        Assert.AreEqual(-500, Top);
    }

    [TestMethod]
    public void OffsetThatComesLate_IsNeverBeyondTheEnd()
    {
        var viewer = CreateViewer();
        using var app = Show(viewer);
        _content.Wanted = new SizeF64(50, 200);
        app.Turn();
        app.Run(() => viewer.Scroller!.OnScrolled(new ToldScroll(viewer.Number, viewer.ScrollVersion, 1, new PointF64(0, 250))));
        Assert.AreEqual(100, viewer.Offset.Y);
    }

    [TestMethod]
    public void MotionOfAScroll_IsNotForAnotherOne()
    {
        var viewer = CreateViewer();
        using var app = Show(viewer);
        viewer.ScrollTo(default, Motion.Quarter);
        app.Turn();
        viewer.Offset = new PointF64(0, 200);
        app.Turn();
        Assert.AreEqual(-200, Top);
        viewer.ScrollTo(new PointF64(0, 300), Motion.Quarter);
        viewer.Offset = new PointF64(0, 100);
        app.Turn();
        Assert.AreEqual(-100, Top);
    }

    [TestMethod]
    public void ViewerThatIsDisabled_DoesNotScroll()
    {
        var viewer = CreateViewer();
        using var app = Show(viewer);
        viewer.IsEnabled = false;
        app.Turn();
        Wheel(app, 0, 1);
        Wheel(app, 0, .5, ScrollSource.Fingers, ScrollPhase.Touching);
        Wheel(app, 0, 0, ScrollSource.Fingers, ScrollPhase.Ended);
        Throw(app);
        Press(app, InputEventKind.PointerPressed, 90);
        Press(app, InputEventKind.PointerReleased, 90);
        app.FinishMotion();
        Assert.AreEqual((0, 0), (viewer.Offset.Y, Top));
        viewer.IsEnabled = true;
        app.Turn();
        Wheel(app, 0, 1);
        Assert.AreEqual(Step, viewer.Offset.Y);
    }

    [TestMethod]
    public void ViewerThatIsDisabledUnderTheFinger_LetsGo()
    {
        var viewer = CreateViewer();
        using var app = Show(viewer);
        Touch(app, InputEventKind.PointerPressed, 20);
        Touch(app, InputEventKind.PointerMoved, 40);
        Touch(app, InputEventKind.PointerMoved, 80);
        Assert.IsGreaterThan(10, Top);
        viewer.IsEnabled = false;
        app.Turn();
        app.FinishMotion();
        Assert.AreEqual(0, Top);
        viewer.IsEnabled = true;
        app.Turn();
        Touch(app, InputEventKind.PointerMoved, 20);
        Assert.AreEqual(0, viewer.Offset.Y, "It is the same finger, but it has lost the content.");
    }

    [TestMethod]
    public void OuterViewer_ScrollsWhenTheInnerOneIsDisabled()
    {
        var inner = CreateViewer();
        inner.IsEnabled = false;
        var outer = new ScrollViewer(new VStack(inner, new Probe(50, 500))) { Height = 120 };
        using var app = Show(outer);
        Wheel(app, 0, 1);
        Assert.AreEqual((0, Step), (inner.Offset.Y, outer.Offset.Y));
    }

    [TestMethod]
    public void FingersThatRestOnTheTouchPad_StillLetGo()
    {
        var viewer = CreateViewer();
        using var app = Show(viewer);
        Pull(app);
        app.Advance(TimeSpan.FromMilliseconds(500));
        Assert.IsGreaterThan(10, Top, "The fingers are still there.");
        Wheel(app, 0, 0, ScrollSource.Fingers, ScrollPhase.Ended);
        app.FinishMotion();
        Assert.AreEqual(0, Top);
    }

    [TestMethod]
    public void WheelAfterFingersThatNeverLeft_BringsTheContentBack()
    {
        var other = CreateRows();
        var viewer = CreateViewer();
        using var app = Show(new VStack(viewer, other) { Spacing = 0 });
        Pull(app);
        app.Advance(TimeSpan.FromMilliseconds(500));
        Wheel(app, 0, 1, at: new PointF64(50, 120));
        app.FinishMotion();
        Assert.AreEqual((0, Step), (Top, other.Offset.Y));
    }

    [TestMethod]
    public void GlideAfterAPullBeyondTheEnd_ComesBackSoftly()
    {
        var viewer = CreateViewer();
        using var app = Show(viewer);
        Pull(app);
        var last = Top;
        Assert.IsGreaterThan(10, last);
        for (var i = 0; i < 20; i++)
        {
            Wheel(app, 0, -.2, ScrollSource.Fingers, ScrollPhase.Gliding);
            app.Advance(TimeSpan.FromMilliseconds(8));
            Assert.IsTrue(Top <= last && last - Top < 8, $"{last} -> {Top}");
            last = Top;
        }

        Wheel(app, 0, 0, ScrollSource.Fingers, ScrollPhase.Ended);
        app.FinishMotion();
        Assert.AreEqual(0, Top);
    }

    [TestMethod]
    [DataRow(PointerKind.Touch, 8)]
    [DataRow(PointerKind.Mouse, 0)]
    public void OtherPointerThatIsCanceled_ChangesNothing(PointerKind kind, int id)
    {
        var viewer = CreateViewer();
        using var app = Show(viewer);
        Touch(app, InputEventKind.PointerPressed, 90);
        Touch(app, InputEventKind.PointerMoved, 70);
        app.Send(new InputEvent { Kind = InputEventKind.PointerCanceled, PointerKind = kind, PointerId = id, Position = s_middle });
        var before = viewer.Offset.Y;
        Touch(app, InputEventKind.PointerMoved, 50);
        Assert.AreEqual(before + 20, viewer.Offset.Y);
        app.Send(new InputEvent { Kind = InputEventKind.PointerCanceled, PointerKind = PointerKind.Touch, PointerId = 7, Position = s_middle });
        Touch(app, InputEventKind.PointerMoved, 30);
        Assert.AreEqual(before + 20, viewer.Offset.Y);
    }

    [TestMethod]
    public void ViewerThatGoesAndComesBack_IsNotUnderTheFingerAnyMore()
    {
        var viewer = CreateViewer();
        using var app = Show(viewer);
        Touch(app, InputEventKind.PointerPressed, 90);
        Touch(app, InputEventKind.PointerMoved, 80);
        viewer.IsVisible = false;
        app.Turn();
        Touch(app, InputEventKind.PointerMoved, 60);
        viewer.IsVisible = true;
        app.Turn();
        var before = viewer.Offset.Y;
        Touch(app, InputEventKind.PointerMoved, 40);
        Touch(app, InputEventKind.PointerReleased, 40);
        Assert.AreEqual(before, viewer.Offset.Y);
    }

    [TestMethod]
    public void ThrowToTheSide_MovesNothingThatCannotGoThere()
    {
        var viewer = CreateViewer();
        using var app = Show(viewer);
        Touch(app, InputEventKind.PointerPressed, 90, 90);
        for (var i = 1; i <= 7; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(8));
            Touch(app, InputEventKind.PointerMoved, 90 - (i * 10), 90 - (i * 10));
        }

        Touch(app, InputEventKind.PointerReleased, 20, 20);
        for (var i = 0; i < 40; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(16));
            Assert.AreEqual(0, _content.GetSeenBounds().Left);
        }
    }

    [TestMethod]
    public void Thumb_ReachesTheEndOfContentThatHasGrown()
    {
        _content.Wanted = new SizeF64(50, 400);
        var viewer = CreateViewer();
        using var app = Show(viewer);
        Press(app, InputEventKind.PointerPressed, 10);
        _content.Wanted = new SizeF64(50, 1000);
        app.Turn();
        Press(app, InputEventKind.PointerMoved, 98);
        Assert.AreEqual(900, viewer.Offset.Y);
    }

    [TestMethod]
    public void LessMotion_EndsAScrollThatIsOnItsWay()
    {
        var viewer = CreateViewer();
        using var app = Show(viewer);
        Wheel(app, 0, 3);
        app.Advance(TimeSpan.FromMilliseconds(16));
        Assert.IsGreaterThan(-3 * Step, Top);
        app.System.HasReducedMotion = true;
        app.Turn();
        Assert.AreEqual(-3 * Step, Top);
        Assert.IsFalse(app.Window.View!.IsMoving);
    }

    [TestMethod]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    [DataRow(double.NegativeInfinity)]
    [DataRow(-double.MaxValue)]
    [DataRow(double.MaxValue)]
    public void NumbersThatMakeNoSense_BreakNothing(double number)
    {
        var viewer = CreateViewer();
        using var app = Show(viewer);
        Wheel(app, 0, 1);
        Wheel(app, 0, number);
        Wheel(app, number, number, ScrollSource.Fingers, ScrollPhase.Touching);
        Wheel(app, number, 0, ScrollSource.Fingers, ScrollPhase.Touching);
        Wheel(app, 0, -number, ScrollSource.Fingers, ScrollPhase.Touching);
        Wheel(app, 0, 0, ScrollSource.Fingers, ScrollPhase.Ended);
        Touch(app, InputEventKind.PointerPressed, 50);
        Touch(app, InputEventKind.PointerMoved, 30);
        app.Advance(TimeSpan.FromMilliseconds(8));
        Touch(app, InputEventKind.PointerMoved, number);
        app.Advance(TimeSpan.FromMilliseconds(8));
        Touch(app, InputEventKind.PointerMoved, -number);
        Touch(app, InputEventKind.PointerReleased, number);
        Touch(app, InputEventKind.PointerReleased, 30);
        app.FinishMotion();
        Assert.IsTrue(viewer.Offset.Y is >= 0 and <= 900);
        Assert.AreEqual(-viewer.Offset.Y, Top);
        viewer.Offset = default;
        app.Turn();
        Wheel(app, 0, 1);
        Assert.AreEqual(Step, viewer.Offset.Y);
    }

    [TestMethod]
    public void OtherScale_BringsTheContentToAPixel()
    {
        var viewer = CreateViewer();
        using var app = Show(viewer);
        Wheel(app, 0, 1);
        app.FinishMotion();
        app.SetScale(1.25);
        app.Turn();
        Assert.AreEqual(54.4, viewer.Offset.Y, 1e-9);
        Assert.AreEqual(-54.4, Top, 1e-9);
        Assert.IsFalse(app.Window.View!.IsMoving);
    }

    [TestMethod]
    public void ShortAndFastSwipe_ThrowsTheContent()
    {
        var viewer = CreateViewer();
        using var app = Show(viewer);
        Touch(app, InputEventKind.PointerPressed, 90);
        app.Advance(TimeSpan.FromMilliseconds(16));
        Touch(app, InputEventKind.PointerMoved, 10);
        Assert.AreEqual(72, viewer.Offset.Y, "Only the way until it scrolls is lost.");
        Touch(app, InputEventKind.PointerReleased, 10);
        Assert.IsGreaterThan(200, viewer.Offset.Y);
    }

    private double Top => _content.GetSeenBounds().Top;

    private ScrollViewer CreateViewer() => new(_content) { Height = 100 };

    private static ScrollViewer CreateRows() => new(new Probe(50, 1000)) { Height = 100 };

    private static TestApplication Show(Visual content) => new(() => new Window("Test")
    {
        Width = 200, Height = 220, Content = new VStack(content) { HorizontalAlignment = HorizontalAlignment.Stretch },
    }.WithSoftScrolling(), Moving.Options);

    private void AssertNeverBeyond(TestApplication app, double max)
    {
        for (var i = 0; i < 60; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(16));
            Assert.IsTrue(Top >= -max, $"{Top}");
        }
    }

    private static void Pull(TestApplication app)
    {
        for (var i = 0; i < 4; i++)
        {
            Wheel(app, 0, -.5, ScrollSource.Fingers, ScrollPhase.Touching);
        }
    }

    private static void Throw(TestApplication app)
    {
        Touch(app, InputEventKind.PointerPressed, 90);
        for (var i = 1; i <= 7; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(8));
            Touch(app, InputEventKind.PointerMoved, 90 - (i * 10));
        }

        Touch(app, InputEventKind.PointerReleased, 20);
    }

    private static void Wheel(TestApplication app, double x, double y, ScrollSource source = ScrollSource.Wheel, ScrollPhase phase = ScrollPhase.Unknown, PointF64? at = null)
        => app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = at ?? s_middle, Scroll = new ScrollDelta(x, y) { Source = source, Phase = phase } });

    private static void Touch(TestApplication app, InputEventKind kind, double y, double x = 20) => app.Send(new InputEvent
    {
        Kind = kind,
        Position = new PointF64(x, y),
        PointerKind = PointerKind.Touch,
        PointerId = 7,
        Button = kind == InputEventKind.PointerMoved ? PointerButton.None : PointerButton.Left,
    });

    private static void Press(TestApplication app, InputEventKind kind, double y)
        => app.Send(new InputEvent { Kind = kind, Position = new PointF64(194, y), Button = kind == InputEventKind.PointerMoved ? PointerButton.None : PointerButton.Left });
}

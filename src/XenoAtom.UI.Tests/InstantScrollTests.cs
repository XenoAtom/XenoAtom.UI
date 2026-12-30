// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>By default the next frame shows the content where a step of the user brings it, and then nothing moves.</summary>
[TestClass]
public sealed class InstantScrollTests
{
    private static readonly PointF64 s_middle = new(60, 50);

    public static IEnumerable<object[]> Ways =>
    [
        ["Wheel"], ["Wheel sideways"], ["Whole numbers of an unknown source"], ["Page of the bar"], ["Page Down"], ["Down"], ["End"], ["Tab"], ["ScrollIntoView"],
    ];

    [TestMethod]
    [DynamicData(nameof(Ways))]
    public void Step_IsThereInTheNextFrame(string way)
    {
        using var app = Show(isAnimated: false, out var viewer);
        app.MovePointer(s_middle);
        for (var i = 0; i < 2; i++)
        {
            var before = viewer.Offset;
            Scroll(app, viewer, way);
            Assert.AreNotEqual(before, viewer.Offset);
            AssertIsThere(app, viewer);
            if (way is "End" or "Tab" or "ScrollIntoView")
            {
                break;
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Ways))]
    public void Step_HasAWay_WhenTheAppAsksForIt(string way)
    {
        using var app = Show(isAnimated: true, out var viewer);
        app.MovePointer(s_middle);
        Scroll(app, viewer, way);
        Assert.IsTrue(app.Window.View!.IsMoving);
        Assert.AreNotEqual(viewer.Offset, GetSeen(viewer));
        app.FinishMotion();
        AssertIsThere(app, viewer);
    }

    /// <summary>What a touch pad gives in small parts never has a way of its own, whatever the theme says.</summary>
    [TestMethod]
    [DataRow(false, ScrollSource.Fingers, 1)]
    [DataRow(true, ScrollSource.Fingers, 1)]
    [DataRow(true, ScrollSource.Fingers, .37)]
    [DataRow(true, ScrollSource.Unknown, .37)]
    public void TouchPad_ReachesTheContentAtOnce(bool isAnimated, ScrollSource source, double lines)
    {
        using var app = Show(isAnimated, out var viewer);
        app.MovePointer(s_middle);
        for (var i = 0; i < 5; i++)
        {
            var before = viewer.Offset.Y;
            Send(app, 0, lines, source, source == ScrollSource.Fingers ? ScrollPhase.Touching : ScrollPhase.Unknown);
            Assert.AreEqual(before + (lines * viewer.Step), viewer.Offset.Y, 1);
            Assert.AreEqual(viewer.Offset, GetSeen(viewer));
            if (!isAnimated)
            {
                // Otherwise the rows below the pointer fade.
                AssertIsThere(app, viewer);
            }
        }
    }

    /// <summary>A step against the way that a finger has thrown the content ends this way. It counts from what the user sees, and nothing empty comes into view.</summary>
    [TestMethod]
    [DataRow(1d, ScrollSource.Wheel)]
    [DataRow(3d, ScrollSource.Wheel)]
    [DataRow(.4, ScrollSource.Fingers)]
    public void StepAgainstAThrow_CountsFromWhatIsSeen(double lines, ScrollSource source)
    {
        using var app = Show(isAnimated: false, out var viewer);
        Touch(app, InputEventKind.PointerPressed, 75);
        for (var y = 55; y >= 15; y -= 20)
        {
            app.Advance(TimeSpan.FromMilliseconds(16));
            Touch(app, InputEventKind.PointerMoved, y);
        }

        Touch(app, InputEventKind.PointerReleased, 15);
        app.Advance(TimeSpan.FromMilliseconds(32));
        var seen = GetSeen(viewer).Y;
        Assert.IsGreaterThan(seen + 20, viewer.Offset.Y, "It is on its way.");
        Send(app, 0, -lines, source, source == ScrollSource.Fingers ? ScrollPhase.Gliding : ScrollPhase.Unknown);
        Assert.AreEqual(Math.Max(0, seen - (lines * viewer.Step)), viewer.Offset.Y, 1);
        Assert.AreEqual(viewer.Offset, GetSeen(viewer));

        // The window has asked for this frame before.
        app.Advance(TimeSpan.FromSeconds(1) / 60);
        AssertIsThere(app, viewer);
    }

    /// <summary>What a finger has pulled beyond the end comes back softly, but a step of the wheel does not wait for it.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void StepWhileTheContentComesBack_IsThereAtOnce(bool isAnimated)
    {
        using var app = Show(isAnimated, out var viewer);
        Touch(app, InputEventKind.PointerPressed, 15);
        for (var y = 30; y <= 75; y += 15)
        {
            app.Advance(TimeSpan.FromMilliseconds(100));
            Touch(app, InputEventKind.PointerMoved, y);
        }

        app.Advance(TimeSpan.FromMilliseconds(100));
        Touch(app, InputEventKind.PointerReleased, 75);
        app.Advance(TimeSpan.FromMilliseconds(32));
        Assert.IsLessThan(-3, GetSeen(viewer).Y, "It is beyond its end.");
        Send(app, 0, 1, ScrollSource.Wheel);
        Assert.AreEqual(viewer.Step, viewer.Offset.Y, 1);
        Assert.AreEqual(!isAnimated, viewer.Offset == GetSeen(viewer));
        app.FinishMotion();
        AssertIsThere(app, viewer);
    }

    /// <summary>A theme that a part of the window gets for the first time counts for the next step.</summary>
    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void ThemeOfAPart_CountsForTheNextStep(bool isAnimated, bool isOfTheParent)
    {
        using var app = Show(!isAnimated, out var viewer);
        app.MovePointer(s_middle);
        app.Run(() => (isOfTheParent ? viewer.Parent! : viewer).Use(Theme.Nocturne with { AnimatesControls = isAnimated }));
        app.FinishMotion();
        Scroll(app, viewer, "Wheel");
        Assert.AreEqual(viewer.Step, viewer.Offset.Y, 1);
        Assert.AreEqual(isAnimated, app.Window.View!.IsMoving);
        Assert.AreEqual(!isAnimated, viewer.Offset == GetSeen(viewer));
    }

    /// <summary>Each scroll viewer around a visual goes there as its own theme says.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ScrollIntoView_AsksEachViewer(bool isInnerAnimated)
    {
        var target = new Button("Target");
        var inner = new ScrollViewer(new VStack(new Probe(50, 300), target)) { Height = 60, Width = 100 };
        var outer = new ScrollViewer(new VStack(new Probe(50, 300), inner)) { Height = 100, Width = 150 };
        inner.Use(Theme.Nocturne with { AnimatesControls = isInnerAnimated });
        outer.Use(Theme.Nocturne with { AnimatesControls = !isInnerAnimated });
        using var app = Show(new VStack(outer), isAnimated: false);
        app.Run(target.ScrollIntoView);
        Assert.AreEqual(!isInnerAnimated, inner.Offset == GetSeen(inner));
        Assert.AreEqual(isInnerAnimated, outer.Offset == GetSeen(outer));
        app.FinishMotion();
        Assert.IsTrue(inner.Offset.Y > 0 && outer.Offset.Y > 0);
        AssertIsThere(app, outer);
    }

    /// <summary>Something that wants the wheel for itself leaves a touch pad to the viewer around it.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TouchPad_OverANumberBoxWithTheKeyboard_ReachesTheContentAtOnce(bool isAnimated)
    {
        var box = new NumberBox<int> { Height = 60, Width = 140 };
        var viewer = new ScrollViewer(new VStack(new Probe(50, 20), box, new Probe(50, 500))) { Height = 100, Width = 150 };
        using var app = Show(new VStack(viewer), isAnimated);
        box.Focus();
        app.MovePointer(s_middle);
        app.FinishMotion();
        Send(app, 0, .5, ScrollSource.Fingers, ScrollPhase.Touching);
        Assert.IsGreaterThan(0, viewer.Offset.Y);
        Assert.AreEqual(viewer.Offset, GetSeen(viewer));
    }

    [TestMethod]
    public void WayOfTheApp_StaysAWay_AndAStepOnItIsThereAtOnce()
    {
        using var app = Show(isAnimated: false, out var viewer);
        app.MovePointer(s_middle);
        app.Run(() => viewer.ScrollTo(new PointF64(0, 400), Motion.Quarter));
        app.Advance(TimeSpan.FromMilliseconds(100));
        var seen = GetSeen(viewer).Y;
        Assert.IsTrue(seen is > 0 and < 390, $"{seen}");
        Scroll(app, viewer, "Wheel");
        Assert.AreEqual(400 + viewer.Step, viewer.Offset.Y);
        Assert.IsGreaterThanOrEqualTo(seen + viewer.Step - 1, GetSeen(viewer).Y);
        Assert.IsLessThan(viewer.Offset.Y - 10, GetSeen(viewer).Y, "The way of the app goes on.");
        app.FinishMotion();
        AssertIsThere(app, viewer);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void KeysOfAList_ScrollAtOnce(bool isAnimated)
    {
        var list = CreateList(100);
        using var app = Show(list, isAnimated);
        list.Focus();
        app.FinishMotion();
        app.PressKey(Key.PageDown);
        app.PressKey(Key.PageDown);
        Assert.IsGreaterThan(0, list.ScrollPart.Offset.Y);
        Assert.AreEqual(isAnimated, app.Window.View!.IsMoving);
        app.FinishMotion();
        AssertIsThere(app, list.ScrollPart);
    }

    /// <summary>The app sets the motion of the rows itself, so the theme does not count.</summary>
    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void Rows_GlideOnlyWhenTheListSaysSo(bool hasMotion, bool isAnimated)
    {
        var items = new BindableList<int>(Enumerable.Range(0, 100));
        var list = CreateList(items);
        using var app = Show(list, isAnimated);
        if (hasMotion)
        {
            app.Run(() => list.RowMotion = Motion.Eighth);
        }

        app.Run(() => items.Insert(1, 1000));
        Assert.AreEqual(hasMotion, app.Window.View!.IsMoving);
        app.FinishMotion();
    }

    private static void Scroll(TestApplication app, ScrollViewer viewer, string way)
    {
        switch (way)
        {
            case "Wheel":
                Send(app, 0, 1, ScrollSource.Wheel);
                break;
            case "Wheel sideways":
                Send(app, 1, 0, ScrollSource.Wheel);
                break;
            case "Whole numbers of an unknown source":
                Send(app, 0, 1, ScrollSource.Unknown);
                break;
            case "Page of the bar":
                var bar = viewer.VerticalBar!;
                var place = bar.GetPositionInWindow();
                var press = new InputEvent { Kind = InputEventKind.PointerPressed, Position = new PointF64(place.X + (bar.Size.Width / 2), place.Y + bar.Size.Height - 2), Button = PointerButton.Left };
                app.Send(press);
                app.Send(press with { Kind = InputEventKind.PointerReleased });
                break;
            case "ScrollIntoView":
                app.Run(() => viewer.Content!.UntrackedChildren[20].ScrollIntoView());
                break;
            case "Tab":
                app.Run(() => viewer.Content!.UntrackedChildren[9].Focus());
                app.PressKey(Key.Tab);
                break;
            default:
                if (app.Window.FocusedVisual is null)
                {
                    app.Run(() => viewer.Content!.UntrackedChildren[0].Focus());
                }

                app.PressKey(way switch { "Page Down" => Key.PageDown, "Down" => Key.Down, _ => Key.End });
                break;
        }
    }

    private static void Send(TestApplication app, double x, double y, ScrollSource source, ScrollPhase phase = ScrollPhase.Unknown)
        => app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = s_middle, Scroll = new ScrollDelta(x, y) { Source = source, Phase = phase } });

    private static void Touch(TestApplication app, InputEventKind kind, double y) => app.Send(new InputEvent
    {
        Kind = kind,
        Position = new PointF64(60, y),
        PointerKind = PointerKind.Touch,
        PointerId = 7,
        Button = kind == InputEventKind.PointerMoved ? PointerButton.None : PointerButton.Left,
    });

    private static TestApplication Show(bool isAnimated, out ScrollViewer viewer)
    {
        viewer = new ScrollViewer(new VStack([.. Enumerable.Range(0, 60).Select(static i => (Visual)new Button($"Row {i}") { Height = 24, Width = 500 })])) { Directions = ScrollDirections.Both, Height = 100, Width = 150 };
        return Show(new VStack(viewer), isAnimated);
    }

    private static TestApplication Show(Visual content, bool isAnimated) => new(() =>
    {
        var window = new Window("Test") { Width = 200, Height = 150, Content = content };
        return isAnimated ? window.WithAnimatedControls() : window;
    });

    private static ListView<int, int> CreateList(int count) => CreateList(new BindableList<int>(Enumerable.Range(0, count)));

    private static ListView<int, int> CreateList(BindableList<int> items) => new(items, static i => i, static item => new TextBlock(() => $"Item {item.Value}"));

    private static PointF64 GetSeen(ScrollViewer viewer)
    {
        var (content, around) = (viewer.Content!.GetSeenBounds(), viewer.GetSeenBounds());
        return new PointF64(around.Left + viewer.Viewport.Left - content.Left, around.Top + viewer.Viewport.Top - content.Top);
    }

    private static void AssertIsThere(TestApplication app, ScrollViewer viewer)
    {
        Assert.AreEqual(viewer.Offset, GetSeen(viewer));
        Assert.IsFalse(app.Window.View!.IsMoving);
        Assert.IsNull(app.Platform.NextFrame);
        var picture = app.Capture();
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsTrue(picture.Pixels.SequenceEqual(app.Capture().Pixels), "It stays as the next frame was.");
    }
}

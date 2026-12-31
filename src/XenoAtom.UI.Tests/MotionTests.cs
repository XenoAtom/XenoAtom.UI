// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Scenes;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Visuals that move on the window thread, from the scene alone.</summary>
[TestClass]
public sealed class MotionTests
{
    // The highest speed of a spring without a bounce is this part of its way in one duration.
    private const double HighestSpeed = Math.Tau / Math.E;

    private static readonly TimeSpan s_frame = TimeSpan.FromMilliseconds(8);

    private readonly Probe _room = new(0, 10);
    private readonly Probe _moving = new(20, 10);
    private readonly ManualTime _time = new();

    [TestMethod]
    public void Animate_GlidesWithoutTheApplication()
    {
        using var test = Start(Motion.Quarter);
        MoveTo(200);
        test.Turn();
        Assert.AreEqual(200, _moving.Position.X, "The value changes at once.");
        var (scene, rendered) = (_moving.Window!.SceneNumber, _moving.Rendered);
        var start = View.Timing.Time;
        var last = Seen;
        Assert.IsLessThan(20, last);
        var frames = 0;
        while (test.Window.IsFrameWanted)
        {
            Tick(test);
            Assert.IsGreaterThanOrEqualTo(last, Seen);
            last = Seen;
            Assert.AreEqual(last, _moving.GetSeenBounds().Left, 1e-9, "Both threads calculate the same place.");
            Assert.IsLessThan(200, ++frames);
        }

        Assert.AreEqual(200, last);
        Assert.IsGreaterThan(60, frames, "A quarter takes about half a second.");
        Assert.AreEqual((scene, rendered), (_moving.Window.SceneNumber, _moving.Rendered));
        Assert.IsFalse(View.IsMoving);
        Assert.AreEqual(0, _time.ActiveTimers);
    }

    [TestMethod]
    public void FirstFrameThatIsLate_ShowsTheStart()
    {
        using var test = Start(Motion.Quarter);
        test.Window.Answers.Enqueue(PresentResult.Later);
        MoveTo(200);
        test.Turn();
        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(0, _moving.GetSeenBounds().Left);

        // The start of the motion is long ago, but nobody has seen it.
        test.Window.TellFrame(Now.TotalMilliseconds);
        test.Turn();
        Assert.IsGreaterThan(0, Seen);
        Assert.IsLessThan(200 * HighestSpeed * .016, Seen);
        AssertArrives(test, 200);
    }

    [TestMethod]
    public void LayoutThatIsSlow_TakesNothingFromTheMotion()
    {
        using var test = Start(Motion.Eighth);
        var slow = new Computed<SizeF64>(() =>
        {
            _time.Advance(TimeSpan.FromSeconds(1));
            return new SizeF64(100, 10);
        });
        _room.Bind.Wanted.BindTo(slow);
        test.Turn();
        Assert.IsLessThan(20, Seen);
        AssertArrives(test, 100);
    }

    [TestMethod]
    public void NewTarget_ContinuesFromTheFrameThatWasSeen()
    {
        var random = new Random(5);
        using var test = Start(new Motion(TimeSpan.FromMilliseconds(400), .2));
        var last = Seen;
        var speed = 0d;
        for (var i = 0; i < 20; i++)
        {
            MoveTo(random.Next(0, 300));
            _time.Advance(s_frame);
            test.Turn();
            Check();
            for (var j = random.Next(1, 40); j > 0 && test.Window.IsFrameWanted; j--)
            {
                Tick(test);
                Check();
            }
        }

        void Check()
        {
            // The spring pulls with at most this force for its way and its speed, so a frame cannot change the speed more.
            var frequency = Math.Tau / .4;
            var next = (Seen - last) / s_frame.TotalSeconds;
            var limit = ((frequency * frequency * 500) + (2 * frequency * 4000)) * s_frame.TotalSeconds * 2;
            Assert.IsLessThan(limit, Math.Abs(next - speed));
            Assert.IsLessThan(40, Math.Abs(Seen - last), "It has jumped.");
            (last, speed) = (Seen, next);
        }
    }

    [TestMethod]
    public void NewTargetAfterFramesThatWereNotShown_ContinuesFromTheLastOneThatWas()
    {
        using var test = Start(Motion.Quarter);
        MoveTo(200);
        test.Turn();
        for (var i = 0; i < 10; i++)
        {
            Tick(test);
        }

        var seen = Seen;
        for (var i = 0; i < 20; i++)
        {
            test.Window.Answers.Enqueue(PresentResult.Later);
            Tick(test);
        }

        Assert.AreEqual(seen, _moving.GetSeenBounds().Left, "The old frame is still on the display.");
        MoveTo(0);
        test.Turn();
        test.Window.TellFrame(Now.TotalMilliseconds);
        test.Turn();
        Assert.IsLessThan(200 * HighestSpeed / .5 * .03, Math.Abs(Seen - seen));
        AssertArrives(test, 0);
    }

    [TestMethod]
    public void NewTargetBeforeTheFirstFrame_StartsWhereItWas()
    {
        using var test = Start(Motion.Quarter);
        test.Window.Answers.Enqueue(PresentResult.Later);
        MoveTo(200);
        test.Turn();
        _time.Advance(TimeSpan.FromMilliseconds(300));
        MoveTo(100);
        test.Runner.Turn();
        test.Window.TellFrame(Now.TotalMilliseconds);
        test.Turn();
        Assert.IsLessThan(10, Seen);
        AssertArrives(test, 100);
    }

    [TestMethod]
    public void ChangeWhileTheWindowIsHidden_IsThereAtOnce()
    {
        using var test = Start(Motion.Quarter);
        test.Window.Sink.StateChanged(WindowState.Hidden);
        MoveTo(200);
        test.Turn();
        test.Window.Sink.StateChanged(WindowState.None);
        test.Turn();
        Assert.AreEqual(200, Seen);
        Assert.IsFalse(test.Window.IsFrameWanted);

        // The next change is seen again.
        MoveTo(0);
        test.Turn();
        Assert.IsGreaterThan(150, Seen);
        AssertArrives(test, 0);
    }

    [TestMethod]
    public void ChangeBeforeTheFirstFrameOfTheWindow_IsThereAtOnce()
    {
        var platform = new ScriptedPlatform { Created = static window => window.Answers.Enqueue(PresentResult.Later) };
        using var test = new ScriptedRun(platform, CreateWindow(Motion.Quarter), _time);
        test.Turn();
        MoveTo(200);
        test.Turn();
        test.Window.TellFrame(8);
        test.Turn();
        Assert.AreEqual(200, Seen);
    }

    [TestMethod]
    public void WindowThatIsResized_TakesItsContentAlong()
    {
        _moving.HorizontalAlignment = HorizontalAlignment.End;
        using var test = new ScriptedRun(new ScriptedPlatform(), new Window("Test") { Width = 300, Height = 100, Content = _moving.Animate(Motion.Quarter) }, _time);
        test.Turn();
        Assert.AreEqual(280, Seen);
        test.Window.Resize(400, 100);
        test.Turn();
        Assert.AreEqual(380, Seen);
        Assert.IsFalse(test.Window.IsFrameWanted);
        _moving.Wanted = new SizeF64(120, 10);
        test.Turn();
        Tick(test);
        var rest = Seen - 280;
        Assert.IsGreaterThan(50, rest);
        test.Window.Resize(300, 100);
        test.Turn();
        Assert.AreEqual(180 + rest, Seen, 20, "It is on its way to the edge as before.");
        AssertArrives(test, 180);
    }

    [TestMethod]
    public void ReducedMotion_IsThereAtOnce_AndStopsWhatMoves()
    {
        using var test = Start(Motion.Quarter);
        MoveTo(200);
        test.Turn();
        Tick(test);
        test.Platform.Sink.SettingsChanged(new SystemSettings { HasReducedMotion = true });
        test.Turn();
        Assert.AreEqual(200, Seen);
        MoveTo(0);
        test.Turn();
        Assert.AreEqual(0, Seen);
        Tick(test);
        Assert.IsFalse(test.Window.IsFrameWanted);
    }

    [TestMethod]
    public void VisualThatComesBack_IsThereAtOnce()
    {
        using var test = Start(Motion.Quarter);
        _moving.IsVisible = false;
        test.Turn();
        MoveTo(200);
        test.Turn();
        _moving.IsVisible = true;
        test.Turn();
        Assert.AreEqual(200, Seen);
        Assert.IsFalse(test.Window.IsFrameWanted);
    }

    [TestMethod]
    public void VisualThatGrows_ShowsMore()
    {
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 40, Content = new HStack(_moving.Animate(Motion.Quarter)) }, Moving.Options);
        _moving.Wanted = new SizeF64(200, 10);
        app.Turn();
        Assert.AreEqual(200, _moving.Size.Width);
        var last = 0;
        for (var i = 0; i < 10; i++)
        {
            var width = GetWidth();
            Assert.IsGreaterThanOrEqualTo(last, width);
            last = width;
            app.Advance(TimeSpan.FromMilliseconds(30));
            Assert.IsTrue(i > 0 || width < 40, $"{width}");
        }

        Assert.IsTrue(last is > 100 and < 200, $"{last}");
        app.FinishMotion();
        Assert.AreEqual(200, GetWidth());
        _moving.Wanted = new SizeF64(50, 10);
        app.Turn();
        Assert.AreEqual(50, GetWidth());
        app.FinishMotion();
        Assert.IsFalse(View.IsMoving);

        int GetWidth()
        {
            var bitmap = app.Capture();
            var empty = bitmap.Pixels.Slice((5 * bitmap.Stride) + (299 * 4), 4).ToArray();
            var width = 0;
            while (!bitmap.Pixels.Slice((5 * bitmap.Stride) + (width * 4), 4).SequenceEqual(empty))
            {
                width++;
            }

            return width;
        }
    }

    [TestMethod]
    public void MotionInAnother_AddsUp()
    {
        var inner = new Probe(0, 10);
        var small = new Probe(5, 5);
        var around = new HStack(inner, small.Animate(Motion.Quarter)) { Spacing = 0 };
        using var test = new ScriptedRun(new ScriptedPlatform(), new Window("Test") { Content = new HStack(_room, around.Animate(Motion.Quarter)) { Spacing = 0 } }, _time);
        test.Turn();
        _room.Wanted = new SizeF64(100, 10);
        inner.Wanted = new SizeF64(50, 10);
        test.Turn();
        for (var i = 0; i < 12; i++)
        {
            Tick(test);
        }

        var (outer, whole) = (around.GetSeenBounds().Left, small.GetSeenBounds().Left);
        Assert.IsTrue(outer is > 20 and < 95, $"{outer}");
        Assert.AreEqual(outer * 1.5, whole, .1);
        var scene = View.Scenes.Shown;
        Assert.AreEqual(whole, scene.GetShownBounds(new SceneArea(scene.FindGroup(small.Number), RectF64.FromSize(0, 0, 5, 5))).Left, 1e-9);
    }

    [TestMethod]
    public void Pointer_FindsWhatIsSeen()
    {
        var button = new Button("Go") { HorizontalAlignment = HorizontalAlignment.Start };
        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 60, Content = new HStack(_room, button.Animate(Motion.Quarter)) { Spacing = 0 } }, Moving.Options);
        var width = button.Size.Width;
        app.MovePointer(new PointF64(width / 2, 10));
        Assert.IsTrue(button.IsHovered);
        _room.Wanted = new SizeF64(300, 10);
        app.Turn();
        Assert.IsTrue(button.IsHovered, "It has hardly moved.");
        app.Advance(TimeSpan.FromMilliseconds(1200));
        Assert.IsFalse(button.IsHovered, "It has gone from under the pointer, which rests.");

        // The way back goes under a pointer in the middle.
        app.MovePointer(new PointF64(150 + (width / 2), 10));
        _room.Wanted = new SizeF64(0, 10);
        app.Turn();
        var wasHovered = false;
        for (var i = 0; i < 60; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(20));
            Assert.AreEqual(button.GetSeenBounds().Contains(new PointF64(150 + (width / 2), 10)), button.IsHovered);
            wasHovered |= button.IsHovered;
        }

        Assert.IsTrue(wasHovered);
        Assert.IsFalse(button.IsHovered);
    }

    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.5)]
    public void PictureOnTheWay_IsWhatIsSeen(double scale)
    {
        var button = new Button("Go").Animate(Motion.Quarter).Opacity(.5);
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 60, Content = new HStack(_room, button) }, Moving.Options with { Scale = scale });
        _ = app.Inspector.Render(default);
        var before = app.Find(Role.Button, "Go").Bounds;
        _room.Wanted = new SizeF64(200, 10);
        app.Turn();
        app.Advance(TimeSpan.FromMilliseconds(150));
        var bounds = app.Find(Role.Button, "Go").Bounds;
        Assert.IsTrue(bounds.Left > before.Left + 20 && bounds.Left < before.Left + 190, $"{bounds}");
        var comparison = BitmapComparison.Compare(app.Capture(), app.Inspector.Render(default).Bitmap!);
        Assert.IsTrue(comparison.IsEqual, $"{comparison}");
    }

    [TestMethod]
    public void SecretOnTheWay_IsCoveredWhereItIsSeen()
    {
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 20, Content = new HStack(_room, new Secret(_moving).Animate(Motion.Quarter)) { Spacing = 0 } }, Moving.Options);
        _ = app.Inspector.Render(default);
        _room.Wanted = new SizeF64(200, 10);
        app.Turn();
        app.Advance(TimeSpan.FromMilliseconds(150));
        var place = _moving.GetSeenBounds();
        Assert.IsTrue(place.Left is > 20 and < 180, $"{place}");
        var (open, covered) = (app.Inspector.Render(new PictureRequest { ShowSecrets = true }).Bitmap!, app.Inspector.Render(default).Bitmap!);
        Assert.IsTrue(BitmapComparison.Compare(app.Capture(), covered).IsEqual);
        var bounds = BitmapComparison.Compare(open, covered).Bounds;
        Assert.AreEqual((Math.Floor(place.Left), Math.Ceiling(place.Right)), (bounds.Left, bounds.Right));
    }

    [TestMethod]
    public void Opacity_FadesAsOnePicture_AndRecordsNothing()
    {
        var opacity = new State<double>(1);
        var front = new Probe(20, 20) { Fill = ThemeColor.Ink };
        var back = new Probe(20, 20) { Fill = ThemeColor.Accent };
        var stack = new ZStack(back, front).Opacity(() => opacity.Value);
        using var app = new TestApplication(() => new Window("Test") { Width = 20, Height = 20, Content = stack }, Moving.Options);
        var opaque = GetPixel(app);
        var rendered = front.Rendered;
        opacity.Value = 0;
        app.Turn();
        var empty = GetPixel(app);
        opacity.Value = .5;
        app.Turn();
        var half = GetPixel(app);
        Assert.AreEqual(rendered, front.Rendered);
        back.IsVisible = false;
        app.Turn();
        CollectionAssert.AreEqual(GetPixel(app), half, "The visual behind does not show through.");
        back.IsVisible = true;
        CollectionAssert.AreNotEqual(opaque, half);

        foreach (var (value, same) in new[] { (double.NaN, opaque), (7, opaque), (-1, empty) })
        {
            opacity.Value = value;
            app.Turn();
            CollectionAssert.AreEqual(same, GetPixel(app));
        }

        static byte[] GetPixel(TestApplication app)
        {
            var bitmap = app.Capture();
            return bitmap.Pixels.Slice((10 * bitmap.Stride) + 40, 4).ToArray();
        }
    }

    [TestMethod]
    [DoNotParallelize] // Its memory comes from a pool that all tests share.
    public void MotionAndFade_AllocateNothing()
    {
        var opacity = new State<double>(1);
        using var app = new TestApplication(() => new Window("Test")
        {
            Width = 300,
            Height = 60,
            Content = new HStack(_room, _moving.Animate(Motion.Eighth), new Button("Go").Animate(Motion.Quarter).Opacity(() => opacity.Value)),
        }, Moving.Options);
        var frames = app.FrameCount;
        Assert.AreEqual(0, app.Allocations(() =>
        {
            _room.Wanted = new SizeF64(150 - _room.Wanted.Width, 10);
            opacity.Value = 1.5 - opacity.Value;
            app.Turn();
            app.Advance(TimeSpan.FromMilliseconds(100));
            _room.Wanted = new SizeF64(150 - _room.Wanted.Width, 10);
            app.Turn();
            app.Advance(TimeSpan.FromSeconds(2));
        }));
        Assert.IsGreaterThan(9 * 30, app.FrameCount - frames);
        frames = app.FrameCount;
        app.Advance(TimeSpan.FromSeconds(10));
        Assert.AreEqual(frames, app.FrameCount, "Nothing moves any more.");
    }

    [TestMethod]
    public void VisualThatHasLeft_LeavesNothing()
    {
        var stack = new HStack(_room, _moving.Animate(Motion.Quarter));
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 60, Content = stack }, Moving.Options);
        Assert.IsFalse(app.Window.Motions.IsEmpty);
        stack.Remove(_moving);
        app.Turn();
        Assert.IsTrue(app.Window.Motions.IsEmpty);
        stack.Add(_moving);
        app.Turn();
        _room.Wanted = new SizeF64(100, 10);
        app.Turn();
        Assert.IsLessThan(50, _moving.GetSeenBounds().Left);
    }

    [TestMethod]
    public void EffectsAddedLater_CountFromThenOn()
    {
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 60, Content = new HStack(_room, _moving) { Spacing = 0 } }, Moving.Options);
        Assert.IsTrue(app.Window.Motions.IsEmpty);
        _moving.Animation = Motion.Quarter;
        app.Turn();
        _room.Wanted = new SizeF64(100, 10);
        app.Turn();
        Assert.IsLessThan(50, _moving.GetSeenBounds().Left);
        app.Advance(TimeSpan.FromSeconds(2));
        Assert.AreEqual(100, _moving.GetSeenBounds().Left);
        _moving.Animation = Motion.None;
        _room.Wanted = new SizeF64(0, 10);
        app.Turn();
        Assert.AreEqual(0, _moving.GetSeenBounds().Left);
    }

    [TestMethod]
    public void BatchAfterFramesOfTheOldScene_GoesOnWithoutAPause()
    {
        // The UI thread has sent it somewhere else from the frame at 100, and the window thread has shown two more frames of the old scene meanwhile.
        var clock = new MotionClock();
        foreach (var time in new[] { 100, 108, 116 })
        {
            clock.BeginFrame(Milliseconds(time));
            clock.EndFrame();
        }

        clock.BeginFrame(Milliseconds(124));
        Assert.AreEqual(Milliseconds(124), clock.Use(1, start: Milliseconds(100), latest: Milliseconds(116)));

        // Then it is late, and only the time after the last frame does not count.
        clock.BeginFrame(Milliseconds(1000));
        Assert.AreEqual(Milliseconds(124 + 8), clock.Use(2, start: Milliseconds(100), latest: Milliseconds(992)));

        static TimeSpan Milliseconds(int value) => TimeSpan.FromMilliseconds(value);
    }

    private static WindowView View => Application.Current.Windows[0].View!;

    private TimeSpan Now => ApplicationInfo.GetTime(_time);

    /// <summary>Gets where the window has drawn the visual last, and shown it.</summary>
    private double Seen
    {
        get
        {
            var scene = View.Scenes.Shown;
            return scene.GetShownBounds(new SceneArea(scene.FindGroup(_moving.Number), RectF64.FromSize(0, 0, 1, 1))).Left;
        }
    }

    private void MoveTo(double x) => _room.Wanted = new SizeF64(x, 10);

    private Window CreateWindow(Motion motion)
        => new("Test") { Width = 400, Height = 100, Content = new HStack(_room, _moving.Animate(motion)) { Spacing = 0 } };

    private ScriptedRun Start(Motion motion)
    {
        var run = new ScriptedRun(new ScriptedPlatform(), CreateWindow(motion), _time);
        run.Turn();
        return run;
    }

    private void Tick(ScriptedRun test)
    {
        _time.Advance(s_frame);
        if (test.Window.IsFrameWanted)
        {
            test.Window.TellFrame(Now.TotalMilliseconds);
        }

        test.Turn();
    }

    private void AssertArrives(ScriptedRun test, double x)
    {
        for (var i = 0; i < 500 && test.Window.IsFrameWanted; i++)
        {
            Tick(test);
        }

        Assert.IsFalse(test.Window.IsFrameWanted);
        Assert.AreEqual(x, Seen);
    }

    private sealed class Secret(Visual content) : Component
    {
        protected override Visual Build() => content;

        protected internal override void Describe(ref Semantics semantics) => semantics.IsSecret = true;
    }
}

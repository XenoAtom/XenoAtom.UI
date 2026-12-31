// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>How a progress bar moves, and the parts of a renderer with which it does: a place that repeats, a value that comes in steps, and a clip that leans.</summary>
[TestClass]
public sealed class ProgressTests
{
    private const double Refresh = 1000 / 60d;

    // A little longer, so that the frame that is due is there.
    private static readonly TimeSpan s_refresh = new(166_667);

    // The groups that RecordRun gives to a loop and to an opening.
    private const int LoopPart = -4;
    private const int PiecePart = 1;

    [TestMethod]
    [DataRow(false, 1.0)]
    [DataRow(false, 1.5)]
    [DataRow(true, 1.0)]
    [DataRow(false, 1.0, true)]
    public void ARunningPiece_GoesTheSameWayInEachFrame(bool isRightToLeft, double scale, bool isDraft = false)
    {
        var bar = new ProgressBar { Width = 300 };
        using var app = Show(bar, scale, isRightToLeft, isDraft);
        app.Advance(TimeSpan.FromSeconds(1));
        var places = Follow(app, bar, LoopPart, 200);
        var ways = places.Zip(places.Skip(1), static (a, b) => b - a).ToArray();

        // It takes 1.5 s for the track and its own length. Once in a round it is at the start again.
        var length = isDraft ? 300 : 297;
        var way = ((length * 1.25) + 2) * Refresh / 1500 * (isRightToLeft ? -1 : 1);
        var jumps = 0;
        foreach (var step in ways)
        {
            if (Math.Sign(step) == Math.Sign(way))
            {
                Assert.AreEqual(way, step, .1 / scale);
            }
            else
            {
                jumps++;
            }
        }

        Assert.IsTrue(jumps is 2 or 3, $"{jumps}");
        Assert.IsGreaterThanOrEqualTo(length + 1 - Math.Abs(way), places.Max(Math.Abs), "It goes out completely.");
    }

    [TestMethod]
    public void ARunningPiece_IsDrawnBetweenThePixels()
    {
        // The sum of a row says where the front is, also when it is within a pixel.
        using var app = Show(new Track(static context => context.Looping(new PointF64(-100, 0), new PointF64(200, 0), new Motion(TimeSpan.FromSeconds(3)))));
        while (GetLight(app) > 0)
        {
            app.Advance(s_refresh);
        }

        app.Advance(TimeSpan.FromMilliseconds(100));
        var last = GetLight(app);
        for (var i = 1; i < 55; i++)
        {
            app.Advance(s_refresh);
            var light = GetLight(app);
            Assert.AreEqual(100 * Refresh / 1000, light - last, .1, $"Frame {i}");
            last = light;
        }
    }

    [TestMethod]
    public void AStep_GlidesEvenly_ForAnEighthAtMost()
    {
        var bar = new ProgressBar { Width = 303, Value = .2 };
        using var app = Show(bar);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(-240, GetPlace(app, bar, PiecePart), 1e-9);
        bar.Value = .5;
        app.Turn();
        var places = Follow(app, bar, PiecePart, 20);
        var ways = places.Prepend(-240).Zip(places, static (a, b) => b - a).TakeWhile(static way => way > 1e-9).ToArray();

        // The first frame already shows a step, and the last one only what is left.
        Assert.IsTrue(ways.Length is 15 or 16, $"{ways.Length}");
        foreach (var way in ways[1..^1])
        {
            Assert.AreEqual(90 * Refresh / 250, way, .1);
        }

        Assert.AreEqual(-150, places[^1], 1e-9);
        AssertRests(app);

        // Nobody waits for the last step.
        bar.Value = 1;
        app.Turn();
        app.Advance(TimeSpan.FromMilliseconds(70));
        Assert.AreEqual(1, GetPlace(app, bar, PiecePart), 1e-9);

        // Only a light still runs over the full bar, once.
        app.Advance(TimeSpan.FromSeconds(1));
        AssertRests(app);
    }

    [TestMethod]
    [DataRow(16)]
    [DataRow(50)]
    [DataRow(100)]
    public void AValueThatComesOften_IsFollowedEvenly_WithoutALag(int milliseconds)
    {
        var bar = new ProgressBar { Width = 1003, Value = 0 };
        using var app = Show(bar);
        app.Advance(TimeSpan.FromSeconds(1));
        var (step, last, value) = (milliseconds / 5000d, 0d, 0d);
        for (var i = 1; i * step < .9; i++)
        {
            value = i * step;
            bar.Value = value;
            app.Turn();
            for (var time = 0; time < milliseconds; time += 2)
            {
                app.Advance(TimeSpan.FromMilliseconds(2));
            }

            // It begins after a pause, so the first step takes an eighth. After this it is behind by no more than a quarter of a step and a frame.
            var place = 1000 + GetPlace(app, bar, PiecePart);
            if (i * milliseconds > 1000)
            {
                Assert.IsLessThanOrEqualTo(1000 * step * .25 + (1000 * Refresh / 5000) + .5, (1000 * value) - place, $"Step {i}");
                Assert.AreEqual(1000 * step, place - last, (1000 * Refresh / 5000) + .5, $"Step {i}");
            }

            last = place;
        }
    }

    [TestMethod]
    public void StepsThatComeCloseTogether_DoNotHurry()
    {
        var bar = new ProgressBar { Width = 303, Value = 0 };
        using var app = Show(bar);
        app.Advance(TimeSpan.FromSeconds(1));
        bar.Value = .4;
        app.Turn();
        app.Advance(TimeSpan.FromMilliseconds(5));
        bar.Value = .5;
        app.Turn();
        var places = Follow(app, bar, PiecePart, 20);
        var ways = places.Zip(places.Skip(1), static (a, b) => b - a).ToArray();
        Assert.IsLessThan(12, ways.Max());
        Assert.AreEqual(-150, places[^1], 1e-9);
    }

    [TestMethod]
    public void WhenNothingIsDone_NothingIsSeen_AndOnlyWhatIsDoneIsFull()
    {
        foreach (var isDraft in new[] { false, true })
        {
            foreach (var scale in new[] { 1, 1.25, 1.5, 2 })
            {
                var bar = new ProgressBar { Width = 163.2, Value = 0 };
                using var app = Show(bar, scale, isDraft: isDraft);
                var (empty, none) = (app.Capture(), CountSignal(app));
                Assert.AreEqual(0, none);
                foreach (var isRightToLeft in new[] { false, true })
                {
                    app.Window.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
                    var last = 0;
                    foreach (var value in new[] { 1e-9, .3, .6, 1 - 1e-9, 1 })
                    {
                        bar.Value = value;
                        app.Turn();
                        app.FinishMotion();
                        var seen = CountSignal(app);
                        Assert.IsGreaterThan(last, seen, $"{value} at {scale}, {isDraft}");
                        last = seen;
                    }

                    bar.Value = 0;
                    app.Turn();
                    app.FinishMotion();
                    Assert.AreEqual(0, CountSignal(app));
                }

                app.Window.FlowDirection = FlowDirection.LeftToRight;
                app.Turn();
                Assert.IsTrue(BitmapComparison.Compare(app.Capture(), empty).IsEqual);
            }
        }
    }

    [TestMethod]
    public void WhatIsDone_IsFullFromEndToEnd()
    {
        // With the same picture as a bar that failed, which is drawn without a motion.
        foreach (var isDraft in new[] { false, true })
        {
            var bar = new ProgressBar { Width = 163, Value = 1, IsFailed = true };
            using var app = Show(bar, 2, isDraft: isDraft);
            var done = app.Capture();
            bar.Value = null;
            app.Turn();
            var comparison = BitmapComparison.Compare(app.Capture(), done, tolerance: 2);
            Assert.IsTrue(comparison.IsEqual, comparison.ToString());
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhatRepeats_RestsBesideTheEdgeOfWhatIsSeen(bool isDraft)
    {
        // The window ends at 200, and a bar has a height of 8.
        var far = new ProgressBar { Width = 80, Margin = new InsetsF64(0, 1000, 0, 0) };
        using (var app = Show(far, isDraft: isDraft))
        {
            AssertRests(app);
        }

        var viewer = new ScrollViewer(new VStack(new ProgressBar { Width = 80 }, new Probe(20, 1000))) { Height = 100 };
        using (var app = Show(viewer, isDraft: isDraft))
        {
            foreach (var offset in new[] { 8, 9, 10, 11 })
            {
                app.Run(() => viewer.Offset = new PointF64(0, offset));
                app.FinishMotion();
                AssertRests(app);
            }

            app.Run(() => viewer.Offset = new PointF64(0, 4));
            app.FinishMotion();
            Assert.IsGreaterThan(100, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(2))).Frames);
        }
    }

    [TestMethod]
    public void LoopsInEachOther_GoOn_WhenOnlyBothTogetherBringItIntoView()
    {
        // At the ends of both ways it is out of sight, and in the middle it is seen.
        using var app = Show(new Track(static context =>
        {
            var outer = context.Looping(new PointF64(-300, 0), new PointF64(300, 0), Motion.Quarter);
            _ = context.Looping(new PointF64(0, -20), new PointF64(0, 20), Motion.Quarter);
            return outer;
        }, parts: 2));
        Assert.IsGreaterThan(100, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(2))).Frames);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ABarWithAnotherSize_IsRightAtOnce(bool isDraft)
    {
        var bar = new ProgressBar { Width = 103, Value = 0 };
        using var app = Show(bar, isDraft: isDraft);
        app.Advance(TimeSpan.FromSeconds(1));
        bar.Width = 303;
        app.Turn();
        Assert.AreEqual(0, CountSignal(app));
        AssertRests(app);
        bar.Value = .5;
        app.Turn();
        app.FinishMotion();
        app.Window.FlowDirection = FlowDirection.RightToLeft;
        app.Turn();
        Assert.AreEqual(isDraft ? 151.5 : 150, GetPlace(app, bar, PiecePart), 1e-9);
        AssertRests(app);
    }

    [TestMethod]
    public void ABarWithAnotherSkin_IsRightAtOnce()
    {
        var bar = new ProgressBar { Width = 303, Value = 0 };
        using var app = Show(bar);
        app.Advance(TimeSpan.FromSeconds(1));
        app.Window.Use(new DraftSkin());
        app.Turn();
        Assert.AreEqual(-304, GetPlace(app, bar, PiecePart), 1e-9);

        // Only the old look fades, for a sixteenth.
        Assert.IsTrue(Follow(app, bar, PiecePart, 9).All(static place => Math.Abs(place + 304) < 1e-9));
        AssertRests(app);
    }

    [TestMethod]
    public void TheLight_GoesWithTheFront_FromTheFirstStepOn()
    {
        var bar = new ProgressBar { Width = 303, Value = 0 };
        using var app = Show(bar);
        app.Advance(TimeSpan.FromSeconds(1));
        bar.Value = .8;
        app.Turn();
        for (var i = 0; i < 20; i++)
        {
            Assert.AreEqual(GetPlace(app, bar, PiecePart), GetPlace(app, bar, ProgressShape.Light), 1e-9);
            app.Advance(s_refresh);
        }
    }

    [TestMethod]
    public void ABarBesideOneWhoseStepNobodyHasSeen_TakesNoLonger()
    {
        var time = new ManualTime();
        var (first, second) = (new ProgressBar { Width = 303, Value = .2 }, new ProgressBar { Width = 303, Value = .2 });
        using var run = new ScriptedRun(new ScriptedPlatform(), new Window("Test") { Width = 400, Height = 100, Content = new VStack(first, second) }, time);
        run.Turn();
        time.Advance(TimeSpan.FromSeconds(1));
        run.Window.Answers.Enqueue(PresentResult.Later);
        first.Value = .5;
        run.Turn();
        time.Advance(TimeSpan.FromMilliseconds(300));
        (first.Value, second.Value) = (.8, .8);
        run.Runner.Turn();
        run.Window.TellFrame(ApplicationInfo.GetTime(time).TotalMilliseconds);
        run.Turn();
        var frames = 0;
        while (run.Window.IsFrameWanted)
        {
            time.Advance(TimeSpan.FromMilliseconds(8));
            run.Window.TellFrame(ApplicationInfo.GetTime(time).TotalMilliseconds);
            run.Turn();
            Assert.IsLessThanOrEqualTo(34, ++frames, "An eighth has 250 ms.");
        }

        Assert.IsGreaterThan(25, frames);
        Assert.AreEqual(-60, GetPlace(first.Window!, second, PiecePart), 1e-9);
    }

    [TestMethod]
    public void ALoopInWhichNothingIsSeen_Rests()
    {
        var content = new Probe(100, 16) { Opacity = 0 };
        using (var app = Show(new Runner(content)))
        {
            AssertRests(app);
            app.Run(() => content.Opacity = 1);
            Assert.IsGreaterThan(100, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(2))).Frames);
        }

        // A way that goes nowhere.
        using (var app = Show(new Track(static context => context.Looping(new PointF64(5, 0), new PointF64(5, 0), Motion.Quarter))))
        {
            AssertRests(app);
        }
    }

    [TestMethod]
    public void TheFirstStep_TakesAnEighth_AlsoAtTheStart_AndAfterThePauseOfAHiddenWindow()
    {
        var bar = new ProgressBar { Width = 303, Value = .2 };
        using var app = Show(bar);
        bar.Value = .5;
        AssertGlides(-150);
        app.Run(() => bar.Value = .51);
        app.Advance(TimeSpan.FromMilliseconds(16));
        app.Run(() => bar.Value = .52);
        app.ChangeState(WindowState.Hidden);
        app.Run(() => bar.Value = .2);
        app.ChangeState(WindowState.None);
        app.Turn();
        Assert.AreEqual(-240, GetPlace(app, bar, PiecePart), 1e-9);
        app.Advance(TimeSpan.FromMilliseconds(16));
        bar.Value = .8;
        AssertGlides(-60);

        void AssertGlides(double target)
        {
            app.Turn();
            app.Advance(TimeSpan.FromMilliseconds(200));
            Assert.IsLessThan(target - 5, GetPlace(app, bar, PiecePart));
            app.Advance(TimeSpan.FromMilliseconds(80));
            Assert.AreEqual(target, GetPlace(app, bar, PiecePart), 1e-9);
        }
    }

    [TestMethod]
    public void AStepInTwoDirections_ArrivesInBothTogether()
    {
        var target = new State<PointF64>(default);
        var track = new Track(context => context.Following(PiecePart, target.Value, Motion.Eighth));
        using var app = Show(track);
        app.Advance(TimeSpan.FromSeconds(1));
        app.Run(() => target.Value = new PointF64(100, 0));
        app.Advance(TimeSpan.FromMilliseconds(5));
        app.Run(() => target.Value = new PointF64(110, 100));
        app.Advance(TimeSpan.FromMilliseconds(100));
        var place = GetOffset(app.Window, track, PiecePart);
        Assert.IsLessThan(70, place.X);
        Assert.IsLessThan(70, place.Y);
        app.FinishMotion();
        Assert.AreEqual(new PointF64(110, 100), GetOffset(app.Window, track, PiecePart));
    }

    [TestMethod]
    public void AStepThatNoFrameHadYet_IsAMotion()
    {
        var bar = new ProgressBar { Width = 100, Value = .2 };
        using var run = new ScriptedRun(new ScriptedPlatform(), new Window("Test") { Width = 400, Height = 100, Content = new VStack(new ProgressBar(), bar) }, new ManualTime());
        run.Turn();
        Task<bool>? isMoving = null;
        Application.Current.SceneIsReady += () => isMoving ??= Application.Current.IsMovingAsync();
        bar.Value = .8;
        run.Turn();
        Assert.IsTrue(isMoving!.Result);
    }

    [TestMethod]
    public void APictureWithAPopup_ShowsWhatRunsInIt()
    {
        var owner = new Button("Owner");
        var popup = new Popup(new VStack(new ProgressBar { Width = 100 }, new Probe(20, 400)));
        using var app = Show(owner);
        popup.Open(owner);
        app.Turn();
        Assert.HasCount(1, app.Platform.Popups);
        app.Advance(TimeSpan.FromSeconds(1));
        var last = Draw();
        for (var i = 0; i < 4; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(250));
            var picture = Draw();
            Assert.IsFalse(BitmapComparison.Compare(picture, last).IsEqual, $"Picture {i}");
            last = picture;
        }

        // The picture of an agent has the popups too.
        Bitmap Draw() => app.Inspector.Render(new PictureRequest()).Bitmap!;
    }

    [TestMethod]
    [DoNotParallelize] // Its memory comes from a pool that all tests share.
    public void ARunningBar_DrawsOnlyItself_AndTheAppDoesNothing()
    {
        var bar = new ProgressBar { Width = 300 };
        using var app = Show(new VStack(bar, "A text") { Spacing = 20 });
        app.Advance(TimeSpan.FromSeconds(2));
        var work = app.CountWork(() => app.Advance(TimeSpan.FromSeconds(1)));
        Assert.AreEqual((0, 0, 0, 0), (work.Scenes, work.Measured, work.Arranged, work.RecordedGroups));
        Assert.IsTrue(work.Frames is 60 or 61, $"{work}");

        // The bar has 300 x 8.
        Assert.IsLessThan(2400 * work.Frames, work.DrawnPixels, $"{work}");
        Assert.AreEqual(0, app.Allocations(() => app.Advance(TimeSpan.FromMilliseconds(500))));

        // A step records the bar once, and the window thread does the rest.
        bar.Value = .3;
        app.Turn();
        app.FinishMotion();
        work = app.CountWork(() =>
        {
            bar.Value = .4;
            app.Turn();
            app.FinishMotion();
        });
        Assert.AreEqual((1, 1), (work.Scenes, work.RecordedGroups));
        Assert.AreEqual(0, app.Allocations(() =>
        {
            bar.Value = bar.Value == .4 ? .6 : .4;
            app.Turn();
            app.Advance(TimeSpan.FromMilliseconds(400));
        }));
    }

    [TestMethod]
    public void WhatRepeats_RunsOnlyWhileSomebodyCanSeeIt()
    {
        var bar = new ProgressBar { Width = 80 };
        var place = new VStack(bar);
        var viewer = new ScrollViewer(new VStack(place, new Probe(20, 1000))) { Height = 100 };
        using var app = Show(viewer);
        AssertRuns();

        // Through a whole round, so also when the piece is out of sight at the ends of the bar.
        app.Run(() => viewer.Offset = new PointF64(0, 300));
        app.FinishMotion();
        AssertStands();
        app.Run(() => viewer.Offset = default);
        app.FinishMotion();
        AssertRuns();
        place.IsVisible = false;
        app.Turn();
        AssertStands();
        place.IsVisible = true;
        app.Turn();
        AssertRuns();
        app.ChangeState(WindowState.Hidden);
        AssertStands();
        app.ChangeState(WindowState.None);
        AssertRuns();
        app.Run(() => bar.Opacity = 0);
        AssertStands();
        app.Run(() => bar.Opacity = 1);
        AssertRuns();

        void AssertRuns()
        {
            var work = app.CountWork(() => app.Advance(TimeSpan.FromSeconds(3)));
            Assert.IsTrue(work.Frames is >= 179 and <= 182, $"{work}");
        }

        void AssertStands() => Assert.AreEqual(0, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(3))).Frames);
    }

    [TestMethod]
    public void WithReducedMotion_ThePieceStandsInTheMiddle_AndNoStepGlides()
    {
        var bar = new ProgressBar { Width = 303 };
        using var app = Show(bar);
        app.System.HasReducedMotion = true;
        app.Turn();
        Assert.AreEqual(112.5, GetPlace(app, bar, LoopPart), 1e-9);
        AssertRests(app);
        bar.Value = .2;
        app.Turn();
        bar.Value = .7;
        app.Turn();
        Assert.AreEqual(-90, GetPlace(app, bar, PiecePart), 1e-9);
        AssertRests(app);
    }

    [TestMethod]
    public void WhatRepeats_GoesOn_WhenTheUserWantsMotionAgain()
    {
        // Nothing else changes, so only the setting can start it again.
        var blinking = new Track(static context => context.Pulsing(Pulse.Blink(Motion.Quarter)));
        foreach (var content in new Visual[] { new ProgressBar { Width = 100 }, blinking })
        {
            using var app = Show(content);
            app.System.HasReducedMotion = true;
            app.Turn();
            AssertRests(app);
            app.System.HasReducedMotion = false;
            app.Turn();
            Assert.IsGreaterThan(2, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(1))).Frames);
        }
    }

    [TestMethod]
    public void WhatNeverEnds_DoesNotHoldFinishMotion()
    {
        var pane = new Probe(20, 20) { HorizontalAlignment = HorizontalAlignment.Start }.Animate(Motion.Eighth);
        using var app = Show(new VStack(new ProgressBar { Width = 100 }, pane));
        app.Advance(TimeSpan.FromSeconds(1));
        pane.Margin = new InsetsF64(100, 0, 0, 0);
        app.Turn();
        app.FinishMotion();
        Assert.AreEqual(100, pane.GetSeenBounds().Left, 1e-9);
        app.FinishMotion();
    }

    [TestMethod]
    [DataRow(8)]
    [DataRow(-8)]
    public void ALeaningClip_CutsOffAlongItsSides(int lean)
    {
        var track = new Track(static context => context.Looping(default, default, Motion.Quarter), lean);
        using var app = Show(track);
        var bitmap = app.Capture();
        for (var y = 0; y < Track.Height; y++)
        {
            // Each row begins where the side is in the middle of it.
            var start = 50 + (lean * (Track.Height - y - .5) / Track.Height);
            var row = Enumerable.Range(0, 200).Select(x => bitmap.Pixels[(y * bitmap.Stride) + (x * 4) + 1]).ToArray();
            Assert.AreEqual(0, row[(int)Math.Floor(start) - 1], $"Row {y}");
            Assert.AreEqual(255, row[(int)Math.Ceiling(start)], $"Row {y}");
            Assert.AreEqual(start + 100, Array.FindLastIndex(row, static value => value > 127) + 1, 1, $"Row {y}");
        }
    }

    [TestMethod]
    public void Numbers_AreChecked()
    {
        AssertThrows(static context => context.Looping(default, new PointF64(1, 0), Motion.None));
        AssertThrows(static context => context.Looping(new PointF64(double.NaN, 0), default, Motion.Quarter));
        AssertThrows(static context => context.Looping(default, new PointF64(0, double.PositiveInfinity), Motion.Quarter));
        AssertThrows(static context => context.Following(0, default, Motion.Eighth));
        AssertThrows(static context => context.Following(1, new PointF64(0, double.NaN), Motion.Eighth));
        AssertThrows(static context => context.Clipping(new RectF64(0, 0, double.PositiveInfinity, 1)));
        AssertThrows(static context => context.Clipping(new RectF64(0, 0, 1, 1), double.NaN));

        static void AssertThrows(Part part) => Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Show(new Track(part)).Dispose());
    }

    private static TestApplication Show(Visual content, double scale = 1, bool isRightToLeft = false, bool isDraft = false) => new(
        () => new Window("Test")
        {
            Width = 1040,
            Height = 200,
            Content = new VStack(content) { HorizontalAlignment = HorizontalAlignment.Start },
            FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
        }.Use(isDraft ? new DraftSkin() : new Skin()),
        Moving.Options with { Scale = scale });

    private static void AssertRests(TestApplication app) => Assert.AreEqual(0, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(2))).Frames);

    /// <summary>Gets where a part of a visual is in the next frames, one 1/60 s after the other.</summary>
    private static double[] Follow(TestApplication app, Visual visual, int part, int frames)
    {
        var places = new double[frames];
        foreach (ref var place in places.AsSpan())
        {
            app.Advance(s_refresh);
            place = GetPlace(app, visual, part);
        }

        return places;
    }

    private static double GetPlace(TestApplication app, Visual visual, int part) => GetPlace(app.Window, visual, part);

    private static double GetPlace(Window window, Visual visual, int part) => GetOffset(window, visual, part).X;

    private static PointF64 GetOffset(Window window, Visual visual, int part)
    {
        var scene = window.View!.Scenes.Shown;
        for (var i = 0; i < scene.Groups.Length; i++)
        {
            if (scene.Groups[i] is var group && group.Number == visual.Number && group.Part == part)
            {
                return scene.GetShownPlace(i).Offset;
            }
        }

        throw new AssertFailedException($"{visual} has no part {part}.");
    }

    private static int CountSignal(TestApplication app)
    {
        var bitmap = app.Capture();
        var count = 0;
        for (var i = 0; i < bitmap.Pixels.Length; i += 4)
        {
            // Ember has much more red than blue, and the green of a bar that is done much more green than red. Nothing else here has.
            count += bitmap.Pixels[i] - bitmap.Pixels[i + 2] > 60 || bitmap.Pixels[i + 1] - bitmap.Pixels[i] > 60 ? 1 : 0;
        }

        return count;
    }

    private static double GetLight(TestApplication app)
    {
        var bitmap = app.Capture();
        return Enumerable.Range(0, 150).Sum(x => ToLinear(bitmap.Pixels[(10 * bitmap.Stride) + (x * 4) + 1] / 255d));

        // Half of a pixel is half of the light, and not half of the number.
        static double ToLinear(double value) => value <= .04045 ? value / 12.92 : Math.Pow((value + .055) / 1.055, 2.4);
    }

    /// <summary>Lets another visual run.</summary>
    private sealed class Runner : Visual
    {
        public Runner(Visual content) => AddChild(content);

        protected override SizeHints OnMeasure(MeasureContext context) => context.Measure(Children[0], context.Constraints);

        protected override void OnArrange(ArrangeContext context) => context.Arrange(Children[0], context.Bounds);

        protected override void OnRender(DrawContext context)
        {
            using (context.Looping(new PointF64(-50, 0), new PointF64(50, 0), Motion.Quarter))
            {
                base.OnRender(context);
            }
        }
    }

    private delegate PartScope Part(DrawContext context);

    /// <summary>A white piece of 100 in a black track of 200, which can lean.</summary>
    private sealed class Track(Part part, double lean = double.NaN, int parts = 1) : Visual
    {
        public new const int Height = 16;

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(200, Height));

        protected override void OnRender(DrawContext context)
        {
            context.Fill(context.Bounds, Color.Parse("#000000"));
            using (double.IsNaN(lean) ? context.Clipping(context.Bounds) : context.Clipping(RectF64.FromSize(50, 0, 100, Height), lean))
            {
                var scope = part(context);
                context.Fill(RectF64.FromSize(0, 0, double.IsNaN(lean) ? 100 : 200, Height), Color.Parse("#FFFFFF"));
                for (var i = 0; i < parts; i++)
                {
                    scope.Dispose();
                }
            }
        }
    }
}

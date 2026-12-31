// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What passes through places, each at its moment: <see cref="DrawContext.Passing"/>.</summary>
[TestClass]
public sealed class WayTests
{
    // The group that RecordRun gives to a way.
    private const int WayPart = -6;

    [TestMethod]
    public void AWay_IsAtEachPlaceAtItsMoment_WithoutTheApp()
    {
        var track = new Track(static now => [new(now + Ms(500), new PointF64(10, 0)), new(now + Ms(1500), new PointF64(110, 4)), new(now + Ms(2500), new PointF64(60, 4))]);
        using var app = Show(track);
        Assert.AreEqual(new PointF64(10, 0), GetPlace(app, track));
        var work = app.CountWork(() =>
        {
            foreach (var (time, x, y) in new[] { (500, 10d, 0d), (1000, 60, 2), (1500, 110, 4), (2000, 85, 4), (2500, 60, 4), (3500, 60, 4) })
            {
                app.Advance(track.Start + Ms(time) - GetTime(app));

                // The frame is one that the display has shown, so it can be a refresh old.
                Assert.AreEqual(x, GetPlace(app, track).X, 1.8, $"{time} ms");
                Assert.AreEqual(y, GetPlace(app, track).Y, .1, $"{time} ms");
            }
        });
        Assert.AreEqual((0, 0), (work.Scenes, work.RecordedGroups));

        // Only the two seconds of the way have frames.
        Assert.IsInRange(119, 122, work.Frames);
        Assert.AreEqual(new PointF64(60, 4), GetPlace(app, track));
        AssertRests(app);
    }

    [TestMethod]
    public void AStep_CostsOneFrame()
    {
        var track = new Track(static now => [new(now, new PointF64(80, 0)), new(now + Ms(2000), new PointF64(80, 0)), new(now + Ms(2000), new PointF64(20, 0))]);
        using var app = Show(track);
        Assert.AreEqual(0, app.CountWork(() => app.Advance(Ms(1900))).Frames);
        Assert.AreEqual(80, GetPlace(app, track).X);
        Assert.AreEqual(1, app.CountWork(() => app.Advance(Ms(1000))).Frames);
        Assert.AreEqual(20, GetPlace(app, track).X);
    }

    [TestMethod]
    public void ASlowWay_NeedsFewFrames()
    {
        // Ten pixels in ten seconds: eight steps in a second.
        var track = new Track(static now => [new(now, default), new(now + Ms(10_000), new PointF64(10, 0))]);
        using var app = Show(track);
        Assert.IsInRange(39, 42, app.CountWork(() => app.Advance(Ms(5000))).Frames);
        Assert.AreEqual(5, GetPlace(app, track).X, .15);
    }

    [TestMethod]
    public void AWayThatNobodySees_NeedsNoFrame_AndIsRightWhenItIsSeen()
    {
        var track = new Track(static now => [new(now, default), new(now + Ms(20_000), new PointF64(200, 0))]);
        var place = new VStack(track);
        var viewer = new ScrollViewer(new VStack(place, new Probe(20, 800))) { Height = 100 };
        using var app = Show(viewer);
        AssertRuns();
        app.Run(() => viewer.Offset = new PointF64(0, 400));
        app.FinishMotion();
        AssertRests(app);
        app.Run(() => viewer.Offset = default);
        app.FinishMotion();
        AssertRuns();
        app.ChangeState(WindowState.Hidden);
        AssertRests(app);
        app.ChangeState(WindowState.None);
        app.Advance(Ms(34));
        Assert.AreEqual((GetTime(app) - track.Start).TotalSeconds * 10, GetPlace(app, track).X, .4);
        app.Run(() => place.Opacity = 0);
        AssertRests(app);
        app.Run(() => place.Opacity = 1);
        AssertRuns();

        // From here on only the clip hides it.
        app.Advance(TimeSpan.FromSeconds(20));
        AssertRests(app);

        void AssertRuns() => Assert.IsGreaterThan(50, app.CountWork(() => app.Advance(Ms(1000))).Frames);
    }

    [TestMethod]
    public void WhatHasLeftForGood_NeedsNoFrame()
    {
        // It goes on for a long time after its last piece has left the track.
        var track = new Track(static now => [new(now, new PointF64(100, 0)), new(now + Ms(10_000), new PointF64(1100, 0))]);
        using var app = Show(track);
        Assert.IsInRange(59, 62, app.CountWork(() => app.Advance(Ms(1000))).Frames);
        app.Advance(Ms(100));
        AssertRests(app);
    }

    [TestMethod]
    public void WithReducedMotion_ItGoesInSteps()
    {
        var track = new Track(static now => [new(now, default), new(now + Ms(1000), new PointF64(100, 0)), new(now + Ms(2000), new PointF64(50, 0))]);
        using var app = new TestApplication(() => new Window("Test") { Content = track }, new TestOptions { SystemSettings = new() { HasReducedMotion = true } });
        var places = new List<double>();
        var work = app.CountWork(() =>
        {
            for (var i = 0; i < 5; i++)
            {
                app.Advance(Ms(500));
                places.Add(GetPlace(app, track).X);
            }
        });
        Assert.AreEqual(2, work.Frames);
        Assert.AreEqual(0, places[0]);
        Assert.AreEqual(100, places[2]);
        Assert.AreEqual(50, places[4]);
    }

    [TestMethod]
    public void OneInAnother_IsMovedByBoth()
    {
        var track = new Track(static now => [new(now, default), new(now + Ms(1000), new PointF64(40, 0))]) { IsTwice = true };
        using var app = Show(track);
        app.Advance(Ms(2000));
        var scene = app.Window.View!.Scenes.Shown;
        Assert.AreEqual(80, scene.GetShownPlace(scene.Groups.Length - 1).Offset.X);
        AssertRests(app);
    }

    [TestMethod]
    public void AWayThatIsNone_IsRefused()
    {
        AssertThrows<ArgumentException>(static _ => []);
        AssertThrows<ArgumentException>(static now => [new(now, default), new(now - Ms(1), default)]);
        AssertThrows<ArgumentOutOfRangeException>(static now => [new(now, new PointF64(double.NaN, 0))]);

        static void AssertThrows<T>(Func<TimeSpan, WayPoint[]> way) where T : Exception => Assert.ThrowsExactly<T>(() => Show(new Track(way)).Dispose());
    }

    private static TimeSpan Ms(double milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

    private static TimeSpan GetTime(TestApplication app) => ApplicationInfo.GetTime(app.Application.TimeProvider);

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 400, Height = 200, Content = new VStack(content) }, Moving.Options);

    private static void AssertRests(TestApplication app) => Assert.AreEqual(0, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(2))).Frames);

    private static PointF64 GetPlace(TestApplication app, Visual visual)
    {
        var scene = app.Window.View!.Scenes.Shown;
        for (var i = 0; i < scene.Groups.Length; i++)
        {
            if (scene.Groups[i] is var group && group.Number == visual.Number && group.Part == WayPart)
            {
                var (offset, bounds) = (scene.GetShownPlace(i).Offset, visual.GetSeenBounds());
                return new PointF64(offset.X - bounds.Left, offset.Y - bounds.Top);
            }
        }

        throw new AssertFailedException($"{visual} has no way.");
    }

    /// <summary>A piece of 100 in a track of 200.</summary>
    private sealed class Track(Func<TimeSpan, WayPoint[]> way) : Visual
    {
        private WayPoint[]? _way;

        public TimeSpan Start { get; private set; }

        public bool IsTwice { get; init; }

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(200, 16));

        protected override void OnRender(DrawContext context)
        {
            if (_way is null)
            {
                Start = ApplicationInfo.GetTime(Window!.Application!.TimeProvider);
                _way = way(Start);
            }

            using (context.Clipping(context.Bounds))
            using (context.Passing(_way))
            {
                if (IsTwice)
                {
                    using (context.Passing(_way))
                    {
                        Draw(context);
                    }
                }
                else
                {
                    Draw(context);
                }
            }
        }

        private static void Draw(DrawContext context) => context.Fill(RectF64.FromSize(0, 0, 100, 16), ThemeColor.Signal);
    }
}

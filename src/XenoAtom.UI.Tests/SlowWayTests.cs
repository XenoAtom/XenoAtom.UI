// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What moves slowly by itself, such as the curve of a scope, does not need each refresh of a fast display.</summary>
[TestClass]
public sealed class SlowWayTests
{
    private const int WayPart = -6;

    [TestMethod]
    [DataRow(24, 60, 1, DisplayName = "0.4 pixels in a refresh of 60 Hz")]
    [DataRow(12, 60, 1, DisplayName = "0.2 pixels in a refresh of 60 Hz")]
    [DataRow(12, 75, 1, DisplayName = "0.16 pixels in a refresh of 75 Hz")]
    [DataRow(24, 105, 1, DisplayName = "0.23 pixels in a refresh of 105 Hz")]
    [DataRow(24, 110, 1, DisplayName = "0.22 pixels in a refresh of 110 Hz")]
    [DataRow(24, 119.88, 2, DisplayName = "0.2 pixels in a refresh of 119.88 Hz")]
    [DataRow(24, 120, 2, DisplayName = "0.2 pixels in a refresh of 120 Hz")]
    [DataRow(35, 120, 2, DisplayName = "0.29 pixels in a refresh of 120 Hz")]
    [DataRow(37, 120, 1, DisplayName = "0.31 pixels in a refresh of 120 Hz")]
    [DataRow(48, 120, 1, DisplayName = "0.4 pixels in a refresh of 120 Hz")]
    [DataRow(240, 120, 1, DisplayName = "2 pixels in a refresh of 120 Hz")]
    [DataRow(24, 144, 2, DisplayName = "0.17 pixels in a refresh of 144 Hz")]
    [DataRow(24, 165, 2, DisplayName = "0.15 pixels in a refresh of 165 Hz")]
    [DataRow(24, 240, 4, DisplayName = "0.1 pixels in a refresh of 240 Hz")]
    [DataRow(48, 240, 3, DisplayName = "0.2 pixels in a refresh of 240 Hz")]
    public void ASlowWay_TakesTheRefreshesThatItNeeds(double speed, double rate, int refreshes)
    {
        using var display = new Display(rate, new Track(speed));
        display.Refresh(10);
        var (frames, places) = (display.Frames, new List<double>());
        for (var i = 0; i < 24; i++)
        {
            display.Refresh();
            places.Add(display.Place);
        }

        Assert.AreEqual(24 / refreshes, display.Frames - frames);

        // It is evenly: each picture is there for the same time, and has gone the same way.
        for (var i = refreshes; i < places.Count; i++)
        {
            Assert.AreEqual(speed * refreshes / rate, places[i] - places[i - refreshes], 1e-3);
        }

        Assert.AreEqual(0, display.MissedFrames);
    }

    [TestMethod]
    public void AScale_MakesItFaster()
    {
        // 24 units are 48 pixels.
        using var display = new Display(120, new Track(24), scale: 2);
        display.Refresh(10);
        var frames = display.Frames;
        display.Refresh(24);
        Assert.AreEqual(24, display.Frames - frames);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    public void AChangeOfTheApp_IsThereAtOnce_AndTheWayComesAlong(int refreshes)
    {
        var track = new Track(24);
        using var display = new Display(120, track);
        display.Refresh(10 + refreshes);
        for (var i = 0; i < 8; i++)
        {
            var (frames, place) = (display.Frames, display.Place);
            display.Wait(.4);
            track.Look.Value++;
            display.Turn();
            Assert.AreEqual(frames + 1, display.Frames, "It does not wait for a refresh.");
            Assert.IsGreaterThan(place, display.Place);
            display.Refresh();
        }

        Assert.AreEqual(0, display.MissedFrames);
    }

    [TestMethod]
    public void SomethingFast_HasEachRefresh_AndEndsAtOnce()
    {
        var other = new Probe(20, 20);
        using var display = new Display(120, new Track(24), other);
        display.Refresh(10);
        other.Animate(new Motion(TimeSpan.FromMilliseconds(500)));
        display.Turn();
        display.Refresh(2);
        other.Margin = new InsetsF64(100, 0, 0, 0);
        display.Turn();
        var frames = display.Frames;
        display.Refresh(24);
        Assert.AreEqual(24, display.Frames - frames);
        Assert.AreEqual(0, display.MissedFrames);

        display.Refresh(120);
        frames = display.Frames;
        display.Refresh(24);
        Assert.AreEqual(12, display.Frames - frames);
    }

    [TestMethod]
    public void APulse_ComesAtItsRefresh()
    {
        // It changes 20 times in a second: with each sixth refresh, also when the way has a rest there.
        var lamp = new Lamp(Pulse.Blink(new Motion(TimeSpan.FromMilliseconds(100))));
        using var display = new Display(120, new Track(24), lamp);
        display.Refresh(10);
        var dark = 0;
        for (var i = 0; i < 120; i++)
        {
            display.Refresh();
            dark += display.IsDark(lamp) != lamp.IsDarkAt(display.Now) ? 1 : 0;
        }

        Assert.AreEqual(0, dark);
    }

    [TestMethod]
    public void AFrameThatComesTooLate_IsMissed()
    {
        using var display = new Display(120, new Track(24));
        display.Refresh(10);
        Assert.AreEqual(0, display.MissedFrames);

        // The window thread was busy for five refreshes, and the way wanted one frame of them at most.
        display.Skip(5);
        display.Refresh(2);
        Assert.IsInRange(3, 5, display.MissedFrames);
    }

    [TestMethod]
    public void APulseThatComesTooLate_IsMissed()
    {
        // It changes with each ninth refresh. The way has had a frame directly before and needs none there, but the lamp does.
        var lamp = new Lamp(Pulse.Blink(new Motion(TimeSpan.FromMilliseconds(150))));
        using var display = new Display(120, new Track(24), lamp);
        display.Refresh(10);
        while (display.IsDark(lamp) == lamp.IsDarkAt(display.Now + display.Interval))
        {
            display.Refresh();
        }

        Assert.AreEqual(0, display.MissedFrames);
        display.Skip(1);
        display.Refresh();
        Assert.AreEqual(1, display.MissedFrames);
    }

    [TestMethod]
    public void AChangeWithoutAnImage_IsMissed()
    {
        var track = new Track(24);
        using var display = new Display(120, track);
        display.Refresh(10);
        for (var frames = display.Frames; display.Frames == frames;)
        {
            display.Refresh();
        }

        // Neither at once nor at the next refresh.
        display.Screen.Answers.Enqueue(PresentResult.Later);
        display.Screen.Answers.Enqueue(PresentResult.Later);
        track.Look.Value++;
        display.Turn();
        display.Refresh(6);
        Assert.AreEqual(1, display.MissedFrames);
    }

    [TestMethod]
    public void AChangeAtARefreshThatIsLeftOut_IsMissedWithoutAnImage()
    {
        var track = new Track(24);
        using var display = new Display(120, track);
        display.Refresh(10);
        for (var frames = display.Frames; display.Frames == frames;)
        {
            display.Refresh();
        }

        // The window leaves this refresh out, and in the same moment the app has something new.
        display.Screen.Answers.Enqueue(PresentResult.Later);
        track.Look.Value++;
        display.Refresh(6);
        Assert.AreEqual(1, display.MissedFrames);
    }

    [TestMethod]
    public void ARefreshThatNobodyTells_IsNotMissedWhenNobodyNeedsIt()
    {
        using var display = new Display(120, new Track(24));
        display.Refresh(10);
        for (var frames = display.Frames; display.Frames == frames;)
        {
            display.Refresh();
        }

        for (var i = 0; i < 20; i++)
        {
            var frames = display.Frames;
            display.Skip(1);
            display.Refresh();
            Assert.AreEqual(frames + 1, display.Frames);
        }

        Assert.AreEqual(0, display.MissedFrames);
    }

    [TestMethod]
    [DataRow(.2)]
    [DataRow(.9)]
    public void AnOverlayWithAFrameOfItsOwn_MissesNothing(double part)
    {
        // The frame does not count, because it is not one of the app. The way goes on in it all the same.
        using var display = new Display(120, new Track(24));
        display.ShowOverlay();
        display.Refresh(10);
        for (var i = 0; i < 12; i++)
        {
            display.Refresh(i % 3);
            display.Wait(part);
            var frames = display.Frames;
            display.ChangeOverlay();
            display.Turn();
            Assert.AreEqual(frames + 1, display.Frames);
            display.Refresh(3);
        }

        Assert.AreEqual(0, display.MissedFrames);
    }

    [TestMethod]
    public void AnotherRate_MissesNothing()
    {
        using var display = new Display(120, new Track(24));
        display.Refresh(10);
        for (var i = 0; i < 4; i++)
        {
            display.Refresh();
            display.Interval *= 2;
            display.Refresh(5);
            display.Interval /= 4;
            display.Refresh(5 + i);
            display.Interval *= 2;
            display.Refresh(4);
        }

        Assert.AreEqual(0, display.MissedFrames);
    }

    [TestMethod]
    [DataRow(10, 1115, 24, 150)]
    [DataRow(11, 1115, 24, 150)]
    [DataRow(10, 1116.51, 34, 2000)]
    [DataRow(11, 1116.51, 34, 2000)]
    public void AWayThatGetsFaster_HasShortSteps(int refreshes, double turnTime, double speed, double nextSpeed)
    {
        // It gets faster between two refreshes. The picture after it has more of the slow speed than of the fast one.
        var turn = TimeSpan.FromMilliseconds(turnTime);
        using var display = new Display(120, new Track(speed) { Turn = turn, NextSpeed = nextSpeed });
        display.Refresh(refreshes);
        while (display.Now < turn)
        {
            var place = display.Place;
            display.Refresh();
            Assert.IsLessThan(.62, display.Place - place);
        }
    }

    [TestMethod]
    public void AWindowThatIsShownAgain_GoesOn()
    {
        using var display = new Display(120, new Track(24));
        display.Refresh(10);
        display.Screen.Sink.StateChanged(WindowState.Hidden);
        display.Turn();
        var frames = display.Frames;
        display.Skip(120);
        display.Turn();
        Assert.AreEqual(frames, display.Frames);
        display.Screen.Sink.StateChanged(WindowState.None);
        display.Turn();
        display.Refresh(25);
        Assert.IsInRange(12, 15, display.Frames - frames);
    }

    [TestMethod]
    public void LeavingARefreshOut_AllocatesNothing()
    {
        using var display = new Display(120, new Track(24));
        display.Refresh(20);
        var frames = display.Frames;
        var before = GC.GetAllocatedBytesForCurrentThread();
        display.Refresh();
        display.Refresh();
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.IsGreaterThan(frames, display.Frames);
    }

    /// <summary>A display with a rate of its own.</summary>
    private sealed class Display : IDisposable
    {
        private readonly TestClock _clock = new();
        private readonly ApplicationRunner _runner;
        private readonly ScriptedPlatform _platform;
        private readonly Track _track;
        private readonly IDisposable _listening;
        private readonly FrameLog _log;
        private Window _window = null!;
        private TimeSpan _refresh = TimeSpan.FromSeconds(1);

        public Display(double rate, Track track, Visual? other = null, double scale = 1)
        {
            (_track, Interval) = (track, TimeSpan.FromSeconds(1) / rate);
            _platform = new ScriptedPlatform { GetMetrics = request => new WindowMetrics(request.Size, new Size32((int)(request.Size.Width * scale), (int)(request.Size.Height * scale)), scale) };
            _clock.MoveTo(_refresh);
            var content = other is null ? new VStack(track) : new VStack(track, other);
            _runner = new ApplicationRunner(_platform, new ApplicationInfo { TimeProvider = _clock }, () => _window = new Window("Test") { Width = 400, Height = 100, Content = content });
            Turn();
            Turn();
            _log = AppInspector.Get(Application.Current).Frames;
            _listening = _log.Listen();
        }

        public ScriptedWindow Screen => _platform.Windows[0];

        public int Frames => Screen.Frames.Count;

        public TimeSpan Now => _clock.Now;

        public TimeSpan Interval { get; set; }

        public int MissedFrames => _log.GetStatistics(_window, TimeSpan.FromHours(1)).MissedFrames!.Value;

        /// <summary>Gets where the way is in the picture on the screen.</summary>
        public double Place
        {
            get
            {
                var scene = _window.View!.Scenes.Shown;
                for (var i = 0; i < scene.Groups.Length; i++)
                {
                    if (scene.Groups[i].Number == _track.Number && scene.Groups[i].Part == WayPart)
                    {
                        return scene.GetShownPlace(i).Offset.X;
                    }
                }

                throw new AssertFailedException("There is no way.");
            }
        }

        public void ShowOverlay() => AppInspector.Get(Application.Current).ShowOverlay(_window);

        public void ChangeOverlay() => _window.InvalidateOverlay();

        public bool IsDark(Visual visual)
        {
            var scene = _window.View!.Scenes.Shown;
            for (var i = 0; i < scene.Groups.Length; i++)
            {
                if (scene.Groups[i].Number == visual.Number && scene.Groups[i].Pulse != 0)
                {
                    return !scene.GetShownPlace(i).IsVisible;
                }
            }

            throw new AssertFailedException("There is no pulse.");
        }

        public void Turn() => _runner.Turn();

        public void Refresh(int count)
        {
            for (var i = 0; i < count; i++)
            {
                Refresh();
            }
        }

        public void Refresh()
        {
            Skip(1);
            if (Screen.IsFrameWanted)
            {
                Screen.TellFrame(_clock.Now.TotalMilliseconds, Interval.TotalMilliseconds);
            }

            Turn();
        }

        /// <summary>The display goes on, and nobody tells the window.</summary>
        public void Skip(int count)
        {
            _refresh += Interval * count;
            _clock.MoveTo(_refresh);
        }

        /// <summary>Waits for a part of the time between two refreshes.</summary>
        public void Wait(double part) => _clock.MoveTo(_refresh + (Interval * part));

        public void Dispose()
        {
            _listening.Dispose();
            _runner.Dispose();
        }
    }

    /// <summary>A piece that goes to the right with a number of units in a second.</summary>
    private sealed class Track(double speed) : Visual
    {
        public State<int> Look { get; } = new(0);

        public TimeSpan Turn { get; init; } = TimeSpan.FromSeconds(50);

        public double? NextSpeed { get; init; }

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(380, 16));

        protected override void OnRender(DrawContext context)
        {
            var turn = Turn.TotalSeconds * speed;
            using (context.Passing(new WayPoint(default, default), new(Turn, new PointF64(turn, 0)), new(Turn + TimeSpan.FromSeconds(50), new PointF64(turn + (50 * (NextSpeed ?? speed)), 0))))
            {
                context.Fill(RectF64.FromSize(-10_000, 0, 20_000, 16), Look.Value % 2 == 0 ? ThemeColor.Signal : ThemeColor.Accent);
            }
        }
    }

    private sealed class Lamp(Pulse pulse) : Visual
    {
        public bool IsDarkAt(TimeSpan time) => pulse.GetValue(time, Window!.Application!.Theme.Tempo).Opacity == 0;

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(16, 16));

        protected override void OnRender(DrawContext context)
        {
            using (context.Pulsing(pulse))
            {
                context.Fill(context.Bounds, ThemeColor.Signal);
            }
        }
    }
}

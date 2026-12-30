// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What the renderer and the GPU did for the frames in the log.</summary>
[TestClass]
public sealed class FrameDrawingTests
{
    private static readonly TimeSpan s_ever = TimeSpan.MaxValue;

    [TestMethod]
    public void Meter_IsOnOnlyWhileSomebodyListens()
    {
        using var app = new MeteredRun();
        app.Change();
        Assert.AreEqual(0, app.Meter.Asked, "Nobody has asked for anything.");
        var first = app.Log.Listen();
        app.Change();
        Assert.IsTrue(app.Meter.IsOn);
        var second = app.Log.Listen();
        first.Dispose();
        app.Run.Turn();
        Assert.IsTrue(app.Meter.IsOn);
        second.Dispose();
        app.Run.Turn();
        Assert.IsFalse(app.Meter.IsOn);

        // It ends and begins in the same turn, and there is no frame between.
        app.Log.Listen().Dispose();
        using var third = app.Log.Listen();
        app.Run.Turn();
        app.Change();
        Assert.IsTrue(app.Meter.IsOn);
        app.Window.Close();
        app.Run.Turn();
        Assert.IsFalse(app.Meter.IsOn, "The window is gone.");
    }

    [TestMethod]
    public void Drawings_AreAddedForAllFrames()
    {
        using var app = new MeteredRun();
        using var listening = app.Log.Listen();
        app.Meter.Next = Create(pixels: 100, drawCalls: 3);
        app.Change();
        app.Meter.Next = Create(pixels: 50, drawCalls: 2);
        app.Change();
        app.Meter.Next = null;
        app.Change();
        var statistics = app.Log.GetStatistics(app.Window, s_ever);
        var drawings = statistics.Drawings!.Value;
        Assert.AreEqual((2, 150L, 2L * 200 * 100, 5), (drawings.Frames, drawings.DrawnPixels, drawings.WindowPixels, drawings.DrawCalls));
        Assert.AreEqual(2 * 10, drawings.ChangedPixels);
        Assert.AreEqual(drawings, statistics.AllDrawings);
        Assert.AreEqual((1, 50L), (statistics.LastDrawing!.Value.Frames, statistics.LastDrawing.Value.DrawnPixels), "In the newest frame nothing was drawn.");
        Assert.AreEqual(7 + 8 + 9, statistics.RendererMemory!.Value.Bytes);
        Assert.IsNull(statistics.GpuTime);

        // The time that counts is over, and the sum since the start stays.
        app.Clock.MoveTo(app.Clock.Now + TimeSpan.FromSeconds(5));
        statistics = app.Log.GetStatistics(app.Window, TimeSpan.FromSeconds(1));
        Assert.IsNull(statistics.Drawings);
        Assert.IsNull(statistics.LastDrawing);
        Assert.AreEqual(drawings, statistics.AllDrawings);
    }

    [TestMethod]
    public void FrameThatIsNotShown_CountsWhatWasDrawnForIt()
    {
        using var app = new MeteredRun();
        using var listening = app.Log.Listen();
        app.Meter.Next = Create(pixels: 100, drawCalls: 1);
        app.Screen.Answers.Enqueue(PresentResult.Again);
        app.Change();
        Assert.AreEqual(200, app.Log.GetStatistics(app.Window, s_ever).AllDrawings.DrawnPixels);

        // The platform has drawn nothing here, and still has the numbers of the frame before.
        app.Screen.Answers.Enqueue(PresentResult.Hidden);
        app.Change();
        Assert.AreEqual(200, app.Log.GetStatistics(app.Window, s_ever).AllDrawings.DrawnPixels);
    }

    [TestMethod]
    public void WindowSystemWithoutAMeter_TellsNothing()
    {
        using var app = new MeteredRun(hasMeter: false);
        using var listening = app.Log.Listen();
        app.Change();
        var statistics = app.Log.GetStatistics(app.Window, s_ever);
        Assert.AreEqual(1, statistics.Frames);
        Assert.IsNull(statistics.Drawings);
        Assert.IsNull(statistics.LastDrawing);
        Assert.IsNull(statistics.RendererMemory);
        Assert.IsNull(statistics.GpuTime);
        Assert.AreEqual(default, statistics.AllDrawings);
    }

    [TestMethod]
    public void TimesOfTheGpu_ComeSomeFramesLater_AndBelongToTheirFrame()
    {
        using var app = new MeteredRun();
        using var listening = app.Log.Listen();
        app.Meter.MeasuresGpu = true;
        app.Change();
        app.TellFrame();
        Assert.IsTrue(app.Screen.IsFrameWanted, "The GPU still works.");
        var slow = app.Screen.Frames[^1].Id;
        app.Change();
        var fast = app.Screen.Frames[^1].Id;
        Assert.IsNull(app.Log.GetStatistics(app.Window, s_ever).GpuTime);

        app.Meter.Tell(fast, 2);
        app.Meter.Tell(slow, 9);
        app.TellFrame();
        Assert.IsFalse(app.Screen.IsFrameWanted, "All is known, and the window rests.");
        var statistics = app.Log.GetStatistics(app.Window, s_ever);
        Assert.AreEqual((TimeSpan.FromMilliseconds(2), TimeSpan.FromMilliseconds(9)), (statistics.GpuTime!.Value.P50, statistics.GpuTime.Value.Worst));

        // The display of the test shows a frame each 8 ms.
        app.Meter.MeasuresGpu = false;
        app.Change();
        Assert.AreEqual(0, app.Log.GetStatistics(app.Window, s_ever).LateFrames, "Nobody knew the time of the display in the first frames.");
        app.Meter.MeasuresGpu = true;
        app.Change();
        app.Meter.Tell(app.Screen.Frames[^1].Id, 9);
        app.TellFrame();
        Assert.AreEqual(1, app.Log.GetStatistics(app.Window, s_ever).LateFrames);
        var late = app.Log.GetLateFrames(app.Window, s_ever).Single();
        Assert.AreEqual((FrameStep.Gpu, TimeSpan.FromMilliseconds(9)), (late.Step, late.GpuTime!.Value));
        Assert.AreEqual(FrameStep.Draw, (late with { DrawTime = TimeSpan.FromMilliseconds(5), PresentTime = TimeSpan.FromMilliseconds(4), GpuTime = TimeSpan.FromMilliseconds(6) }).Step, "The GPU was in time.");
    }

    [TestMethod]
    public void GpuThatNeverAnswers_KeepsNothingAwake()
    {
        using var app = new MeteredRun();
        using var listening = app.Log.Listen();
        app.Meter.MeasuresGpu = true;
        app.Change();
        var tries = 0;
        for (; app.Screen.IsFrameWanted; tries++)
        {
            Assert.IsLessThan(20, tries);
            app.TellFrame();
        }

        Assert.IsGreaterThan(2, tries);
        Assert.AreEqual(2, app.Screen.Frames.Count, "It asked for the time only, and drew nothing.");
    }

    [TestMethod]
    public void RealFrames_DrawOnlyWhatChanges()
    {
        var other = new TextBlock("Other") { Width = 300, Height = 300 };
        using var app = TestApplication.Show(new VStack(new Button("Click"), other));
        using var listening = app.Inspector.Frames.Listen();
        app.Find(Role.Button).Hover();
        var statistics = app.Inspector.Frames.GetStatistics(app.Window, s_ever);
        var last = statistics.LastDrawing!.Value;
        Assert.IsLessThan(last.WindowPixels / 4, last.DrawnPixels);
        Assert.AreEqual(last.DrawnPixels, last.ChangedPixels, "A window of a test has one image.");
        Assert.IsGreaterThan(0, last.DrawCalls);
        Assert.IsGreaterThan(0, statistics.RendererMemory!.Value.Shapes.Bytes, "It has the glyphs.");
        Assert.AreEqual(0, last.NewGlyphs, "The text was there before somebody listened.");
        Assert.IsNull(statistics.GpuTime);
    }

    [TestMethod]
    public void CountWork_CountsThePixels()
    {
        var color = new State<ThemeColor>(ThemeColor.Accent);
        var box = new Probe(30, 20) { Fill = ThemeColor.Accent };
        using var app = TestApplication.Show(new VStack(box, "Text"));
        Assert.AreEqual(0, app.CountWork(app.Turn).DrawnPixels);

        var work = app.CountWork(() => box.Fill = ThemeColor.Ink);
        var pixels = 30L * 20 * (long)(app.Window.Scale * app.Window.Scale);
        Assert.IsTrue(work.DrawnPixels >= pixels && work.DrawnPixels < pixels * 1.5, $"{work}");
        Assert.AreEqual(work, app.CountWork(() => box.Fill = ThemeColor.Accent));

        // Two frames cost twice as much, and who listens since long before counts the same.
        using var listening = app.Inspector.Frames.Listen();
        Assert.AreEqual(work.DrawnPixels * 2, app.CountWork(() =>
        {
            box.Fill = ThemeColor.Ink;
            app.Turn();
            box.Fill = ThemeColor.Accent;
        }).DrawnPixels);
    }

    [TestMethod]
    public void PopupWithAWindowOfItsOwn_HasItsFramesInTheLog()
    {
        var button = new Button("Menu");
        var item = new Probe(80, 300);
        var layer = new Layer { Content = item, Anchor = button };
        using var app = TestApplication.Show(button);
        app.Resize(new SizeF64(120, 80));
        layer.Open(button);
        app.Turn();
        Assert.IsTrue(layer.HasWindow);
        var log = app.Inspector.Frames;
        using var listening = log.Listen();
        app.Turn();
        item.Fill = ThemeColor.Ink;
        app.Turn();
        var statistics = log.GetStatistics(app.Window, s_ever);
        Assert.AreEqual((1, 2, 0), (statistics.Scenes, statistics.Frames, statistics.ReplacedScenes));
        Assert.AreEqual(80 * 300, statistics.LastDrawing!.Value.DrawnPixels, "The popup has changed, and its window not.");
        Assert.AreEqual(1, statistics.Drawings!.Value.Frames);
        layer.Close();
        app.Turn();
        Assert.IsGreaterThanOrEqualTo(2, log.GetStatistics(app.Window, s_ever).Frames);
    }

    [TestMethod]
    public void FramesOfTheOverlayAlone_DoNotCount()
    {
        using var app = TestApplication.Show(new Button("Click"));
        using var listening = app.Inspector.Frames.Listen();
        app.Inspector.ShowOverlay(app.Window);
        app.Turn();
        var statistics = app.Inspector.Frames.GetStatistics(app.Window, s_ever);
        Assert.AreEqual(default, statistics.AllDrawings);
        app.Find(Role.Button).Hover();
        var last = app.Inspector.Frames.GetStatistics(app.Window, s_ever).LastDrawing!.Value;
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(last, app.Inspector.Frames.GetStatistics(app.Window, s_ever).LastDrawing);
        Assert.AreEqual(1, app.Inspector.Frames.GetStatistics(app.Window, s_ever).AllDrawings.Frames);
    }

    [TestMethod]
    public void FramesOfTheOverlayAlone_PushNoTimeOutOfTheLog()
    {
        using var app = new MeteredRun(features: PlatformFeatures.FrameShown);
        using var listening = app.Log.Listen();
        app.Meter.MeasuresGpu = true;
        app.Change();
        var frame = app.Screen.Frames[^1].Id;
        app.Meter.Tell(frame, 25);
        var inspector = AppInspector.Get(app.Window.Application!);
        for (var i = 0; i < 1100; i++)
        {
            if (i % 2 == 0)
            {
                inspector.ShowOverlay(app.Window);
            }
            else
            {
                inspector.HideOverlay(app.Window);
            }

            app.Run.Turn();
            app.Meter.Tell(app.Screen.Frames[^1].Id, 1);
        }

        Assert.IsGreaterThan(1000, app.Screen.Frames.Count);
        var statistics = app.Log.GetStatistics(app.Window, s_ever);
        Assert.AreEqual((1, TimeSpan.FromMilliseconds(25)), (statistics.Frames, statistics.GpuTime?.Worst));
    }

    [TestMethod]
    public void AnotherOverlay_IsNoDrawingOfTheApp()
    {
        var probe = new Probe(30, 20);
        using var app = TestApplication.Show(probe);
        using var listening = app.Inspector.Frames.Listen();
        app.Inspector.ShowOverlay(app.Window, OverlayContent.Redraws);
        app.Turn();
        app.Inspector.HideOverlay(app.Window);
        app.Inspector.ShowOverlay(app.Window);
        probe.Fill = ThemeColor.Signal;
        app.Turn();
        var statistics = app.Inspector.Frames.GetStatistics(app.Window, s_ever);
        Assert.AreEqual(1, statistics.Frames);
        Assert.IsNull(statistics.LastDrawing, "It has the pixels of the new panel too.");
    }

    [TestMethod]
    public void ANewLog_KnowsNothingOfTheChangesInTheOldOne()
    {
        var probe = new Probe(30, 20);
        using var app = TestApplication.Show(probe);
        var plain = app.Platform.Windows[0].Capture();
        app.Inspector.ShowOverlay(app.Window, OverlayContent.Redraws);
        app.Turn();
        var before = app.Platform.Windows[0].Capture();
        app.Inspector.HideOverlay(app.Window);
        app.Turn();
        using (app.Inspector.Frames.Listen())
        {
            probe.Fill = ThemeColor.Ink;
            app.Turn();
            probe.Fill = ThemeColor.Signal;
            app.Turn();
        }

        app.Inspector.ShowOverlay(app.Window, OverlayContent.Redraws);
        app.Turn();
        app.Advance(TimeSpan.FromSeconds(1));
        var picture = app.Inspector.Render(default).Bitmap!;
        var shown = app.Platform.Windows[0].Capture();
        var row = (int)(probe.GetPositionInWindow().Y + 10);
        Assert.IsTrue(shown.GetRow(row)[..(20 * 4)].SequenceEqual(picture.GetRow(row)[..(20 * 4)]), "Nothing has changed since the overlay is there.");
    }

    [TestMethod]
    public void AWindowThatAsksForAnotherFrameInOne_GetsBothIntoTheLog()
    {
        using var app = new MeteredRun();
        using var listening = app.Log.Listen();
        app.Meter.Next = Create(pixels: 100, drawCalls: 1);
        app.Screen.Presenting = () =>
        {
            app.Screen.Presenting = null;
            app.Screen.Sink.Exposed();
        };
        var before = app.Screen.Frames.Count;
        app.Change();
        Assert.AreEqual(before + 2, app.Screen.Frames.Count);
        var statistics = app.Log.GetStatistics(app.Window, s_ever);
        Assert.AreEqual((2, 200L), (statistics.Frames, statistics.AllDrawings.DrawnPixels));
    }

    [TestMethod]
    public void CountWork_CountsNothingTwiceAfterAReload()
    {
        var color = ThemeColor.Accent;
        var probe = new Probe(30, 20);
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = probe = new Probe(30, 20) { Fill = color } });
        using var listening = app.Inspector.Frames.Listen();
        color = probe.Fill = ThemeColor.Ink;
        app.Turn();
        var before = app.Platform.Windows[0].FrameCount;
        var work = app.CountWork(() => app.Run(() => HotReload.Reload(app.Application)));
        Assert.AreEqual((0L, app.Platform.Windows[0].FrameCount - before), (work.DrawnPixels, work.Frames), "It looks the same.");
    }

    [TestMethod]
    public void TheMemoryOfTheRenderer_IsTheSameForEachWindow()
    {
        using var app = TestApplication.Show(new Button("Click"));
        using var listening = app.Inspector.Frames.Listen();
        app.Find(Role.Button).Hover();
        var before = app.Inspector.Frames.GetStatistics(app.Window, s_ever).RendererMemory!.Value.Bytes;
        var other = new Window("Other") { Width = 300, Height = 200, Content = "Words that need new glyphs" };
        app.Run(() => app.Application.Show(other));
        var after = app.Inspector.Frames.GetStatistics(app.Window, s_ever).RendererMemory!.Value;
        Assert.IsGreaterThan(before, after.Bytes);
        Assert.AreEqual(after, app.Inspector.Frames.GetStatistics(other, s_ever).RendererMemory);
    }

    [TestMethod]
    public void Changes_AreThoseOfTheLastScene_InEachWindow()
    {
        var (probe, item) = (new Probe(80, 20), new Probe(80, 300));
        var layer = new Layer { Content = item, Anchor = probe };
        using var app = TestApplication.Show(probe);
        app.Resize(new SizeF64(120, 80));
        layer.Open(probe);
        app.Turn();
        using var listening = app.Inspector.Frames.Listen();
        app.Turn();
        probe.Fill = ThemeColor.Ink;
        app.Turn();
        Assert.AreEqual((true, false), Get());
        item.Fill = ThemeColor.Ink;
        app.Turn();
        Assert.AreEqual((false, true), Get());

        // The same scene again changes nothing.
        app.Platform.Do(app.Window.View!.Exposed);
        app.Turn();
        Assert.AreEqual((false, true), Get());

        (bool Window, bool Popup) Get() => (FrameLog.GetLastChanges(app.Window, app.Window.View!, out _) is not null, FrameLog.GetLastChanges(app.Window, layer.View!, out _) is not null);
    }

    [TestMethod]
    public void FramesOfTheOverlayAlone_AskNobodyForTheirTime()
    {
        using var app = new MeteredRun(features: PlatformFeatures.FrameShown);
        using var listening = app.Log.Listen();
        app.Change();
        Assert.IsTrue(app.Screen.Frames[^1].WantsShown);
        app.Meter.MeasuresGpu = true;
        AppInspector.Get(app.Window.Application!).ShowOverlay(app.Window);
        var requests = app.Screen.Requests;
        app.Run.Turn();
        Assert.IsFalse(app.Screen.Frames[^1].WantsShown);
        Assert.AreEqual(requests, app.Screen.Requests);
    }

    private static RenderStatistics Create(int pixels, int drawCalls) => new()
    {
        Area = new Rect32(0, 0, pixels, 1),
        TargetSize = new Size32(200, 100),
        DrawCalls = drawCalls,
        ImageCache = new CacheStatistics { Bytes = 7 },
        ShapeCache = new CacheStatistics { Bytes = 8 },
        LayerCache = new CacheStatistics { Bytes = 9 },
    };

    private sealed class MeteredRun : IDisposable
    {
        private readonly Probe _probe = new(10, 10);

        public MeteredRun(bool hasMeter = true, PlatformFeatures features = PlatformFeatures.SeveralWindows)
        {
            Clock.MoveTo(TimeSpan.FromSeconds(1));
            Window = new Window("Test") { Width = 200, Height = 100, Content = _probe };
            Run = new ScriptedRun(new ScriptedPlatform
            {
                Features = features,
                Created = window =>
                {
                    window.Meter = hasMeter ? Meter : null;
                    window.Presenting = () => Meter.Waiting += Meter.MeasuresGpu ? 1 : 0;
                },
            }, Window, Clock);
            Run.Turn();
            Screen = Run.Platform.Windows[0];
            Log = AppInspector.Get(Window.Application!).Frames;
        }

        public TestClock Clock { get; } = new();

        public ScriptedRun Run { get; }

        public Window Window { get; }

        public ScriptedWindow Screen { get; }

        public FrameLog Log { get; }

        public PlayedMeter Meter { get; } = new();

        public void Change()
        {
            _probe.Fill = _probe.Fill == ThemeColor.Accent ? ThemeColor.Ink : ThemeColor.Accent;
            Run.Turn();
        }

        public void TellFrame()
        {
            Screen.TellFrame(Clock.Now.TotalMilliseconds);
            Run.Turn();
        }

        public void Dispose() => Run.Dispose();
    }

    private sealed class PlayedMeter : IFrameMeter
    {
        private readonly Queue<FrameGpuTime> _times = new();

        public bool MeasuresGpu { get; set; }

        /// <summary>Gets or sets for how many frames the GPU still works.</summary>
        public int Waiting { get; set; }

        /// <summary>Gets how often somebody was interested.</summary>
        public int Asked { get; private set; }

        public RenderStatistics? Next { get; set; }

        public bool IsOn
        {
            get;
            set
            {
                Asked++;
                field = value;
            }
        }

        public RenderStatistics? LastFrame
        {
            get
            {
                Asked++;
                return Next;
            }
        }

        public PixelArea LastChanges => new Rect32(0, 0, 10, 1);

        public bool AwaitsGpuTimes => Waiting > 0;

        public void Tell(long frame, double milliseconds) => _times.Enqueue(new FrameGpuTime(frame, TimeSpan.FromMilliseconds(milliseconds)));

        public int ReadGpuTimes(Span<FrameGpuTime> times)
        {
            var count = 0;
            while (count < times.Length && _times.TryDequeue(out var time))
            {
                times[count++] = time;
                Waiting--;
            }

            return count;
        }
    }
}

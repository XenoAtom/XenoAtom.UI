// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>The user pulls an edge of a window, and the system does not come back until the edge is released.</summary>
[TestClass]
[DoNotParallelize]
public sealed class ResizeTests
{
    [TestMethod]
    [Timeout(30_000)]
    public void EachNewSize_IsDrawnBeforeTheSystemGoesOn()
    {
        PlayedPlatform.Run(static () => new Window("Test") { Width = 200, Height = 100, Content = new Button("Go") }, Play);

        static IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            platform.Platform.DrawsInEvents = true;
            for (var i = 0; i < 10; i++)
            {
                var frames = platform.FrameCount;
                Assert.IsTrue(SDL_SetWindowSize(platform.Window, 210 + i, 100));
                Assert.IsGreaterThan(frames, platform.FrameCount);
                Assert.HasCount((210 + i) * 100 * 4, platform.GetPixels());
            }

            yield break;
        }
    }

    /// <summary>SDL holds a lock while it tells of an event. The application tells the window of its news meanwhile, and must not wait for this lock.</summary>
    [TestMethod]
    [Timeout(30_000)]
    public void AnApplicationWithNews_DoesNotWaitForTheEndOfTheEvent()
    {
        Application? application = null;
        PlayedPlatform.Run(
            () =>
            {
                application = Application.Current;
                return new Window("Test") { Width = 200, Height = 100, Content = new Button("Go") };
            },
            Play);

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            platform.Platform.DrawsInEvents = true;
            for (var i = 0; i < 10; i++)
            {
                using var isFree = new ManualResetEventSlim();
                var wasFree = true;
                platform.Presented = () =>
                {
                    platform.Presented = null;
                    application!.Dispatcher.Post(isFree.Set);
                    wasFree = isFree.Wait(TimeSpan.FromSeconds(5));
                };
                Assert.IsTrue(SDL_SetWindowSize(platform.Window, 210 + i, 100));
                Assert.IsNull(platform.Presented);
                Assert.IsTrue(wasFree, "The UI thread waits for the event that shows its picture.");
                var frames = platform.FrameCount;
                platform.PushWindowEvent(SDL_EventType.SDL_EVENT_WINDOW_EXPOSED);
                yield return () => platform.FrameCount > frames;
            }
        }
    }

    /// <summary>The next size comes after the screen has the picture of this one. A size for which the application has no picture yet is not worth it.</summary>
    [TestMethod]
    [Timeout(30_000)]
    public void EachPictureOfANewSize_IsWaitedFor()
    {
        using var model = new ResizeModel(drawsInEvents: true);
        var waits = model.CountWaits();
        for (var i = 1; i <= 5; i++)
        {
            model.Resize(200 + i);
        }

        model.TellTimer();
        Assert.AreEqual(5, waits.Count);
        Assert.IsTrue(waits.TrueForAll(static wait => wait.Window == wait.Picture));
    }

    [TestMethod]
    [Timeout(30_000)]
    public void ASizeWithoutANewPicture_IsNotWaitedFor()
    {
        using var model = new ResizeModel(drawsInEvents: true);
        var waits = model.CountWaits();
        model.Resize(210);
        Assert.HasCount(1, waits);
        model.IsBusy = true;
        model.Resize(220);
        model.Resize(210);
        Assert.HasCount(1, waits, "The picture of this size is an old one.");
        model.IsBusy = false;
        model.Resize(230);
        Assert.HasCount(2, waits);
    }

    /// <summary>The user pulls nothing here, so nobody waits, and the frame comes as each other one.</summary>
    [TestMethod]
    [Timeout(30_000)]
    public void ALimitThatMakesTheWindowLarger_DrawsNothingInItsEvent()
    {
        using var model = new ResizeModel(drawsInEvents: true);
        var waits = model.CountWaits();
        model.SetMinWidth(300);
        Assert.IsEmpty(waits);
        Assert.AreEqual(300, model.Width);
    }

    /// <summary>With X11 the sizes wait in the queue of SDL, and only the last one is worth a frame.</summary>
    [TestMethod]
    [Timeout(30_000)]
    public void ASystemThatDoesNotWait_GetsNoFrameInItsEvent()
    {
        PlayedPlatform.Run(static () => new Window("Test") { Width = 200, Height = 100, Content = new Button("Go") }, Play);

        static IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            var frames = platform.FrameCount;
            for (var i = 0; i < 10; i++)
            {
                Assert.IsTrue(SDL_SetWindowSize(platform.Window, 210 + i, 100));
            }

            Assert.AreEqual(frames, platform.FrameCount);
            yield return () => platform.GetPixels().Length == 219 * 100 * 4;
        }
    }

    /// <summary>The window moves with its title. Nothing in it changes, so nothing is drawn.</summary>
    [TestMethod]
    [Timeout(30_000)]
    public void AWindowThatOnlyMoves_SendsNoFrame()
    {
        using var model = new ResizeModel(drawsInEvents: true);
        var frames = model.Frames;
        for (var i = 0; i < 20; i++)
        {
            model.TellTimer();
        }

        Assert.AreEqual(frames, model.Frames);
    }

    // The mouse, the time for the layout, whether each size is drawn in its event, and the longest time from a size to its picture in the middle and at worst.
    [TestMethod]
    [Timeout(30_000)]
    [DataRow(125, 2, false, 13.0, 19.0)]
    [DataRow(125, 2, true, 3.0, 3.0)]
    [DataRow(1000, 2, false, 13.0, 19.0)]
    [DataRow(1000, 2, true, 3.0, 3.0)]
    [DataRow(1000, 8, true, 9.0, 9.0)]
    public void TheNewPart_HasItsPictureSoon(int moves, int layout, bool drawsInEvents, double middle, double worst)
    {
        using var model = new ResizeModel(drawsInEvents) { LayoutTime = TimeSpan.FromMilliseconds(layout) };
        var (actualMiddle, actualWorst, sizes, frames) = model.Pull(TimeSpan.FromSeconds(2), moves);
        Console.WriteLine($"{moves} moves a second, layout {layout} ms, in the event {drawsInEvents}: middle {actualMiddle:F1}, worst {actualWorst:F1} ms, {sizes / 2} sizes and {frames / 2} frames a second");
        Assert.IsLessThanOrEqualTo(middle + .01, actualMiddle);
        Assert.IsLessThanOrEqualTo(worst + .01, actualWorst);
    }

    /// <summary>
    /// The loop of Windows while the user pulls an edge, on a clock that the work moves: a message of the mouse gives the window its size, moves that come meanwhile become one, and
    /// the timer of SDL comes only when no other message waits. One thread runs the window and the application, so their times add up.
    /// </summary>
    private sealed class ResizeModel : IDisposable
    {
        private static readonly TimeSpan s_timer = TimeSpan.FromMilliseconds(15.6);
        private readonly SdlFrameTests.ManualTime _time = new();
        private readonly ApplicationRunner _runner;
        private readonly ModelPlatform _platform;
        private readonly Window _window;

        public ResizeModel(bool drawsInEvents)
        {
            SDL_SetHint(SDL_HINT_VIDEO_DRIVER, "dummy");
            _platform = new ModelPlatform(new SdlPlatform(new Surfaces(this), static _ => null));
            Window? window = null;
            _runner = new ApplicationRunner(_platform, new ApplicationInfo { TimeProvider = _time }, () => window = new Window("Test") { Width = 200, Height = 100, Content = new Slow(this) });
            RunFrames();
            _window = window!;
            _platform.Inner.DrawsInEvents = drawsInEvents;
        }

        public TimeSpan LayoutTime { get; init; } = TimeSpan.FromMilliseconds(2);

        public int Frames { get; private set; }

        public int Width => _platform.Window.Metrics!.Value.Pixels.Width;

        private int ShownWidth { get; set; }

        /// <summary>Gets or sets whether the driver has no image for a frame.</summary>
        public bool IsBusy { get; set; }

        private TimeSpan Now => ApplicationInfo.GetTime(_time);

        public void Resize(int width) => Assert.IsTrue(SDL_SetWindowSize(_platform.Window.NativeWindow, width, 100));

        /// <summary>The application changes its limit.</summary>
        public void SetMinWidth(double width)
        {
            (_window.MinWidth, _window.MinHeight) = (width, 100);
            RunFrames();
        }

        /// <summary>Gets a list with the width of the window and the one of its picture, for each time that the platform waits for the screen.</summary>
        public List<(int Window, int Picture)> CountWaits()
        {
            var background = new Screen(this);
            _platform.Window.Background = background;
            return background.Waits;
        }

        public void TellTimer()
        {
            _time.Advance(s_timer);
            PushTimer();
        }

        /// <returns>The time from a new size to a picture at least as large, the count of the sizes and the one of the frames.</returns>
        public (double Middle, double Worst, int Sizes, int Frames) Pull(TimeSpan length, int moves)
        {
            var start = Now;
            var timer = start + s_timer;
            var waiting = new Queue<(int Width, TimeSpan Time)>();
            var ages = new List<double>();
            var (sizes, frames) = (0, Frames);
            var width = 200;
            while (Now - start < length)
            {
                var wanted = 200 + (int)((Now - start).TotalSeconds * moves);
                if (wanted != width)
                {
                    width = wanted;
                    sizes++;
                    waiting.Enqueue((width, Now));
                    Assert.IsTrue(SDL_SetWindowSize(_platform.Window.NativeWindow, width, 100));
                }
                else if (Now >= timer)
                {
                    PushTimer();
                    timer = Now + s_timer;
                }

                while (waiting.TryPeek(out var first) && first.Width <= ShownWidth)
                {
                    ages.Add((Now - first.Time).TotalMilliseconds);
                    waiting.Dequeue();
                }

                _time.Advance(TimeSpan.FromMilliseconds(.1));
            }

            ages.Sort();
            return (ages[ages.Count / 2], ages[^1], sizes, Frames - frames);
        }

        public void Dispose()
        {
            _runner.Dispose();
            SDL_ResetHint(SDL_HINT_VIDEO_DRIVER);
        }

        private void RunFrames()
        {
            for (var i = 0; i < 20; i++)
            {
                _runner.Turn();
                _time.Advance(TimeSpan.FromMilliseconds(20));
            }
        }

        private void PushTimer()
        {
            var e = default(SDL_Event);
            (e.window.type, e.window.windowID, e.window.data1) = (SDL_EventType.SDL_EVENT_WINDOW_EXPOSED, _platform.Window.Id, 1);
            PlayedPlatform.Push(e);
        }

        private sealed class Screen(ResizeModel model) : WindowBackground
        {
            public List<(int Window, int Picture)> Waits { get; } = [];

            public override void SetColor(ColorRgba8 color)
            {
            }

            public override void WaitForScreen() => Waits.Add((model.Width, model.ShownWidth));
        }

        private sealed class Slow(ResizeModel model) : Visual
        {
            protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(50, 50));

            protected override void OnArrange(ArrangeContext context) => model._time.Advance(model.LayoutTime);

            protected override void OnRender(DrawContext context) => context.Fill(context.Bounds, Color.Parse("#ff0000"));
        }

        private sealed class Surfaces(ResizeModel model) : WindowSurfaces
        {
            private readonly SoftwareSurfaces _inner = new();

            public override SDL_WindowFlags WindowFlags => 0;

            public override WindowSurface Create(SDL_Window window, bool isTransparent) => new Surface(model, _inner.Create(window, isTransparent));

            public override void Dispose() => _inner.Dispose();
        }

        private sealed class Surface(ResizeModel model, WindowSurface inner) : WindowSurface
        {
            public override long FrameCount => inner.FrameCount;

            public override TimeSpan LastWait => TimeSpan.Zero;

            public override bool? IsTransparent => inner.IsTransparent;

            public override IFrameMeter Meter => inner.Meter;

            public override PresentResult Present(in WindowFrame frame, in WindowMetrics metrics)
            {
                if (model.IsBusy)
                {
                    return PresentResult.Later;
                }

                var count = inner.FrameCount;
                var result = inner.Present(frame, metrics);
                if (inner.FrameCount != count)
                {
                    model._time.Advance(TimeSpan.FromMilliseconds(1));
                    model.ShownWidth = (int)frame.Metrics.Size.Width;
                    model.Frames++;
                }

                return result;
            }

            public override bool TryReadShown(out long frame, out TimeSpan age)
            {
                (frame, age) = (0, default);
                return false;
            }

            public override void Invalidate() => inner.Invalidate();

            public override void Dispose() => inner.Dispose();
        }

        private sealed class ModelPlatform(SdlPlatform inner) : IWindowPlatform
        {
            public SdlPlatform Inner => inner;

            public SdlWindow Window { get; private set; } = null!;

            public PlatformFeatures Features => inner.Features;

            public void Start(IPlatformSink sink) => inner.Start(sink);

            public IPlatformWindow Create(in WindowRequest request, IWindowSink sink) => Window = (SdlWindow)inner.Create(request, sink);

            public void Wait(bool mayBlock) => inner.Wait(mayBlock);

            public void Wake() => inner.Wake();

            public void Dispose() => inner.Dispose();
        }
    }
}

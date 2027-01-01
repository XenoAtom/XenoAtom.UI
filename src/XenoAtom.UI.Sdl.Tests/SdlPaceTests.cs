// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>When a window of SDL gets its next frame after one that had to wait for an image.</summary>
[TestClass]
[DoNotParallelize]
public sealed partial class SdlPaceTests
{
    [TestMethod]
    [Timeout(30_000)]
    public void AFrameThatIsNotNeededAnyMore_EndsTheTriesForAnImage()
    {
        using var test = new Setup();
        test.Present(PresentResult.Shown);
        test.Present(PresentResult.Later);
        test.Time.Advance(TimeSpan.FromMilliseconds(100));

        // The window shows this picture already, so the window system gets nothing.
        test.Present(PresentResult.Shown, isNew: false);
        Assert.AreEqual(1, test.CountFrames(TimeSpan.Zero), "Without a pace, each request has an answer at once.");
        Assert.AreEqual(6, test.CountFrames(TimeSpan.FromMilliseconds(100)), 1);
    }

    [TestMethod]
    [Timeout(30_000)]
    public void AWindowThatWasHidden_TriesAgainSoon()
    {
        using var test = new Setup();
        test.Present(PresentResult.Later);
        test.Push(SDL_EventType.SDL_EVENT_WINDOW_MINIMIZED);
        test.Platform.Wait(false);
        test.Time.Advance(TimeSpan.FromSeconds(10));
        test.Push(SDL_EventType.SDL_EVENT_WINDOW_RESTORED);
        test.Platform.Wait(false);
        test.Present(PresentResult.Later);
        Assert.IsGreaterThan(0, test.CountFrames(TimeSpan.FromMilliseconds(3)), "Nothing has waited for ten seconds.");
    }

    [TestMethod]
    [Timeout(30_000)]
    public void AnImageThatGetsFree_WakesTheWindowAtOnce()
    {
        using var test = new Setup();
        test.Present(PresentResult.Later);
        test.Time.Advance(TimeSpan.FromSeconds(2));
        test.Present(PresentResult.Later);
        Assert.AreEqual(0, test.CountFrames(TimeSpan.FromMilliseconds(50)), "After two seconds the window asks only now and then.");

        // Without the wake this thread would sleep until the next try.
        using var _ = new Timer(_ => test.Surface.ImageReady!(), null, TimeSpan.FromMilliseconds(20), Timeout.InfiniteTimeSpan);
        test.Platform.Wait(true);
        Assert.IsGreaterThan(0, test.CountFrames(TimeSpan.Zero));
    }

    [TestMethod]
    [Timeout(30_000)]
    public void AWindowThatNobodySees_GivesBackWhatOnlyAFrameNeeds()
    {
        using var test = new Setup();
        test.Present(PresentResult.Shown);
        Assert.AreEqual(0, test.Surface.Rests);
        test.Push(SDL_EventType.SDL_EVENT_WINDOW_OCCLUDED);
        test.Platform.Wait(false);
        Assert.AreEqual(1, test.Surface.Rests);
        test.Push(SDL_EventType.SDL_EVENT_WINDOW_EXPOSED);
        test.Platform.Wait(false);
        Assert.AreEqual(1, test.Surface.Rests);
        test.Push(SDL_EventType.SDL_EVENT_WINDOW_MINIMIZED);
        test.Platform.Wait(false);
        Assert.AreEqual(2, test.Surface.Rests);
    }

    [TestMethod]
    [Timeout(30_000)]
    public void AWindowAtRest_GivesBackWhatOnlyAFrameNeeds_AndThenSleepsWithoutATime()
    {
        using var test = new Setup();
        test.Surface.CanRestAfterFrame = true;
        for (var i = 0; i < 3; i++)
        {
            test.Present(PresentResult.Shown);
            Assert.AreEqual(test.Platform.Now + TimeSpan.FromSeconds(2), test.Window.WakeAt);
            test.Time.Advance(TimeSpan.FromSeconds(1.9));
            test.Platform.Wait(false);
            Assert.AreEqual(0, test.Surface.Rests, "Each frame moves the time, so a caret that blinks keeps the picture.");
        }

        test.Time.Advance(TimeSpan.FromSeconds(.1));
        test.Platform.Wait(false);
        Assert.AreEqual(1, test.Surface.Rests);
        Assert.IsNull(test.Window.WakeAt);

        // There is nothing to give back.
        test.Surface.CanRestAfterFrame = false;
        test.Present(PresentResult.Shown);
        Assert.IsNull(test.Window.WakeAt);

        // A window that is hidden has done it already.
        test.Surface.CanRestAfterFrame = true;
        test.Present(PresentResult.Shown);
        test.Push(SDL_EventType.SDL_EVENT_WINDOW_MINIMIZED);
        test.Platform.Wait(false);
        Assert.AreEqual(2, test.Surface.Rests);
        Assert.IsNull(test.Window.WakeAt);
    }

    private sealed class Setup : IPlatformSink, IWindowSink, IDisposable
    {
        private readonly PlayedSurface _surface = new();
        private readonly IPlatformWindow _window;
        private int _frames;

        public Setup()
        {
            SDL_SetHint(SDL_HINT_VIDEO_DRIVER, "dummy");
            Platform = new SdlPlatform(new PlayedSurfaces(_surface), static _ => null);
            Platform.Start(this);
            _window = Platform.Create(new WindowRequest("Test", new SizeF64(100, 100)), this);
            Platform.Wait(false);
        }

        public SdlPlatform Platform { get; }

        public SdlFrameTests.ManualTime Time { get; } = new();

        public PlayedSurface Surface => _surface;

        public SdlWindow Window => (SdlWindow)_window;

        /// <summary>Gets what the window has told last.</summary>
        public WindowState State { get; private set; }

        public ApplicationInfo Application { get; } = new();

        public TimeProvider TimeProvider => Time;

        public void Present(PresentResult result, bool isNew = true)
        {
            _surface.Next = (result, isNew);
            Assert.AreEqual(result, _window.Present(new WindowFrame { Picture = new PictureRecorder(), Metrics = _window.Metrics!.Value }));
        }

        /// <summary>Gives a frame that the driver does not take.</summary>
        public void Fail()
        {
            _surface.Fails = true;
            Assert.ThrowsExactly<InvalidOperationException>(() => _window.Present(new WindowFrame { Picture = new PictureRecorder(), Metrics = _window.Metrics!.Value }));
            _surface.Fails = false;
        }

        /// <summary>Asks for a frame again and again, and counts how often it is time for one.</summary>
        public int CountFrames(TimeSpan length)
        {
            _frames = 0;
            for (var time = TimeSpan.Zero; time <= length; time += TimeSpan.FromMilliseconds(.1))
            {
                for (var i = 0; i < 3; i++)
                {
                    _window.RequestFrame();
                    Platform.Wait(false);
                }

                Time.Advance(TimeSpan.FromMilliseconds(.1));
            }

            return _frames;
        }

        public void Push(SDL_EventType type)
        {
            var e = default(SDL_Event);
            (e.window.type, e.window.windowID) = (type, ((SdlWindow)_window).Id);
            PlayedPlatform.Push(e);
        }

        public void Dispose()
        {
            Platform.Dispose();
            SDL_ResetHint(SDL_HINT_VIDEO_DRIVER);
        }

        public void FrameDue(in FrameTiming timing) => _frames++;

        public void StateChanged(WindowState state) => State = state;

        public void Stopping()
        {
        }

        public void SettingsChanged(in SystemSettings settings)
        {
        }

        public void Resized(in WindowMetrics metrics)
        {
        }

        public void FrameShown(long frameId, in FrameTiming timing)
        {
        }

        public void Input(in Input.InputEvent input)
        {
        }

        public void TextInput(in Input.TextInputEvent input)
        {
        }

        public void CloseRequested(CloseReason reason)
        {
        }

        public void Exposed()
        {
        }

        public void DrawNow()
        {
        }
    }

    private sealed class PlayedSurfaces(PlayedSurface surface) : WindowSurfaces
    {
        public override SDL_WindowFlags WindowFlags => 0;

        public override WindowSurface Create(SDL_Window window, bool isTransparent) => surface;

        public override void Dispose()
        {
        }
    }

    private sealed class PlayedSurface : WindowSurface
    {
        private long _frameCount;

        public (PresentResult Result, bool IsNew) Next { get; set; }

        public bool Fails { get; set; }

        /// <summary>Gets how often the window has told that it needs no frame for some time.</summary>
        public int Rests { get; private set; }

        /// <summary>Gets or sets whether there is something to give back after the next frame.</summary>
        public bool CanRestAfterFrame { get; set; }

        public override bool CanRest => CanRestAfterFrame;

        public override void Rest() => Rests++;

        public override long FrameCount => _frameCount;

        public override TimeSpan LastWait => TimeSpan.Zero;

        public override bool? IsTransparent => false;

        public override IFrameMeter Meter => throw new NotSupportedException();

        public override PresentResult Present(in WindowFrame frame, in WindowMetrics metrics)
        {
            if (Fails)
            {
                throw new InvalidOperationException("The driver has failed.");
            }

            _frameCount += Next is { Result: PresentResult.Shown, IsNew: true } ? 1 : 0;
            return Next.Result;
        }

        public override bool TryReadShown(out long frame, out TimeSpan age)
        {
            (frame, age) = (0, default);
            return false;
        }

        public override void Invalidate()
        {
        }

        public override void Dispose()
        {
        }
    }
}

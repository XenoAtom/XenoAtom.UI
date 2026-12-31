// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Sdl.Tests;

// A compositor that says when it wants the next frame, as with Wayland. A driver could wait for this without an end.
public sealed partial class SdlPaceTests
{
    [TestMethod]
    [Timeout(30_000)]
    public void AWindow_WaitsUntilItsNextFrameIsWanted()
    {
        using var test = new Setup();
        var wanted = new PlayedWanted(test.Window);
        test.Present(PresentResult.Shown);
        Assert.AreEqual(0, test.CountFrames(TimeSpan.FromMilliseconds(100)));
        Assert.IsFalse(test.Window.CanPresent);
        Assert.AreEqual(1, test.Window.FrameCount);

        // The system itself waits for this one, such as after a new size. The driver would wait too.
        test.Present(PresentResult.Later);
        Assert.AreEqual(1, test.Window.FrameCount);

        wanted.Answer();
        Assert.AreEqual(1, test.CountFrames(TimeSpan.Zero));
        test.Present(PresentResult.Shown);
        Assert.AreEqual(2, test.Window.FrameCount);
        Assert.AreEqual(WindowState.None, test.State & WindowState.Covered);
    }

    [TestMethod]
    [Timeout(30_000)]
    public void AWindowWhoseNextFrameNobodyWants_IsCovered()
    {
        using var test = new Setup();
        var wanted = new PlayedWanted(test.Window);
        test.Present(PresentResult.Shown);

        // It has nothing new, so nobody has to know.
        test.Time.Advance(TimeSpan.FromSeconds(10));
        test.Platform.Wait(false);
        Assert.AreEqual(WindowState.None, test.State & WindowState.Covered);
        Assert.IsNull(test.Window.FrameDueAt);

        // Once it is due, and finds out that nobody sees it.
        test.Window.RequestFrame();
        test.Platform.Wait(false);
        Assert.AreEqual(WindowState.Covered, test.State & WindowState.Covered);
        Assert.IsNull(test.Window.FrameDueAt);
        Assert.IsTrue(test.Window.CanPresent);
        test.Present(PresentResult.Hidden);
        Assert.AreEqual(1, test.Window.FrameCount);

        // What the system tells does not make it seen.
        test.Push(SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED);
        test.Push(SDL_EventType.SDL_EVENT_WINDOW_EXPOSED);
        test.Platform.Wait(false);
        Assert.AreEqual(WindowState.Covered | WindowState.Active, test.State);

        // The answer wakes the thread that waits for events.
        wanted.Answer();
        test.Platform.Wait(true);
        Assert.AreEqual(WindowState.Active, test.State);
        test.Present(PresentResult.Shown);
        Assert.AreEqual(2, test.Window.FrameCount);
    }

    [TestMethod]
    [Timeout(30_000)]
    public void AWindowThatNobodySees_GetsOneFrameWithItsNewSize()
    {
        using var test = new Setup();
        _ = new PlayedWanted(test.Window);
        test.Present(PresentResult.Shown);
        test.Time.Advance(TimeSpan.FromSeconds(1));
        test.Window.RequestFrame();
        test.Platform.Wait(false);
        test.Present(PresentResult.Hidden);

        Assert.IsTrue(SDL_SetWindowSize(test.Window.NativeWindow, 120, 100));
        test.Platform.Wait(false);
        test.Present(PresentResult.Shown);
        test.Present(PresentResult.Hidden);
        Assert.AreEqual(2, test.Window.FrameCount);
        Assert.AreEqual(WindowState.Covered, test.State & WindowState.Covered);
    }

    [TestMethod]
    [Timeout(30_000)]
    public void AFrameThatWasNotGiven_WaitsForNoAnswer()
    {
        using var test = new Setup();
        var wanted = new PlayedWanted(test.Window);
        test.Present(PresentResult.Shown);
        wanted.Answer();
        test.Present(PresentResult.Later);
        Assert.IsFalse(wanted.IsWaiting);
        test.Present(PresentResult.Shown, isNew: false);
        Assert.IsFalse(wanted.IsWaiting);

        test.Fail();
        Assert.IsFalse(wanted.IsWaiting);
        test.Present(PresentResult.Shown);
        Assert.IsTrue(wanted.IsWaiting);
    }

    private sealed class PlayedWanted : WantedFrames
    {
        private readonly SdlWindow _window;
        private bool _isWaiting;

        public PlayedWanted(SdlWindow window) => (_window, window.Wanted) = (window, this);

        public override bool IsWaiting => _isWaiting;

        public override void Begin() => _isWaiting = true;

        public override void Forget() => _isWaiting = false;

        public void Answer()
        {
            _isWaiting = false;
            _window.OnWanted();
        }

        public override void Dispose()
        {
        }
    }
}

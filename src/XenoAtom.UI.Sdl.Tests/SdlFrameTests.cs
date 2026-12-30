// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>When the platform of SDL tells that it is time for a frame, and what it tells of the state of a window.</summary>
[TestClass]
public sealed class SdlFrameTests
{
    private static readonly TimeSpan s_interval = TimeSpan.FromSeconds(1) / 60;

    [TestMethod]
    [DataRow(300, 200, 1.0, 300, 200, false, null, null)]
    [DataRow(300, 200, 0.8, 300, 200, false, 375, 250)]
    [DataRow(300, 200, 0.8, 375, 251, false, null, null)]
    [DataRow(240, 160, 1.0, 300, 200, false, 240, 160)]
    [DataRow(101, 100, 0.8, 101, 100, false, 126, 125)]
    [DataRow(101, 100, 0.8, 101, 100, true, 127, 125)]
    [DataRow(101, 100, 0.8, 126, 125, true, 127, 125)]
    [DataRow(101, 100, 0.8, 127, 125, true, null, null)]
    public void Window_KeepsItsSizeInUnits(double width, double height, double units, int pointsX, int pointsY, bool isOfContent, int? wantedX, int? wantedY)
        => Assert.AreEqual(wantedX is { } x ? (x, wantedY!.Value) : null, SdlWindow.FindSizeToKeep(new SizeF64(width, height), units, (pointsX, pointsY), isOfContent));

    [TestMethod]
    [Timeout(30_000)]
    public void Frames_FollowTheRhythmOfTheDisplay()
    {
        using var test = new Setup();
        test.Window.RequestFrame();
        test.Window.RequestFrame();
        test.Platform.Wait(false);
        Assert.HasCount(1, test.Frames);
        var first = test.Frames[0];
        Assert.IsTrue(first.IsEstimated);
        Assert.AreEqual(s_interval, first.Interval);
        Assert.AreEqual(test.Now + s_interval, first.Time);
        test.Platform.Wait(false);
        Assert.HasCount(1, test.Frames, "One request has one answer.");

        // The loop is a little late each time, and the times do not drift.
        for (var i = 1; i <= 100; i++)
        {
            test.Window.RequestFrame();
            test.Platform.Wait(false);
            Assert.HasCount(i, test.Frames);
            test.Time.Advance(first.Time + (s_interval * (i - 1)) + TimeSpan.FromMilliseconds(1) - test.Now);
            test.Platform.Wait(false);
            Assert.HasCount(i + 1, test.Frames);
            Assert.AreEqual(first.Time + (s_interval * i), test.Frames[i].Time);
        }

        // After a pause the rhythm starts again, and nothing comes twice.
        test.Time.Advance(TimeSpan.FromSeconds(1));
        test.Window.RequestFrame();
        test.Platform.Wait(false);
        Assert.HasCount(102, test.Frames);
        Assert.AreEqual(test.Now + s_interval, test.Frames[^1].Time);
    }

    [TestMethod]
    [Timeout(30_000)]
    public void HiddenWindow_GetsNoFrame()
    {
        using var test = new Setup();
        test.Window.RequestFrame();
        test.Push(SDL_EventType.SDL_EVENT_WINDOW_MINIMIZED);
        test.Platform.Wait(false);
        test.Time.Advance(TimeSpan.FromSeconds(1));
        test.Platform.Wait(false);
        Assert.IsEmpty(test.Frames);
        CollectionAssert.AreEqual(new[] { WindowState.Hidden }, test.States);
    }

    [TestMethod]
    [Timeout(30_000)]
    public void Wait_ComesBackForAFrame()
    {
        using var test = new Setup(TimeProvider.System);
        for (var i = 0; i < 10; i++)
        {
            test.Window.RequestFrame();
            while (test.Frames.Count <= i)
            {
                // Without the frame it would wait for an event that never comes.
                test.Platform.Wait(true);
            }
        }

        Assert.IsGreaterThanOrEqualTo(s_interval * 9, test.Frames[^1].Time - test.Frames[0].Time);
    }

    [TestMethod]
    [Timeout(30_000)]
    public void Events_ChangeTheState()
    {
        using var test = new Setup();
        foreach (var type in new[]
        {
            SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED, SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED, SDL_EventType.SDL_EVENT_WINDOW_OCCLUDED, SDL_EventType.SDL_EVENT_WINDOW_EXPOSED,
            SDL_EventType.SDL_EVENT_WINDOW_MAXIMIZED, SDL_EventType.SDL_EVENT_WINDOW_MINIMIZED, SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST, SDL_EventType.SDL_EVENT_WINDOW_RESTORED,
            SDL_EventType.SDL_EVENT_WINDOW_ENTER_FULLSCREEN, SDL_EventType.SDL_EVENT_WINDOW_LEAVE_FULLSCREEN,
        })
        {
            test.Push(type);
        }

        test.Platform.Wait(false);
        CollectionAssert.AreEqual(
            new[]
            {
                WindowState.Active, WindowState.Active | WindowState.Covered, WindowState.Active, WindowState.Active | WindowState.Maximized,
                WindowState.Active | WindowState.Maximized | WindowState.Hidden, WindowState.Maximized | WindowState.Hidden, WindowState.None,
                WindowState.FullScreen, WindowState.None,
            },
            test.States);
    }

    [TestMethod]
    [Timeout(30_000)]
    public void Request_ChangesTheWindowOfSdl()
    {
        using var test = new Setup(TimeProvider.System, new ApplicationInfo { AppId = "com.example.test" });
        test.Window.Update(new WindowRequest("Other", new SizeF64(100, 100)) { MinSize = new SizeF64(50, 40), MaxSize = new SizeF64(500, 400), Icon = new Bitmap(new Size32(16, 16), BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight, new byte[16 * 16 * 4]) });
        Assert.AreEqual("Other", SDL_GetWindowTitle(test.Handle));
        SDL_GetWindowMinimumSize(test.Handle, out var width, out var height);
        Assert.AreEqual((50, 40), (width, height));
        SDL_GetWindowMaximumSize(test.Handle, out width, out height);
        Assert.AreEqual((500, 400), (width, height));
        Assert.AreEqual("com.example.test", test.Platform.Identity?.AppId);
        Assert.EndsWith("com.example.test", test.Platform.Identity!.SettingsFolder!);
        Assert.AreNotEqual(test.Platform.Identity.SettingsFolder, test.Platform.Identity.CacheFolder);
        Assert.IsTrue((test.Platform.Features & PlatformFeatures.SeveralWindows) != 0);
    }

    [TestMethod]
    public void ContentThatIsTooLarge_DoesNotStopTheThread()
    {
        var request = new WindowRequest("Test", new SizeF64(100, 100)) { SizeToContent = true, MaxSize = new SizeF64(200.4, 200) };
        using var test = new Setup(new ManualTime(), new ApplicationInfo(), request);
        test.Window.Update(request with { Size = new SizeF64(500, 90) });
        Assert.AreEqual(new SizeF64(200, 90), test.Window.Metrics!.Value.Size);
        Assert.AreEqual(PresentResult.Later, test.Window.Present(new WindowFrame { Picture = new PictureRecorder(), Metrics = ScriptedMetrics(100, 100) }), "It is for the size before.");
        Assert.AreEqual(PresentResult.Shown, test.Window.Present(new WindowFrame { Picture = new PictureRecorder(), Metrics = test.Window.Metrics!.Value }));

        static WindowMetrics ScriptedMetrics(int width, int height) => new(new SizeF64(width, height), new Size32(width, height), 1);
    }

    [TestMethod]
    public void PartsOfAFrameThatNobodySees_DoNotCount()
    {
        var request = new WindowRequest("Test", new SizeF64(100, 100)) { Frame = WindowFrameKind.Content };
        using var test = new Setup(new ManualTime(), new ApplicationInfo(), request);
        var window = (SdlWindow)test.Window;
        WindowPartArea[] title = [new(RectF64.FromSize(0, 0, 50, 50), WindowPart.Title)];
        Assert.AreEqual(PresentResult.Shown, Present([]));
        SDL_HideWindow(window.NativeWindow);
        Assert.AreEqual(PresentResult.Hidden, Present(title));
        Assert.AreEqual(WindowPart.Content, window.FindPart(new PointF64(10, 10)));
        SDL_ShowWindow(window.NativeWindow);
        Assert.AreEqual(PresentResult.Shown, Present(title));
        Assert.AreEqual(WindowPart.Title, window.FindPart(new PointF64(10, 10)));

        PresentResult Present(WindowPartArea[] parts) => window.Present(new WindowFrame { Picture = new PictureRecorder(), Metrics = window.Metrics!.Value, Parts = parts });
    }

    [TestMethod]
    public void RaisingBothLimitsAtOnce()
    {
        using var test = new Setup();
        var request = new WindowRequest("Test", new SizeF64(100, 100)) { MaxSize = new SizeF64(200, 200) };
        test.Window.Update(request);
        test.Window.Update(request with { MinSize = new SizeF64(300, 300), MaxSize = new SizeF64(400, 400) });
        SDL_GetWindowMinimumSize(test.Handle, out var width, out var height);
        Assert.AreEqual((300, 300), (width, height));
    }

    [TestMethod]
    public unsafe void RepeatedFrameRequestsAllocateNothing()
    {
        using var test = new Setup();
        test.Frames.EnsureCapacity(300);
        Run();
        var start = GC.GetAllocatedBytesForCurrentThread();
        var requests = Run();
        var total = GC.GetAllocatedBytesForCurrentThread() - start;
        var display = SDL_GetDisplayForWindow(test.Handle);
        start = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++) SDL_GetCurrentDisplayMode(display);
        var modes = GC.GetAllocatedBytesForCurrentThread() - start;
        Assert.AreEqual(0, total, $"RequestFrame {requests} bytes, GetCurrentDisplayMode alone {modes} bytes");

        long Run()
        {
            long bytes = 0;
            for (var i = 0; i < 100; i++)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                test.Window.RequestFrame();
                bytes += GC.GetAllocatedBytesForCurrentThread() - before;
                test.Time.Advance(s_interval);
                test.Platform.Wait(false);
            }
            return bytes;
        }
    }

    /// <summary>The platform without the framework: the test is the window thread.</summary>
    [TestMethod]
    public void FirstSize_IsAwaitedOnlyOnce_AlsoWithAnotherTitle()
    {
        var request = new WindowRequest("Test", new SizeF64(100, 100)) { SizeToContent = true };
        using var test = new Setup(new ManualTime(), new ApplicationInfo(), request);
        var frame = new WindowFrame { Picture = new PictureRecorder(), Metrics = test.Window.Metrics!.Value };
        request = request with { Size = new SizeF64(120, 110) };
        test.Window.Update(request);
        Assert.AreEqual(PresentResult.Later, test.Window.Present(frame));
        for (var i = 0; i < 4; i++)
        {
            ((ManualTime)test.TimeProvider).Advance(TimeSpan.FromMilliseconds(300));
            test.Window.Update(request with { Title = $"Title {i}" });
            if (test.Window.Present(frame) == PresentResult.Shown)
            {
                return;
            }
        }
        Assert.Fail("Waited 1200 ms for the same size.");
    }

    [TestMethod]
    public void SizeBelowTheMinimum_DoesNotDelayTheFirstFrame()
    {
        var request = new WindowRequest("Test", new SizeF64(200, 200)) { SizeToContent = true, MinSize = new SizeF64(200, 200) };
        using var test = new Setup(new ManualTime(), new ApplicationInfo(), request);
        test.Window.Update(request with { Size = new SizeF64(100, 100) });
        Assert.AreEqual(new SizeF64(200, 200), test.Window.Metrics!.Value.Size);

        // Even though the frame matches the actual clamped Metrics (200, 200), AwaitsFirstSize stalls returning Later for 500ms!
        var result = test.Window.Present(new WindowFrame { Picture = new PictureRecorder(), Metrics = test.Window.Metrics!.Value });
        Assert.AreEqual(PresentResult.Shown, result, "Present should not stall with Later when window is already at MinSize.");
    }

    /// <summary>The user could make a window so narrow that its buttons were gone. A system does not allow this with its own title.</summary>
    [TestMethod]
    [DataRow(WindowFrameKind.Content, 0, 0, 300, 120)]
    [DataRow(WindowFrameKind.Content, 60, 0, 300, 60)]
    [DataRow(WindowFrameKind.Content, 0, 100, 300, 100)]
    [DataRow(WindowFrameKind.Content, 0, 0, 80, 80)]
    [DataRow(WindowFrameKind.System, 0, 0, 300, 0)]
    [DataRow(WindowFrameKind.None, 0, 0, 300, 0)]
    public void AWindowWithItsOwnTitle_KeepsRoomForItsButtons(WindowFrameKind frame, double min, double max, double width, double expected)
    {
        var request = new WindowRequest("Test", new SizeF64(width, 200)) { Frame = frame, MinSize = new SizeF64(min, 0), MaxSize = new SizeF64(max, 0) };
        Assert.AreEqual(new SizeF64(expected, expected > 0 ? 40 : 0), SdlWindow.GetLeastSize(request));
        Assert.AreEqual(request.MinSize, SdlWindow.GetLeastSize(request with { SizeToContent = true }));
    }

    internal sealed class Setup : IPlatformSink, IWindowSink, IDisposable
    {
        public Setup() : this(new ManualTime(), new ApplicationInfo())
        {
        }

        public Setup(TimeProvider time) : this(time, new ApplicationInfo())
        {
        }

        public Setup(TimeProvider time, ApplicationInfo info) : this(time, info, new WindowRequest("Test", new SizeF64(100, 100)))
        {
        }

        public Setup(TimeProvider time, ApplicationInfo info, WindowRequest request)
        {
            SDL_SetHint(SDL_HINT_VIDEO_DRIVER, "dummy");
            (TimeProvider, Application) = (time, info);
            Platform = Desktop.Software;
            Platform.Start(this);
            Window = Platform.Create(request, this);
            Handle = ((SdlWindow)Window).NativeWindow;
            Platform.Wait(false);
            Frames.Clear();
            States.Clear();
        }

        public IWindowPlatform Platform { get; }

        public IPlatformWindow Window { get; }

        public SDL_Window Handle { get; }

        public List<FrameTiming> Frames { get; } = [];

        public List<WindowState> States { get; } = [];

        public ApplicationInfo Application { get; }

        public TimeProvider TimeProvider { get; }

        public ManualTime Time => (ManualTime)TimeProvider;

        public TimeSpan Now => ApplicationInfo.GetTime(TimeProvider);

        public void Push(SDL_EventType type)
        {
            var e = default(SDL_Event);
            (e.window.type, e.window.windowID) = (type, SDL_GetWindowID(Handle));
            PlayedPlatform.Push(e);
        }

        public void Dispose()
        {
            Platform.Dispose();
            SDL_ResetHint(SDL_HINT_VIDEO_DRIVER);
        }

        public void StateChanged(WindowState state) => States.Add(state);

        public void FrameDue(in FrameTiming timing) => Frames.Add(timing);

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

        public void Input(in InputEvent input)
        {
        }

        public void TextInput(in TextInputEvent input)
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

    internal sealed class ManualTime : TimeProvider
    {
        private long _now = 1000;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _now;

        public void Advance(TimeSpan time) => _now += time.Ticks;
    }
}

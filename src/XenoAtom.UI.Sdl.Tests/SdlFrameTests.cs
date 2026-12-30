// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SDL3;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>When the platform of SDL tells that it is time for a frame, and what it tells of the state of a window.</summary>
[TestClass]
public sealed class SdlFrameTests
{
    private static readonly TimeSpan s_interval = TimeSpan.FromSeconds(1) / 60;

    [TestMethod]
    [DataRow(300, 200, 1.0, 300, 200, null, null)]
    [DataRow(300, 200, 0.8, 300, 200, 375, 250)]
    [DataRow(300, 200, 0.8, 375, 251, null, null)]
    [DataRow(240, 160, 1.0, 300, 200, 240, 160)]
    public void Window_KeepsItsSizeInUnits(double width, double height, double units, int pointsX, int pointsY, int? wantedX, int? wantedY)
        => Assert.AreEqual(wantedX is { } x ? (x, wantedY!.Value) : null, SdlWindow.FindSizeToKeep(new SizeF64(width, height), units, (pointsX, pointsY)));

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
        test.Push(SDL.EventType.WindowMinimized);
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
            SDL.EventType.WindowFocusGained, SDL.EventType.WindowFocusGained, SDL.EventType.WindowOccluded, SDL.EventType.WindowExposed,
            SDL.EventType.WindowMaximized, SDL.EventType.WindowMinimized, SDL.EventType.WindowFocusLost, SDL.EventType.WindowRestored,
            SDL.EventType.WindowEnterFullscreen, SDL.EventType.WindowLeaveFullscreen,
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
        Assert.AreEqual("Other", SDL.GetWindowTitle(test.Handle));
        SDL.GetWindowMinimumSize(test.Handle, out var width, out var height);
        Assert.AreEqual((50, 40), (width, height));
        SDL.GetWindowMaximumSize(test.Handle, out width, out height);
        Assert.AreEqual((500, 400), (width, height));
        Assert.AreEqual("com.example.test", test.Platform.Identity?.AppId);
        Assert.EndsWith("com.example.test", test.Platform.Identity!.SettingsFolder!);
        Assert.AreNotEqual(test.Platform.Identity.SettingsFolder, test.Platform.Identity.CacheFolder);
        Assert.IsTrue((test.Platform.Features & PlatformFeatures.SeveralWindows) != 0);
    }

    [TestMethod]
    public void RaisingBothLimitsAtOnce()
    {
        using var test = new Setup();
        var request = new WindowRequest("Test", new SizeF64(100, 100)) { MaxSize = new SizeF64(200, 200) };
        test.Window.Update(request);
        test.Window.Update(request with { MinSize = new SizeF64(300, 300), MaxSize = new SizeF64(400, 400) });
        SDL.GetWindowMinimumSize(test.Handle, out var width, out var height);
        Assert.AreEqual((300, 300), (width, height));
    }

    [TestMethod]
    public void RepeatedFrameRequestsAllocateNothing()
    {
        using var test = new Setup();
        test.Frames.EnsureCapacity(300);
        Run();
        var start = GC.GetAllocatedBytesForCurrentThread();
        var requests = Run();
        var total = GC.GetAllocatedBytesForCurrentThread() - start;
        var display = SDL.GetDisplayForWindow(test.Handle);
        start = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++) _ = SDL.GetCurrentDisplayMode(display);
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
            SDL.SetHint(SDL.Hints.VideoDriver, "dummy");
            (TimeProvider, Application) = (time, info);
            Platform = Desktop.Software;
            Platform.Start(this);
            Window = Platform.Create(request, this);
            Handle = SDL.GetWindows(out _)![0];
            Platform.Wait(false);
            Frames.Clear();
            States.Clear();
        }

        public IWindowPlatform Platform { get; }

        public IPlatformWindow Window { get; }

        public nint Handle { get; }

        public List<FrameTiming> Frames { get; } = [];

        public List<WindowState> States { get; } = [];

        public ApplicationInfo Application { get; }

        public TimeProvider TimeProvider { get; }

        public ManualTime Time => (ManualTime)TimeProvider;

        public TimeSpan Now => ApplicationInfo.GetTime(TimeProvider);

        public void Push(SDL.EventType type)
        {
            var e = default(SDL.Event);
            (e.Window.Type, e.Window.WindowID) = (type, SDL.GetWindowID(Handle));
            PlayedPlatform.Push(e);
        }

        public void Dispose()
        {
            Platform.Dispose();
            SDL.ResetHint(SDL.Hints.VideoDriver);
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

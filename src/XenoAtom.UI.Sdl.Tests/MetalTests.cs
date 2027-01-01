// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Pomme;
using XenoAtom.Drawing.Metal;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Metal;
using static Pomme.Metal;
using static Pomme.ObjCRuntime;
using static Pomme.QuartzCore;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>Frames of the GPU of a Mac in a layer that no window has. They are skipped on a computer that has no Metal, or an older one.</summary>
[TestClass]
[SupportedOSPlatform("macos26.0")]
public sealed partial class MetalTests
{
    [TestMethod]
    public void Frames_HaveThePixelsOfTheCpu()
    {
        using var graphics = CreateGraphics();
        using var window = new LayerWindow(graphics) { IsRead = true };
        window.Show();
        window.ShowsItsPicture("the first frame");
        Assert.IsFalse(window.Presenter.CanRest, "The first frame is drawn right into the image.");

        // Small changes go through the picture, and some images leave frames out.
        for (var i = 0; i < 12; i++)
        {
            window.Place = 1 + (i * 7);
            window.Show();
            window.ShowsItsPicture($"small change {i}");
            Assert.IsTrue(window.Presenter.CanRest);
            Assert.IsFalse(window.Presenter.LastChanges.IsEverything);
        }
    }

    [TestMethod]
    public void FramesInTurns_RightIntoTheImageAndThroughThePicture_HaveAllPixels()
    {
        using var graphics = CreateGraphics();
        using var window = new LayerWindow(graphics) { IsRead = true };
        window.Show();
        window.Place = 3;
        window.Show();
        Assert.IsTrue(window.Presenter.CanRest);

        // The picture is old after a frame that did not go into it, and has to get all that has changed since then.
        var random = new Random(27);
        for (var i = 0; i < 40; i++)
        {
            var large = random.Next(4);
            for (var j = 0; j < large; j++)
            {
                window.Background = Color.FromSrgb((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256));
                window.Show();
                window.ShowsItsPicture($"large change {i}, {j}");
            }

            for (var j = random.Next(3); j >= 0; j--)
            {
                window.Place = (window.Place + random.Next(1, 100)) % 180;
                window.Show();
                window.ShowsItsPicture($"small change {i}, {j}, after {large} large ones");
            }
        }
    }

    [TestMethod]
    public void AWindowThatRests_KeepsNoPicture_AndTheNextFrameIsComplete()
    {
        using var graphics = CreateGraphics();
        using var window = new LayerWindow(graphics) { IsRead = true };
        window.Show();
        window.Presenter.Rest();
        Assert.AreEqual(PresentResult.Shown, window.Present());
        Assert.AreEqual(1, window.Presenter.FrameCount, "The layer still has the frame, and there is no picture that it needs again.");
        window.Place = 10;
        window.Show();
        Assert.IsTrue(window.Presenter.CanRest);
        window.Presenter.Rest();
        Assert.IsFalse(window.Presenter.CanRest);
        for (var i = 1; i <= 3; i++)
        {
            window.Place += 10;
            window.Show();
            window.ShowsItsPicture($"frame {i} after the rest");
            Assert.AreEqual(i > 1, window.Presenter.CanRest);
        }
    }

    [TestMethod]
    public void OtherSize_IsACompleteFrame()
    {
        using var graphics = CreateGraphics();
        using var window = new LayerWindow(graphics) { IsRead = true };
        foreach (var (size, scale) in new[] { (new Size32(200, 100), 1.0), (new Size32(333, 171), 2.0), (new Size32(40, 200), 1.5), (new Size32(200, 100), 1.0) })
        {
            window.Metrics = new WindowMetrics(new SizeF64(size.Width / scale, size.Height / scale), size, scale);
            for (var i = 0; i < 3; i++)
            {
                window.Place = i * 3;
                window.Show();
                window.ShowsItsPicture($"{size} at {scale}, frame {i}");
            }
        }

        Assert.AreEqual(12, window.Presenter.FrameCount);
        var nothing = new WindowMetrics(new SizeF64(0, 0), new Size32(0, 0), 1);
        window.Metrics = nothing;
        Assert.AreEqual(PresentResult.Hidden, window.Present());
    }

    [TestMethod]
    [Timeout(60_000)]
    public void OtherScale_WhileAFrameWaits_ShowsTheNewPicture()
    {
        // The window moves to another display. It has as many pixels as before, so an image from before fits, and only its content is another one.
        using var graphics = CreateGraphics();
        using var window = new LayerWindow(graphics) { IsRead = true };
        window.Show();
        var kept = window.TakeAllImages();
        do
        {
            window.Place++;
        }
        while (window.Present() == PresentResult.Shown);
        var pixels = window.Metrics.Pixels;
        window.Metrics = new WindowMetrics(new SizeF64(pixels.Width / 2.0, pixels.Height / 2.0), pixels, 2);
        kept.ForEach(static image => objc_release(new ObjCObject(image)));
        window.Show();
        window.ShowsItsPicture("the frame with the other scale");
        Assert.IsTrue(window.Presenter.LastChanges.IsEverything);
    }

    [TestMethod]
    public void ImagesThatNobodyNeeds_LeaveNothingOfTheLayer()
    {
        // What an image says when it goes back stays on its thread without a pool, and keeps the layer there.
        using var graphics = CreateGraphics();
        using var window = new LayerWindow(graphics);
        GiveImagesBack(5);
        var before = CFGetRetainCount(window.Layer.Handle);
        GiveImagesBack(20);
        Assert.IsLessThan(before + 10, CFGetRetainCount(window.Layer.Handle));

        void GiveImagesBack(int count)
        {
            var start = Environment.TickCount64;
            while (count > 0)
            {
                // A motion of two frames. The image for the third one goes back after a moment, on the thread of the images. On a busy computer the frames can be too far apart for a
                // motion, or the image is gone before this thread looks. Then it takes another try.
                window.Place = (window.Place + 1) % 180;
                window.Show();
                window.Place++;
                window.Show();
                if (SpinWait.SpinUntil(() => window.Presenter.HasImage, TimeSpan.FromMilliseconds(200)))
                {
                    Assert.IsTrue(SpinWait.SpinUntil(() => !window.Presenter.HasImage, TimeSpan.FromSeconds(20)));
                    count--;
                }

                Assert.IsLessThan(60_000, Environment.TickCount64 - start, "The images come and go.");
            }
        }
    }

    [LibraryImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")]
    private static partial nint CFGetRetainCount(nint value);

    [TestMethod]
    public void Resizing_ShowsEachSizeInItsTransaction()
    {
        using var graphics = CreateGraphics();
        using var window = new LayerWindow(graphics) { IsRead = true };
        window.Presenter.Patience = TimeSpan.FromSeconds(1);
        for (var i = 0; i < 10; i++)
        {
            window.Metrics = new WindowMetrics(new SizeF64(200 + i, 100 + i), new Size32(200 + i, 100 + i), 1);
            Assert.AreEqual(PresentResult.Shown, window.Present());
            window.ShowsItsPicture($"size {i}");
        }

        // The next image would have the size of now, and the drag goes on.
        Assert.IsFalse(SpinWait.SpinUntil(() => window.Presenter.HasImage, 40));

        window.Presenter.Patience = TimeSpan.Zero;
        window.Place = 9;
        window.Show();
        window.ShowsItsPicture("the frame after the drag");
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => window.Presenter.Patience = TimeSpan.FromTicks(-1));
    }

    [TestMethod]
    public void TransparentWindow_HasTheColorsThatTheWindowServerMixes()
    {
        using var graphics = CreateGraphics();
        using var window = new LayerWindow(graphics, isTransparent: true) { IsRead = true, Background = Colors.Transparent, Fill = Color.FromSrgb(0xC0, 0x80, 0x40, 0x80) };
        for (var i = 0; i < 3; i++)
        {
            window.Place = i * 40;
            window.Show();
            AssertPixel(0x20, 0x40, 0x60, 0x80, window.GetPixel(window.Place + 10, 60));
            AssertPixel(0, 0, 0, 0, window.GetPixel(window.Place + 60, 95));
        }

        Assert.IsTrue(window.Presenter.IsTransparent);

        static void AssertPixel(int blue, int green, int red, int alpha, ReadOnlySpan<byte> actual)
            => Assert.IsTrue(Math.Abs(blue - actual[0]) <= 1 && Math.Abs(green - actual[1]) <= 1 && Math.Abs(red - actual[2]) <= 1 && Math.Abs(alpha - actual[3]) <= 1, $"{Convert.ToHexString(actual)}");
    }

    [TestMethod]
    public void SameFrame_IsPresentedOnlyWhenSomebodyWantsToKnow()
    {
        using var graphics = CreateGraphics();
        using var window = new LayerWindow(graphics);
        window.Show();
        Assert.AreEqual(PresentResult.Shown, window.Present());
        Assert.AreEqual(1, window.Presenter.FrameCount);
        window.Show(wantsShown: true);
        Assert.AreEqual(2, window.Presenter.FrameCount);
        Assert.AreEqual(PixelArea.Empty, window.Presenter.LastChanges);
        window.Presenter.Invalidate();
        window.Show();
        Assert.AreEqual(3, window.Presenter.FrameCount);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void NoFreeImage_AnswersLater_AndTellsWhenThereIsOne()
    {
        using var graphics = CreateGraphics();
        using var window = new LayerWindow(graphics) { IsRead = true };
        using var ready = new SemaphoreSlim(0);
        window.Presenter.ImageReady = () => ready.Release();
        window.Show();

        // Somebody keeps all images. With fewer of them the layer gives one more.
        var kept = window.TakeAllImages();
        window.Place = 30;
        var watch = Stopwatch.StartNew();
        while (window.Present() == PresentResult.Shown)
        {
            window.Place++;
        }

        Assert.IsLessThan(.5, watch.Elapsed.TotalSeconds, "The layer waits a second.");
        var frames = window.Presenter.FrameCount;
        Assert.AreEqual(PresentResult.Later, window.Present());
        Assert.AreEqual(frames, window.Presenter.FrameCount);
        kept.ForEach(static image => objc_release(new ObjCObject(image)));
        Assert.IsTrue(SpinWait.SpinUntil(() => window.Present() == PresentResult.Shown || ready.Wait(0), TimeSpan.FromSeconds(30)));
        window.Show();
        window.ShowsItsPicture("the frame that has waited");
    }

    [TestMethod]
    public void LostDevice_IsReplacedForAllWindows()
    {
        using var graphics = CreateGraphics();
        using var first = new LayerWindow(graphics) { IsRead = true };
        using var second = new LayerWindow(graphics) { IsRead = true };
        var restarts = 0;
        graphics.Restarted += () => restarts++;
        first.Show();
        second.Show();
        for (var i = 1; i <= 2; i++)
        {
            var renderer = graphics.CurrentRenderer;
            first.Error = new MetalDeviceLostException("Played");
            first.Place += 20;
            Assert.AreEqual(PresentResult.Again, first.PresentWithImage());
            Assert.AreEqual(i, restarts);
            first.Error = null;
            first.Show();
            first.ShowsItsPicture("the frame on the next device");
            Assert.AreNotSame(renderer, graphics.CurrentRenderer);

            // It has the same frame as before, and all its pixels are gone.
            second.Show();
            Assert.AreEqual(1 + i, second.Presenter.FrameCount);
            second.ShowsItsPicture("the other window");

            // Only then it is not the same loss.
            for (var frame = 0; frame < 4; frame++)
            {
                first.Place++;
                first.Show();
            }
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    public void FramesOfALostDevice_AreNotWaitedFor()
    {
        using var graphics = CreateGraphics();
        using var window = new LayerWindow(graphics);
        var signal = graphics.Device.NewSharedEvent();
        window.Presenter.Showing = (commands, _) => commands.EncodeWaitForEventValue(signal.AsMTLEventProtocol, 1);
        try
        {
            window.Show();
            window.Place = 20;
            window.Show();
            Assert.AreEqual(2, window.Presenter.WaitingFrames);
            window.Presenter.Showing = (_, _) => throw new MetalDeviceLostException("Played");
            window.Place = 40;
            Assert.AreEqual(PresentResult.Again, window.PresentWithImage());
            Assert.AreEqual(0, window.Presenter.WaitingFrames);
        }
        finally
        {
            window.Presenter.Showing = null;
            signal.SetSignaledValue(1);
            objc_release(signal);
        }
    }

    [TestMethod]
    public void DeviceThatIsLostTwice_IsAnError()
    {
        using var graphics = CreateGraphics();
        using var window = new LayerWindow(graphics) { Error = new MetalDeviceLostException("Played") };
        Assert.AreEqual(PresentResult.Again, window.PresentWithImage());
        Assert.ThrowsExactly<MetalDeviceLostException>(() => window.PresentWithImage());

        // Somebody tries it later, and the GPU works again.
        window.Error = null;
        window.Show();
    }

    [TestMethod]
    public void QueueOfSomebodyElse_IsNotReplaced()
    {
        using var owner = CreateGraphics();
        using var graphics = new MetalGraphics(owner.CommandQueue);
        using var window = new LayerWindow(graphics) { Error = new MetalDeviceLostException("Played") };
        Assert.ThrowsExactly<MetalDeviceLostException>(() => window.PresentWithImage());
        Assert.ThrowsExactly<ArgumentNullException>(() => new MetalGraphics(default));
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(1)]
    [DataRow(2)]
    public void AFrameThatTheGpuCannotDraw_IsDrawnAgainAsAWhole(int failing)
    {
        using var graphics = CreateGraphics();
        using var pass = new FailingPass(graphics.Device);
        using var window = new LayerWindow(graphics) { IsRead = true };
        window.Show();
        window.WaitForGpu();

        // The GPU has two frames when it tells that one of them has failed.
        using var failed = new ManualResetEventSlim();
        graphics.FrameFailed += failed.Set;
        var signal = graphics.Device.NewSharedEvent();
        window.Waited = signal.AsMTLEventProtocol;
        for (var i = 1; i <= 2; i++)
        {
            window.Failing = i == failing ? pass : null;
            window.Place = i * 20;
            window.Show();
        }

        (window.Failing, window.Waited) = (null, default);
        Assert.IsFalse(failed.IsSet);
        signal.SetSignaledValue(1);
        objc_release(signal);
        Assert.IsTrue(failed.Wait(TimeSpan.FromSeconds(20)), "A window at rest would keep the old picture.");
        Assert.AreEqual(1, graphics.CurrentRenderer!.FailureCount, "The renderer hears of it first, and then draws its tiles again.");
        window.Show();
        Assert.AreEqual(4, window.Presenter.FrameCount, "The picture is the same, but nobody knows what the window has.");
        window.ShowsItsPicture("the frame again");
        window.Show();
        Assert.AreEqual(4, window.Presenter.FrameCount);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AGpuThatDrawsNoFrame_IsReplaced()
    {
        using var graphics = CreateGraphics();
        using var pass = new FailingPass(graphics.Device);
        using var window = new LayerWindow(graphics) { IsRead = true, Failing = pass };
        var restarts = 0;
        graphics.Restarted += () =>
        {
            restarts++;
            window.Failing = null;
        };
        for (var i = 0; restarts == 0; i++)
        {
            Assert.IsLessThan(200, i);
            window.Place = i % 100;
            window.PresentWithImage();
            window.WaitForGpu(mayFail: true);
        }

        for (var i = 0; i < 10; i++)
        {
            window.Place = i;
            window.Show();
            window.ShowsItsPicture($"frame {i} of the new device");
        }

        Assert.AreEqual(1, restarts);
        Assert.AreEqual(0, graphics.CurrentRenderer!.FailureCount);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AGpuThatDrawsNothingTwice_IsAnError()
    {
        using var graphics = CreateGraphics();
        using var pass = new FailingPass(graphics.Device);
        using var window = new LayerWindow(graphics) { Failing = pass };
        var restarts = 0;
        graphics.Restarted += () => restarts++;
        Assert.ThrowsExactly<MetalDeviceLostException>(() =>
        {
            for (var i = 0; i < 200; i++)
            {
                window.Place = i % 100;
                window.PresentWithImage();
                window.WaitForGpu(mayFail: true);
            }
        });
        Assert.AreEqual(2, restarts);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AFailureNowAndThen_LeavesTheGpuToAllWindows()
    {
        using var graphics = CreateGraphics();
        using var pass = new FailingPass(graphics.Device);
        using var first = new LayerWindow(graphics);
        using var second = new LayerWindow(graphics);
        graphics.Restarted += () => Assert.Fail("The GPU draws nearly all frames.");
        for (var failure = 0; failure < 3; failure++)
        {
            first.Failing = pass;
            first.Place++;
            first.Show();
            first.WaitForGpu(mayFail: true);
            first.Failing = null;
            for (var frame = 0; frame < 8; frame++)
            {
                first.Place++;
                first.Show();
                first.WaitForGpu();
            }

            // This window has few frames, and hears of a failure in nearly each one.
            second.Place++;
            second.Show();
            second.WaitForGpu();
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    public void WindowsThatCloseAfterAFrame_DoNotHideABrokenGpu()
    {
        using var graphics = CreateGraphics();
        using var pass = new FailingPass(graphics.Device);
        var restarts = 0;
        graphics.Restarted += () => restarts++;
        for (var i = 0; i < 10 && restarts == 0; i++)
        {
            using var window = new LayerWindow(graphics) { Failing = pass };
            window.PresentWithImage();
            window.WaitForGpu(mayFail: true);
        }

        Assert.AreEqual(1, restarts);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AWindowWithoutAnImage_DoesNotWaitForABrokenGpu()
    {
        using var graphics = CreateGraphics();
        using var pass = new FailingPass(graphics.Device);
        using var window = new LayerWindow(graphics);
        window.Show();
        window.WaitForGpu();
        using (var other = new LayerWindow(graphics) { Failing = pass })
        {
            for (var i = 0; !graphics.Frames.IsBroken; i++)
            {
                Assert.IsLessThan(200, i);
                other.Place = i % 100;
                Assert.AreEqual(PresentResult.Shown, other.PresentWithImage());
                other.WaitForGpu(mayFail: true);
            }
        }

        var images = window.TakeAllImages();
        Assert.AreEqual(PresentResult.Again, window.Present());
        foreach (var image in images)
        {
            objc_release(new ObjCObject(image));
        }
    }

    [TestMethod]
    public void FramesInARow_TellWhenTheGpuIsBroken()
    {
        RequireMetal();
        var failures = 0;
        using var frames = new GpuFrames(_ => failures++);
        for (var i = 0; i < 3; i++)
        {
            frames.OnGiven();
        }

        // The two that the GPU has at the first failure fail for the same reason.
        frames.OnCompleted(hasFailed: true);
        frames.OnCompleted(hasFailed: true);
        frames.OnCompleted(hasFailed: true);
        for (var i = 1; i < GpuFrames.MaxFailures; i++)
        {
            Give(hasFailed: true);
        }

        Assert.AreEqual((false, false, 6), (frames.IsBroken, frames.HasDrawn, frames.FailureCount));
        Give(hasFailed: false);
        Assert.IsTrue(frames.HasDrawn);
        for (var i = 0; i < GpuFrames.MaxFailures; i++)
        {
            Give(hasFailed: true);
        }

        Assert.IsFalse(frames.IsBroken, "One frame was drawn between.");
        Give(hasFailed: true);
        Assert.IsTrue(frames.IsBroken);
        Assert.AreEqual(11, failures);

        void Give(bool hasFailed)
        {
            frames.OnGiven();
            frames.OnCompleted(hasFailed);
        }
    }

    [TestMethod]
    public void ALayerThatSomebodyHasUsed_GetsItsSettings()
    {
        using var graphics = CreateGraphics();
        using var window = new LayerWindow(graphics);
        window.Layer.SetPresentsWithTransaction(true);
        window.Layer.SetAllowsNextDrawableTimeout(false);
        window.Layer.SetDisplaySyncEnabled(false);
        window.Layer.SetMaximumDrawableCount(2);
        window.Show();
        Assert.IsFalse(window.Layer.PresentsWithTransaction());
        Assert.IsTrue(window.Layer.AllowsNextDrawableTimeout(), "Without it, the thread for the images could wait without an end.");
        Assert.IsTrue(window.Layer.DisplaySyncEnabled());
        Assert.AreEqual(3, (int)window.Layer.MaximumDrawableCount());
    }

    [TestMethod]
    public void AMacWithoutSuchAGpu_LeavesNothingToDispose()
    {
        CreateGraphics().Dispose();
        foreach (var error in new Exception[] { new PlatformNotSupportedException("Played"), new MetalException("Played") })
        {
            var surfaces = new MetalSurfaces(() => throw error);
            surfaces.Start(null);
            surfaces.Dispose();
        }
    }

    [TestMethod]
    public void ErrorInAFrame_LeavesACompleteNextOne()
    {
        using var graphics = CreateGraphics();
        using var window = new LayerWindow(graphics) { IsRead = true };
        window.Show();
        window.Error = new InvalidOperationException("Played");
        window.Place = 10;
        Assert.ThrowsExactly<InvalidOperationException>(() => window.PresentWithImage());
        window.Error = null;
        window.Show();
        window.ShowsItsPicture("the frame after the error");
    }

    [TestMethod]
    public void Frames_AllocateNothing()
    {
        using var graphics = CreateGraphics();
        graphics.Prepare();
        using var window = new LayerWindow(graphics);
        var frames = window.Presenter.FrameCount;
        Run(200);
        Assert.AreEqual(200, window.Presenter.FrameCount - frames, "Each frame is another one.");
        AssertNothing();

        // With all pixels, right into the image.
        window.IsBackgroundMoving = true;
        AssertNothing();

        // On a busy computer more frames than before can be on their way to the GPU, and a list grows once for them.
        void AssertNothing()
        {
            var bytes = new List<long>();
            while (bytes.Count < 6 && !bytes.Contains(0))
            {
                bytes.Add(Run(100));
            }

            Assert.Contains(0, bytes, $"100 frames have allocated {string.Join(", ", bytes)} bytes.");
        }

        long Run(int count)
        {
            var bytes = 0L;
            for (var i = 0; i < count; i++)
            {
                window.Place = i % 2 * 20;
                bytes += window.Show();
            }

            return bytes;
        }
    }

    [TestMethod]
    public void Meter_TellsWhatAFrameHasDrawn_AndItsTime()
    {
        using var graphics = CreateGraphics();
        using var window = new LayerWindow(graphics);
        window.Show();
        var meter = window.Presenter.Meter;
        Assert.IsNull(meter.LastFrame);
        meter.IsOn = true;
        window.Place = 10;
        window.Show();
        var firstId = window.FrameId;
        var frame = meter.LastFrame!.Value;
        Assert.AreEqual(window.Metrics.Pixels, frame.TargetSize);
        Assert.AreEqual(window.Presenter.LastChanges, meter.LastChanges);
        Assert.IsGreaterThan(0, frame.DrawCalls);
        window.Place = 12;
        window.Show();
        Assert.IsLessThan((long)window.Metrics.Pixels.Width * window.Metrics.Pixels.Height, meter.LastFrame!.Value.DrawnPixels, "Only the changes are drawn.");
        var times = new List<FrameGpuTime>();
        var buffer = new FrameGpuTime[4];
        Assert.IsTrue(SpinWait.SpinUntil(() =>
        {
            times.AddRange(buffer.AsSpan(0, meter.ReadGpuTimes(buffer)));
            return times.Count == 2;
        }, TimeSpan.FromSeconds(20)));
        CollectionAssert.AreEqual(new[] { firstId, window.FrameId }, times.Select(static time => time.FrameId).ToArray());
        Assert.IsTrue(times.All(static time => time.Time > TimeSpan.Zero && time.Time < TimeSpan.FromSeconds(1)));
        Assert.IsFalse(meter.AwaitsGpuTimes);
    }

    [TestMethod]
    public void ShownFrames_ComeOnceWithTheirIds()
    {
        CreateGraphics().Dispose();
        using var shown = new ShownFrames();
        Assert.IsFalse(shown.TryRead(out _, out _, out _));
        for (var i = 1; i <= 3; i++)
        {
            shown.Add((nuint)(100 + i), i, 10 * i);
        }

        // The system has left the second one out, and tells of the first one too late. One is of somebody else.
        shown.OnShown(103, 3);
        shown.OnShown(102, 0);
        shown.OnShown(99, 4);
        shown.OnShown(101, 2);
        shown.OnShown(101, 5);
        Assert.IsTrue(shown.TryRead(out var frame, out var id, out var timestamp));
        Assert.AreEqual((3, 30, 3 * Stopwatch.Frequency), (frame, id, timestamp));
        Assert.IsFalse(shown.TryRead(out _, out _, out _), "The first one is older than what was told already.");
        Assert.AreEqual(0, shown.Waiting);

        // Nobody reads for a long time: the last ones are there, and nothing grows.
        for (var i = 1; i <= 100; i++)
        {
            shown.Add((nuint)(200 + i), i, i);
            shown.OnShown((nuint)(200 + i), i);
        }

        Assert.IsTrue(shown.TryRead(out frame, out _, out _));
        Assert.AreEqual(85, frame);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AWindowThatClosesWithFramesOnTheirWay_LeavesNothingBehind()
    {
        using var graphics = CreateGraphics();
        for (var i = 0; i < 40; i++)
        {
            var window = new LayerWindow(graphics);
            for (var frame = 0; frame <= i % 4; frame++)
            {
                window.Place = frame * 5;
                window.Present();
            }

            window.Dispose();
            window.Presenter.Dispose();
            Assert.ThrowsExactly<ObjectDisposedException>(() => window.Present());
            Assert.ThrowsExactly<ObjectDisposedException>(() => window.Presenter.TryReadShown(out _, out _, out _));
        }

        // Metal still calls the handlers of these frames on its own threads.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        using var last = new LayerWindow(graphics) { IsRead = true };
        last.Show();
        last.ShowsItsPicture("the last window");
    }

    [TestMethod]
    public void Arguments_AreChecked()
    {
        using var graphics = CreateGraphics();
        Assert.ThrowsExactly<ArgumentNullException>(() => new MetalPresenter(graphics, default));
        Assert.ThrowsExactly<ArgumentNullException>(() => new MetalPresenter(null!, default));
        Assert.IsFalse(string.IsNullOrEmpty(graphics.Name));
        graphics.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => graphics.Prepare());
        Assert.ThrowsExactly<ObjectDisposedException>(() => _ = graphics.Device);
    }

    private static void RequireMetal()
    {
        if (!MetalGraphics.IsSupported)
        {
            Assert.Inconclusive("Only a Mac with Apple silicon and macOS 26 has what XenoAtom.UI.Metal needs.");
        }
    }

    private static MetalGraphics CreateGraphics()
    {
        RequireMetal();
        try
        {
            return new MetalGraphics();
        }
        catch (MetalException exception)
        {
            Assert.Inconclusive($"No GPU: {exception.Message}");
            throw;
        }
    }

    /// <summary>A layer that nobody sees, with a rectangle that moves over some others.</summary>
    private sealed class LayerWindow : IDisposable
    {
        private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(20);

        private readonly MetalGraphics _graphics;
        private readonly CAMetalLayer _layer = CAMetalLayer.New();
        private readonly PictureRecorder _picture = new();
        private MTLBufferProtocol _pixels;
        private MTLCommandBufferProtocol _commands;
        private int _backgrounds;

        public LayerWindow(MetalGraphics graphics, bool isTransparent = false)
        {
            _graphics = graphics;
            Presenter = new MetalPresenter(graphics, _layer, isTransparent) { Showing = OnShowing };
        }

        public MetalPresenter Presenter { get; }

        public CAMetalLayer Layer => _layer;

        public WindowMetrics Metrics { get; set; } = new(new SizeF64(200, 100), new Size32(200, 100), 1);

        /// <summary>Gets or sets where the rectangle is.</summary>
        public int Place { get; set; }

        public Color Background { get; set; } = Color.Parse("#f0f0f0");

        public bool IsBackgroundMoving { get; set; }

        public Color Fill { get; set; } = Color.Parse("#3060c0");

        /// <summary>Gets or sets what happens when the next frame is given to the GPU.</summary>
        public Exception? Error { get; set; }

        /// <summary>Gets or sets what the GPU cannot do in each frame.</summary>
        public FailingPass? Failing { get; set; }

        /// <summary>Gets or sets what the GPU waits for before each frame.</summary>
        public MTLEventProtocol Waited { get; set; }

        /// <summary>Gets or sets whether each frame is copied, so that a test can read it.</summary>
        public bool IsRead { get; set; }

        public long FrameId { get; private set; }

        public PresentResult Present(bool wantsShown = false)
        {
            _picture.Clear();
            _picture.FillRoundedRect(new RoundedRectF64(RectF64.FromSize(Place, 50, 20, 20), 4), Fill);
            _picture.FillRect(new RectF64(4, 4, 30, 12), Color.Parse("#c03020"));
            var background = IsBackgroundMoving && ++_backgrounds % 2 == 0 ? Colors.Black : Background;
            return Presenter.Present(new WindowFrame { Picture = _picture, Metrics = Metrics, FrameId = ++FrameId, WantsShown = wantsShown, Background = background }, Metrics);
        }

        /// <summary>Presents a frame until there is an image for it.</summary>
        /// <returns>The managed bytes of all calls.</returns>
        public long Show(bool wantsShown = false)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            var result = PresentWithImage(wantsShown);
            var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(PresentResult.Shown, result);
            return bytes;
        }

        /// <summary>Presents a frame, again and again while no image is free.</summary>
        public PresentResult PresentWithImage(bool wantsShown = false)
        {
            var start = Stopwatch.GetTimestamp();
            PresentResult result;
            while ((result = Present(wantsShown)) == PresentResult.Later)
            {
                if (Stopwatch.GetElapsedTime(start) > s_patience)
                {
                    Assert.Fail("No image gets free.");
                }

                Thread.Yield();
            }

            return result;
        }

        /// <summary>Takes images from the layer until it has no more.</summary>
        public List<nint> TakeAllImages()
        {
            using var pool = new AutoreleasePool();
            var images = new List<nint>();
            while (images.Count < 3 && _layer.NextDrawable() is { IsNull: false } image)
            {
                objc_retain(image);
                images.Add(image.Handle);
            }

            return images;
        }

        public void WaitForGpu(bool mayFail = false)
        {
            if (_commands.Handle != 0)
            {
                _commands.WaitUntilCompleted();
                if (!mayFail)
                {
                    Assert.AreEqual(MTLCommandBufferStatus.MTLCommandBufferStatusCompleted, _commands.Status());
                }
            }
        }

        public ReadOnlySpan<byte> GetPixel(int x, int y) => GetPixels().Slice(((y * Metrics.Pixels.Width) + x) * 4, 4);

        /// <summary>Compares the image of the last frame with the picture as the CPU draws it.</summary>
        public void ShowsItsPicture(string what)
        {
            var size = Metrics.Pixels;
            var expected = new byte[size.Width * size.Height * 4];
            new BitmapRenderer().Render(new BitmapSpan(size, BitmapFormat.Bgra8Srgb, BitmapAlpha.Opaque, expected), _picture, new RenderOptions { Background = Background, Transform = Matrix3x2F64.CreateScale(Metrics.Scale) });
            var actual = GetPixels();
            for (var i = 0; i < expected.Length; i++)
            {
                // The GPU rounds in another way.
                if (Math.Abs(expected[i] - actual[i]) > 4)
                {
                    Assert.Fail($"The image has something else than {what} at {i / 4 % size.Width}, {i / 4 / size.Width}: {actual[i]}, and not {expected[i]}.");
                }
            }
        }

        public void Dispose()
        {
            Presenter.Dispose();
            Release(ref _pixels, default);
            Keep(default);
            objc_release(_layer);
        }

        private unsafe ReadOnlySpan<byte> GetPixels()
        {
            WaitForGpu();
            return new ReadOnlySpan<byte>((void*)_pixels.Contents(), Metrics.Pixels.Width * Metrics.Pixels.Height * 4);
        }

        private void OnShowing(MTLCommandBufferProtocol commands, MTLTextureProtocol image)
        {
            if (Error is not null)
            {
                throw Error;
            }

            Keep(commands);
            if (Waited.Handle != 0)
            {
                commands.EncodeWaitForEventValue(Waited, 1);
            }

            Failing?.Record(commands);
            if (IsRead)
            {
                var (width, height) = (image.Width(), image.Height());
                Assert.AreEqual(((nuint)Metrics.Pixels.Width, (nuint)Metrics.Pixels.Height), (width, height));
                Release(ref _pixels, _graphics.Device.NewBufferWithLengthOptions(width * height * 4, 0));
                var copy = commands.BlitCommandEncoder();
                copy.CopyFromTextureSourceSliceSourceLevelSourceOriginSourceSizeToBufferDestinationOffsetDestinationBytesPerRowDestinationBytesPerImage(
                    image, 0, 0, default, new MTLSize { width = width, height = height, depth = 1 }, _pixels, 0, width * 4, width * height * 4);
                copy.AsMTLCommandEncoderProtocol.EndEncoding();
            }
        }

        private void Keep(MTLCommandBufferProtocol commands)
        {
            var last = _commands;
            _commands = commands;
            if (commands.Handle != 0)
            {
                objc_retain(commands);
            }

            if (last.Handle != 0)
            {
                objc_release(last);
            }
        }

        private static void Release(ref MTLBufferProtocol buffer, MTLBufferProtocol next)
        {
            var last = buffer;
            buffer = next;
            if (last.Handle != 0)
            {
                objc_release(last);
            }
        }
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.Graphics;
using XenoAtom.UI.Vulkan;

namespace XenoAtom.UI.Sdl.Tests;

[TestClass]
public sealed class DisplayWatchTests
{
    // Only a failure waits so long.
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(30);

    [TestMethod]
    public void Frames_ComeInTheirOrder_WhenTheDisplayHasShownThem()
    {
        using var driver = new Driver();
        using var watch = new DisplayWatch(driver.Wait);
        var start = Stopwatch.GetTimestamp();
        watch.Add(null!, 11, 1, 501);
        watch.Add(null!, 12, 2, 502);
        driver.WaitsFor(11);
        Assert.IsFalse(watch.TryRead(out _, out _, out _));
        driver.Answer(true);
        driver.WaitsFor(12);
        Assert.IsTrue(watch.TryRead(out var frame, out var frameId, out var timestamp));
        Assert.AreEqual(1, frame);
        Assert.AreEqual(501, frameId);
        Assert.IsTrue(timestamp >= start && timestamp <= Stopwatch.GetTimestamp());
        Assert.IsFalse(watch.TryRead(out _, out _, out _));
        driver.Answer(true);
        Assert.AreEqual(2, Read(watch));
    }

    [TestMethod]
    public void FrameThatNobodySees_HasNoTime()
    {
        using var driver = new Driver();
        using var watch = new DisplayWatch(driver.Wait);
        watch.Add(null!, 1, 1, 0);
        watch.Add(null!, 2, 2, 0);
        watch.Add(null!, 3, 3, 0);
        driver.WaitsFor(1);
        driver.Answer(false);
        driver.WaitsFor(2);
        driver.Error = new GraphicsDeviceLostException();
        driver.Answer(true);
        driver.WaitsFor(3);
        driver.Answer(true);
        Assert.AreEqual(3, Read(watch));
    }

    [TestMethod]
    public void NewImages_EndTheWaitWithoutATime()
    {
        using var driver = new Driver();
        using var watch = new DisplayWatch(driver.Wait);
        watch.Add(null!, 1, 1, 0);
        watch.Add(null!, 2, 2, 0);
        driver.WaitsFor(1);
        watch.Forget();

        // Graphics answers so for a frame whose images are gone.
        driver.Answer(true);
        watch.Add(null!, 3, 3, 0);
        driver.WaitsFor(3);
        driver.Answer(true);
        Assert.AreEqual(3, Read(watch));
    }

    [TestMethod]
    public void DriverThatHangs_StopsNobodyElse()
    {
        using var driver = new Driver();
        var watch = new DisplayWatch(driver.Wait);
        watch.Add(null!, 1, 1, 0);
        driver.WaitsFor(1);
        for (var i = 2; i < 100; i++)
        {
            watch.Add(null!, (ulong)i, i, 0);
        }

        Assert.IsFalse(watch.TryRead(out _, out _, out _));
        watch.Forget();
        watch.Dispose();
        watch.Dispose();
        watch.Add(null!, 100, 100, 0);
        driver.Answer(true);
    }

    [TestMethod]
    [DoNotParallelize]
    public void Frames_AllocateNothing()
    {
        using var watch = new DisplayWatch(static (_, _) => true);
        for (var i = 0; i < 10; i++)
        {
            watch.Add(null!, 1, i, 0);
            Read(watch);
        }

        // The first time that a thread has to wait for a lock, .NET makes an event of 56 bytes, which the lock keeps. It can happen in the first run, and never in both.
        if (Run() != 0)
        {
            Assert.AreEqual(0, Run());
        }

        long Run()
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 100; i++)
            {
                watch.Add(null!, 1, i, 0);
                while (!watch.TryRead(out _, out _, out _))
                {
                    Thread.Yield();
                }
            }

            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
    }

    private static long Read(DisplayWatch watch)
    {
        long frame = 0;
        Assert.IsTrue(SpinWait.SpinUntil(() => watch.TryRead(out frame, out _, out _), s_patience));
        return frame;
    }

    /// <summary>A driver whose waits end when the test says so.</summary>
    private sealed class Driver : IDisposable
    {
        private readonly SemaphoreSlim _asked = new(0);
        private readonly SemaphoreSlim _answered = new(0);
        private ulong _present;
        private bool _answer;

        public Exception? Error { get; set; }

        public bool Wait(Swapchain swapchain, ulong present)
        {
            _present = present;
            _asked.Release();
            _answered.Wait(s_patience);
            var error = Error;
            Error = null;
            return error is null ? _answer : throw error;
        }

        public void WaitsFor(ulong present)
        {
            Assert.IsTrue(_asked.Wait(s_patience));
            Assert.AreEqual(present, _present);
        }

        public void Answer(bool answer)
        {
            _answer = answer;
            _answered.Release();
        }

        public void Dispose()
        {
            // What still waits ends with the test.
            _answered.Release(1000);
        }
    }
}

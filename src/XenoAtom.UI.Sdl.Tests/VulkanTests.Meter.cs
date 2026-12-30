// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.Graphics;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Vulkan;

namespace XenoAtom.UI.Sdl.Tests;

public sealed partial class VulkanTests
{
    [TestMethod]
    public void Meter_TellsWhatAFrameHasDrawn()
    {
        using var graphics = CreateGraphics();
        using var window = new FakeWindow(graphics);
        window.Present();
        var meter = window.Meter;
        Assert.IsNull(meter.LastFrame);
        meter.IsOn = true;
        window.Color = Color.Parse("#ff0000");
        window.Present();
        var frame = meter.LastFrame!.Value;
        Assert.AreEqual(new Size32(16, 16), frame.TargetSize);
        Assert.IsTrue(frame.DrawnPixels is >= 64 and < 256, $"{frame.DrawnPixels}");
        Assert.AreEqual(frame.Area, meter.LastChanges, "The only image has the frame before.");
        Assert.IsGreaterThan(0, frame.DrawCalls);

        window.Present();
        Assert.IsNull(meter.LastFrame, "It is the same frame again.");
        meter.IsOn = false;
        window.Color = Color.Parse("#00ff00");
        window.Present();
        Assert.IsNull(meter.LastFrame);
        Assert.IsFalse(meter.AwaitsGpuTimes);
    }

    [TestMethod]
    public void TimesOfTheGpu_GoToTheWindowOfTheirFrame()
    {
        using var graphics = CreateGraphics();
        RequireGpuTimes(graphics);
        using var first = new FakeWindow(graphics);
        using var second = new FakeWindow(graphics);
        first.Meter.IsOn = second.Meter.IsOn = true;
        first.Present();
        second.Present();
        second.Color = Color.Parse("#ff0000");
        second.Present();
        Assert.IsTrue(first.Meter.AwaitsGpuTimes);

        // Who asks first gets only its own ones.
        CollectionAssert.AreEqual(new long[] { 1, 2 }, ReadAll(second.Meter, 2).Select(static time => time.FrameId).ToArray());
        CollectionAssert.AreEqual(new long[] { 1 }, ReadAll(first.Meter, 1).Select(static time => time.FrameId).ToArray());
        Assert.IsFalse(first.Meter.AwaitsGpuTimes);
        Assert.IsFalse(second.Meter.AwaitsGpuTimes);

        // One of them goes, and the other one still measures.
        first.Meter.IsOn = false;
        second.Color = Color.Parse("#00ff00");
        second.Present();
        Assert.IsTrue(ReadAll(second.Meter, 1)[0] is { FrameId: 3, Time.Ticks: >= 0 });
    }

    [TestMethod]
    public void WindowsAtRest_TakeAllRoomForTimes_AndNothingGrows()
    {
        // The renderer keeps the room of a frame until its window draws the next one.
        using var graphics = CreateGraphics();
        RequireGpuTimes(graphics);
        var resting = Enumerable.Range(0, 16).Select(_ => new FakeWindow(graphics)).ToList();
        foreach (var window in resting)
        {
            window.Meter.IsOn = true;
            window.Present();
        }

        using var busy = new FakeWindow(graphics);
        busy.Meter.IsOn = true;
        for (var i = 0; i < 100; i++)
        {
            busy.Color = Color.Parse(i % 2 == 0 ? "#ff0000" : "#00ff00");
            busy.Present();
        }

        Assert.AreEqual(64, graphics.Meter.PendingCount);
        resting.ForEach(static window => window.Dispose());
    }

    [TestMethod]
    public void Meter_GoesOnAfterALostDevice()
    {
        using var graphics = CreateGraphics();
        using var window = new FakeWindow(graphics);
        window.Meter.IsOn = true;
        window.Present();
        window.Swapchain.PresentError = new GraphicsDeviceLostException();
        window.Color = Color.Parse("#ff0000");
        Assert.AreEqual(PresentResult.Again, window.Present());
        Assert.AreEqual(0, window.Meter.ReadGpuTimes(new FrameGpuTime[4]));
        Assert.IsFalse(window.Meter.AwaitsGpuTimes, "The frames of the old device are gone.");
        Assert.AreEqual(PresentResult.Shown, window.Present());
        Assert.AreEqual(256, window.Meter.LastFrame!.Value.DrawnPixels);
        if (window.Meter.AwaitsGpuTimes)
        {
            Assert.AreEqual(window.FrameId, ReadAll(window.Meter, 1)[0].FrameId);
        }
    }

    [TestMethod]
    public void MeasuredFrames_AllocateNothing()
    {
        using var graphics = CreateGraphics();
        graphics.Prepare();
        using var window = new FakeWindow(graphics);
        window.Meter.IsOn = true;
        Color[] colors = [Color.Parse("#ff0000"), Color.Parse("#00ff00")];
        var times = new FrameGpuTime[4];
        Run(200);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var count = Run(100);
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.IsTrue(count > 0 || !window.Meter.AwaitsGpuTimes);

        int Run(int frames)
        {
            var read = 0;
            for (var i = 0; i < frames; i++)
            {
                window.Color = colors[i % 2];
                window.Present();
                read += window.Meter.ReadGpuTimes(times);
            }

            return read;
        }
    }

    private static void RequireGpuTimes(VulkanGraphics graphics)
    {
        using var window = new FakeWindow(graphics);
        window.Meter.IsOn = true;
        window.Present();
        if (!window.Meter.AwaitsGpuTimes)
        {
            Assert.Inconclusive("This GPU cannot measure times.");
        }
    }

    private static List<FrameGpuTime> ReadAll(IFrameMeter meter, int count)
    {
        var times = new List<FrameGpuTime>();
        var buffer = new FrameGpuTime[4];
        var watch = Stopwatch.StartNew();
        while (times.Count < count)
        {
            times.AddRange(buffer.AsSpan(0, meter.ReadGpuTimes(buffer)));
            Assert.IsLessThan(20, watch.Elapsed.TotalSeconds, "The GPU has not finished.");
        }

        return times;
    }
}

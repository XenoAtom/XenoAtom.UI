// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Inspection;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Mcp;
using static XenoAtom.UI.Inspector.Tests.Frames;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>How the parts of a frame come together.</summary>
[TestClass]
public class FrameHistoryTests
{
    [TestMethod]
    public void TheParts_ComeInAnyOrder()
    {
        var history = new FrameHistory("1");
        history.Add(Page(gpu: [new(7, 2_000)]));
        Assert.IsEmpty(history.Frames);
        history.Add(Page(frames: [Frame(7, 3, 100_000)]));
        Assert.IsNull(history.Frames[0].Work, "Nobody has told yet what the UI thread did.");
        history.Add(Page(shown: [new(7, 104_000)]));
        history.Add(Page(scenes: [Scene(3, 98_000, "PointerPressed", 500)]));

        var frame = history.Frames.Single();
        Assert.AreEqual(2_000, frame.GpuTime);
        Assert.AreEqual(104_000, frame.ShownTime);
        Assert.AreEqual(1_350 + 500, frame.UITime);
        Assert.AreEqual(104_000 - 95_500, frame.Latency);
        Assert.IsTrue(history.IsWaiting is false, "All is here.");
    }

    [TestMethod]
    public void AComputerThatTellsNoTimes_IsNotAskedForever()
    {
        var history = new FrameHistory("1");
        history.Add(Page(frames: [Frame(1, 1, 100_000)]));
        Assert.IsTrue(history.IsWaiting);
        history.Add(Page(frames: [Frame(2, 1, 120_000)]));
        Assert.IsFalse(history.IsWaiting, "The frame before it has none either.");
        Assert.IsNull(history.Frames[1].GpuTime);
        Assert.AreEqual(120_000, history.Frames[1].End);
    }

    [TestMethod]
    public void OnlyTheFirstFrameOfAScene_HasTheWorkOfTheUIThread()
    {
        var history = new FrameHistory("1");
        history.Add(Page([Scene(1, 98_000)], [Frame(1, 1, 100_000), Frame(2, 1, 116_000)]));
        Assert.IsNotNull(history.Frames[0].Work);
        Assert.IsNull(history.Frames[1].Work);
        Assert.IsNotNull(history.Frames[1].Scene);
        Assert.IsNull(history.Frames[1].Latency);
    }

    [TestMethod]
    public void ALateGpuTime_MakesAFrameLateAfterwards()
    {
        var history = new FrameHistory("1");
        history.Add(Page(frames: [Frame(1, 1, 100_000), Frame(2, 2, 130_000, draw: 17_000)]));
        Assert.AreEqual(1, history.LateCount);
        Assert.AreEqual(FrameStep.Draw, history.Frames[1].LateStep);
        history.Add(Page(gpu: [new(1, Interval + 1)]));
        Assert.AreEqual(2, history.LateCount);
        Assert.AreEqual(FrameStep.Gpu, history.Frames[0].LateStep);
    }

    [TestMethod]
    public void ALongRest_IsAGap()
    {
        var history = new FrameHistory("1");
        history.Add(Page(frames: [Frame(1, 1, 100_000), Frame(2, 1, 116_000), Frame(3, 2, 60_000_000)]));
        Assert.IsFalse(history.IsAfterRest(1));
        Assert.IsTrue(history.IsAfterRest(2));
        Assert.AreEqual(116_000 + 10_000 + 1_500, history.GetPlace(2, 60_000_000));
        Assert.AreEqual(2, history.FindFirst(120_000));
        Assert.AreEqual(3, history.FindFirst(1e12));
    }

    [TestMethod]
    public void TooManyFrames_ForgetsTheOldest()
    {
        var history = new FrameHistory("1");
        for (var page = 0; page <= 100; page++)
        {
            history.Add(Page(frames: Enumerable.Range((page * 1_000) + 1, 1_000).Select(static i => Frame(i, i, i * Interval, draw: i % 1_000 == 0 ? 20_000 : 1_000))));
        }

        Assert.HasCount(91_000, history.Frames);
        Assert.AreEqual(91, history.LateCount);
        Assert.AreEqual(-1, history.IndexOf(10_000));
        Assert.AreEqual(0, history.IndexOf(10_001));
        Assert.AreEqual(90_999, history.IndexOf(101_000));
        Assert.AreEqual(10_001, history.Frames[0].Key);
    }
}

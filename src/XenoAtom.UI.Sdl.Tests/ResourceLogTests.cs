// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.LongRuns;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>What <c>XenoAtom.UI.LongRuns</c> says about the managed memory at the end of a run. The numbers are from real runs on a Mac without a leak, one for each minute, in MiB.</summary>
[TestClass]
public class ResourceLogTests
{
    /// <summary>60 minutes with windows of Metal. The large values are a moment with many arrays in the shared pool.</summary>
    private static readonly double[] s_windows =
    [
        4.4, 21.1, 26.4, 27, 27, 28.2, 28.2, 28.3, 28.4, 30.5, 27.6, 27.4, 28.2, 28.6, 29.4, 33.2, 33.8, 46.2, 31.5, 31.5,
        31.9, 32, 32.8, 61.6, 34.6, 34.5, 32.7, 33.8, 35.9, 35.9, 31.2, 33.2, 34.4, 32.3, 33.8, 34, 36.9, 36.4, 32.8, 33.9,
        62.8, 34.3, 34.9, 36.6, 35.6, 36.9, 38.7, 37.1, 37.3, 37.1, 37.5, 38.4, 38.1, 35.3, 33.7, 34, 35.4, 32.2, 34, 56,
        35.2,
    ];

    /// <summary>13 minutes without a window, where the swings are larger.</summary>
    private static readonly double[] s_withoutWindow = [2.9, 50.5, 37.9, 34.2, 69.1, 38.2, 43.3, 38.5, 58.6, 50.5, 50.6, 56, 38.5, 65.2];

    [TestMethod]
    public void SwingsOfARunWithWindows_AreNoGrowth() => Assert.IsEmpty(FindGrowth(s_windows));

    [TestMethod]
    public void SwingsOfAShortRun_AreNoGrowth() => Assert.IsEmpty(FindGrowth(s_withoutWindow));

    [TestMethod]
    public void LargeSwings_AreNoGrowth_WhereverTheRunEnds()
    {
        for (var start = 0; start < 12; start++)
        {
            Assert.IsEmpty(FindGrowth(GetLargeSwings(start, 61)), $"It starts with number {start}.");
        }
    }

    [TestMethod]
    public void SlowLeak_IsFoundInAnHour()
    {
        // 16 MiB in an hour between the swings of windows, and 24 between the large ones.
        AssertGrowth(AddLeak(s_windows, 16));
        for (var start = 0; start < 12; start++)
        {
            AssertGrowth(AddLeak(GetLargeSwings(start, 61), 24));
        }
    }

    [TestMethod]
    public void RunOfHalfAnHour_IsTooShortForTheManagedMemory()
    {
        var log = CreateLog(AddLeak(GetLargeSwings(0, 31), 60));
        Assert.IsTrue(log.CanFindGrowth);
        Assert.IsFalse(log.CanFindManagedGrowth);
        Assert.IsEmpty(log.FindGrowth());
    }

    /// <summary>Repeats the swings without the warm-up, which are the first two values.</summary>
    private static double[] GetLargeSwings(int start, int count) => [.. Enumerable.Range(start, count).Select(static i => s_withoutWindow[2 + (i % 12)])];

    private static double[] AddLeak(double[] values, double size) => [.. values.Select((value, i) => value + (size * i / (values.Length - 1)))];

    private static void AssertGrowth(double[] managed) => Assert.StartsWith("managed memory", Assert.ContainsSingle(FindGrowth(managed)));

    private static IReadOnlyList<string> FindGrowth(double[] managed) => CreateLog(managed).FindGrowth();

    private static ResourceLog CreateLog(double[] managed)
    {
        var log = new ResourceLog(TextWriter.Null);
        for (var i = 0; i < managed.Length; i++)
        {
            log.Add(new ResourceSample(TimeSpan.FromMinutes(i), i, managed[i], 400, 175, 25, 1, 10, 0));
        }

        return log;
    }
}

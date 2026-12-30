// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>Something slow leaves refreshes of a fast display out, and what the user does still has each of them.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SlowWayLatencyTests
{
    [TestMethod]
    [DataRow(60, 1)]
    [DataRow(120, 2)]
    [DataRow(144, 2)]
    [DataRow(240, 4)]
    public void ASlowWay_IsInStepWithTheDisplay(int rate, int refreshes)
    {
        // Some drivers wait for a refresh themselves, and some tell when a frame was shown. Neither makes the display look slower than it is.
        foreach (var (waits, tells, compositor) in new[] { (false, false, 0), (true, false, 0), (false, true, 0), (false, true, 1), (false, true, 2) })
        {
            var result = Run(new LatencyModel { Rate = rate, Moves = 0, HasSlowWay = true, WaitsInPresent = waits, TellsShown = tells, Compositor = compositor, Images = 3 + compositor, Length = TimeSpan.FromSeconds(4) });
            Assert.AreEqual(result.Refreshes - (result.Refreshes / (double)refreshes), result.Repeats, 2);
        }
    }

    [TestMethod]
    [DataRow(60)]
    [DataRow(120)]
    [DataRow(144)]
    public void ADragBesideIt_IsAsFastAsAlone(int rate)
    {
        foreach (var (waits, tells) in new[] { (false, false), (true, false), (false, true) })
        {
            var (alone, beside) = (Run(Create(false)), Run(Create(true)));
            Assert.IsLessThanOrEqualTo(alone.Worst + .1, beside.Worst);
            Assert.IsLessThanOrEqualTo(alone.Repeats + 1, beside.Repeats);

            LatencyModel Create(bool hasSlowWay) => new() { Rate = rate, HasSlowWay = hasSlowWay, WaitsInPresent = waits, TellsShown = tells, Length = TimeSpan.FromSeconds(3) };
        }
    }

    [TestMethod]
    [DataRow(120)]
    [DataRow(144)]
    public void ADragBesideIt_HasEachRefresh_WhenDrawingTakesLong(int rate)
    {
        // Half of the time between two refreshes, and the threads wake a little late.
        foreach (var (waits, tells) in new[] { (false, false), (true, false), (false, true) })
        {
            var result = Run(new LatencyModel
            {
                Rate = rate, HasSlowWay = true, WaitsInPresent = waits, TellsShown = tells, DrawTime = TimeSpan.FromMilliseconds(3.8), Lateness = TimeSpan.FromMilliseconds(1), Length = TimeSpan.FromSeconds(3),
            });
            Assert.IsLessThan(result.Refreshes * .05, result.Repeats);
        }
    }

    [TestMethod]
    [DataRow(144, 3.8, 0, true)]
    [DataRow(120, 5, 0, false)]
    [DataRow(120, 5, 0, true)]
    [DataRow(240, 3.8, 1, true)]
    public void ASlowDisplay_IsFound_WhenDrawingTakesLong(int rate, double drawTime, double lateness, bool isDrag)
    {
        // Nothing is left out here, so the long time is no refresh that nobody needed.
        var model = new LatencyModel
        {
            Rate = rate, RealRate = 60, Moves = isDrag ? 1000 : 0, HasMotion = !isDrag, WaitsInPresent = true, TellsShown = true, DrawTime = TimeSpan.FromMilliseconds(drawTime),
            Lateness = TimeSpan.FromMilliseconds(lateness), Length = TimeSpan.FromSeconds(4),
        };
        var result = Run(model);
        Assert.IsLessThan(1000, model.TimeInPresent.TotalMilliseconds);
        Assert.IsLessThan(isDrag ? 25 : double.MaxValue, result.Middle);
    }

    [TestMethod]
    [DataRow(144, 60)]
    [DataRow(120, 119)]
    public void ADisplayWithAnotherRate_StaysEven(int rate, double realRate)
    {
        var result = Run(new LatencyModel { Rate = rate, RealRate = realRate, Moves = 0, HasSlowWay = true, TellsShown = true, Length = TimeSpan.FromSeconds(6), Lateness = TimeSpan.FromMilliseconds(.5) });

        // A display that is much slower than the system says has a frame for most refreshes. Now and then one is left out, so that no other one waits.
        var (expected, part) = realRate == 60 ? (0, .15) : (result.Refreshes / 2.0, .05);
        Assert.AreEqual(expected, result.Repeats, result.Refreshes * part);
    }

    [TestMethod]
    [DataRow(120, 120)]
    [DataRow(120, 119.8)]
    [DataRow(144, 60)]
    [DataRow(120, 60)]
    [DataRow(200, 60)]
    [DataRow(240, 60)]
    public void ADragAfterALongTime_IsAsFastAsAlone(int rate, double realRate)
    {
        // The frames of something slow are far apart, and still too many for a display that is slower than the system says. They must not hide that from the drag.
        // At its beginning, one image more can wait.
        // The curve goes for three seconds, or for so long that the pace has given up to try some things again soon.
        foreach (var (waits, tells, rest) in new[] { (false, false, 3), (true, false, 3), (false, true, 3), (true, true, 3), (true, false, 10) })
        {
            foreach (var (skipped, end, limit) in new[] { (50, 150, 1), (200, 1200, .5) })
            {
                var (alone, after) = (GetMiddle(false), GetMiddle(true));
                Assert.IsLessThanOrEqualTo(alone + (limit * 1000 / realRate), after);

                // The drag begins at different times between two refreshes.
                double GetMiddle(bool hasSlowWay) => new[] { .1, .5, .9 }.Average(phase => Run(new LatencyModel
                {
                    Rate = rate, RealRate = realRate, HasSlowWay = hasSlowWay, WaitsInPresent = waits, TellsShown = tells, Rest = TimeSpan.FromSeconds(rest + phase), Phase = phase,
                    Skipped = TimeSpan.FromMilliseconds(skipped), Length = TimeSpan.FromMilliseconds(end),
                }).Middle);
            }
        }
    }

    [TestMethod]
    [DataRow(120)]
    [DataRow(144)]
    [DataRow(240)]
    public void WhatGoesWrongOnce_DoesNotSlowTheDrag(int rate)
    {
        // The display has the right rate. Each of these has made it look slow while the frames were far apart.
        int[] some = [11, 12, 13, 15];
        foreach (var compositor in new[] { 0, 2, 4 })
        {
            var good = Run(Create()).Repeats;
            Assert.IsLessThanOrEqualTo(good + 4, Run(Create(refused: [11, 12])).Repeats, "There was no image.");
            Assert.IsLessThanOrEqualTo(good + 4, Run(Create(untold: some)).Repeats, "The display did not tell about some frames.");
            Assert.IsLessThanOrEqualTo(good + 4, Run(Create(lateAfter: some)).Repeats, "The thread came too late.");

            LatencyModel Create(int[]? refused = null, int[]? untold = null, int[]? lateAfter = null) => new()
            {
                Rate = rate, HasSlowWay = true, TellsShown = true, Compositor = compositor, Images = 3 + compositor, Refused = refused ?? [], Untold = untold ?? [], LateAfter = lateAfter ?? [],
                Rest = TimeSpan.FromSeconds(16.0 / Math.Min(rate, 72)), Skipped = TimeSpan.Zero, Length = TimeSpan.FromMilliseconds(750),
            };
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void SomebodyWhoReadsTheLog_ChangesNothing(bool waits)
    {
        // The log asks for refreshes too, until the GPU has told its times. A window that draws in each of them leaves none out.
        var (alone, read) = (Run(Create(false)), Run(Create(true)));
        Assert.AreEqual(alone.P95, read.P95, 1);
        Assert.AreEqual(alone.Repeats, read.Repeats, 5);

        LatencyModel Create(bool hasLog) => new() { Rate = 120, RealRate = 60, HasMotion = true, HasLog = hasLog, WaitsInPresent = waits, TellsShown = !waits, Length = TimeSpan.FromSeconds(6) };
    }

    private static LatencyResult Run(LatencyModel model)
    {
        var result = model.Run();
        Console.WriteLine(FormattableString.Invariant($"slow {model.HasSlowWay} {model.Rate} Hz (really {model.RealRate}), {model.Images} images, waits {model.WaitsInPresent}, tells {model.TellsShown}: log {model.HasLog}, rest {model.Rest.TotalSeconds} s: in present {model.TimeInPresent.TotalMilliseconds:0} ms, middle {result.Middle:0.0}, P95 {result.P95:0.0}, worst {result.Worst:0.0} ms, repeats {result.Repeats}/{result.Refreshes}"));
        return result;
    }
}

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
    [DataRow(144, 60)]
    [DataRow(120, 119)]
    public void ADisplayWithAnotherRate_StaysEven(int rate, double realRate)
    {
        var result = Run(new LatencyModel { Rate = rate, RealRate = realRate, Moves = 0, HasSlowWay = true, TellsShown = true, Length = TimeSpan.FromSeconds(6), Lateness = TimeSpan.FromMilliseconds(.5) });

        // A display that is slower than the system says has a frame for nearly each refresh.
        var expected = realRate == 60 ? 0 : result.Refreshes / 2.0;
        Assert.AreEqual(expected, result.Repeats, result.Refreshes * .05);
    }

    private static LatencyResult Run(LatencyModel model)
    {
        var result = model.Run();
        Console.WriteLine(FormattableString.Invariant($"slow {model.HasSlowWay} {model.Rate} Hz (really {model.RealRate}), {model.Images} images, waits {model.WaitsInPresent}, tells {model.TellsShown}: middle {result.Middle:0.0}, worst {result.Worst:0.0} ms, repeats {result.Repeats}/{result.Refreshes}"));
        return result;
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>Displays that tell when they have shown a frame, as with <c>VK_KHR_present_wait2</c>.</summary>
[TestClass]
[DoNotParallelize]
public sealed class DisplayLatencyTests
{
    [TestMethod]
    [DataRow(0, 3)]
    [DataRow(0, 4)]
    [DataRow(1, 3)]
    [DataRow(1, 4)]
    public void ADisplayThatIsSlowerThanTheSystemSays_IsMeasured(int compositor, int images)
    {
        var (before, now) = (Run(tellsShown: false), Run(tellsShown: true));
        Assert.IsLessThan(before.Middle, now.Middle);

        // One refresh for the frame, those of the compositor, and half of one because the rate is measured again each second.
        Assert.IsLessThanOrEqualTo((1000.0 / 60 * (compositor + 1)) + (500.0 / 60), now.Middle);
        Assert.IsLessThanOrEqualTo(now.Refreshes * .04, now.Repeats);

        LatencyResult Run(bool tellsShown) => new LatencyModel
        {
            Rate = 144, RealRate = 60, Images = images + compositor, Compositor = compositor, TellsShown = tellsShown, HasMotion = true, Length = TimeSpan.FromSeconds(12), Lateness = TimeSpan.FromMilliseconds(.5),
        }.Run();
    }

    [TestMethod]
    [DataRow(60, 1, 0)]
    [DataRow(60, .99, 1)]
    [DataRow(144, 1, 1)]
    [DataRow(144, 1, 2)]
    public void ADisplayWithTheRightRate_GetsTheSameFrames(int rate, double part, int compositor)
    {
        foreach (var moves in new[] { 0, 1000 })
        {
            Assert.AreEqual(Run(tellsShown: false), Run(tellsShown: true));

            LatencyResult Run(bool tellsShown) => new LatencyModel
            {
                Rate = rate, RealRate = rate * part, Images = 3 + compositor, Compositor = compositor, TellsShown = tellsShown, Moves = moves, HasMotion = true, Length = TimeSpan.FromSeconds(6), Lateness = TimeSpan.FromMilliseconds(.5),
            }.Run();
        }
    }

    [TestMethod]
    [DataRow(60, 59.4, 3, 0)]
    [DataRow(144, 143, 3, 0)]
    [DataRow(144, 60, 3, 0)]
    [DataRow(144, 60, 3, 1000)]
    [DataRow(144, 60, 4, 1000)]
    public void ADriverThatWaitsForAnImageItself_DoesNotHoldTheThread(int rate, double realRate, int images, int moves)
    {
        var model = new LatencyModel
        {
            Rate = rate, RealRate = realRate, Images = images, Moves = moves, HasMotion = true, WaitsInPresent = true, Length = TimeSpan.FromSeconds(12), Lateness = TimeSpan.FromMilliseconds(.5),
        };
        var result = model.Run();
        Assert.IsLessThanOrEqualTo(1000 / realRate * .12, model.TimeInPresent.TotalMilliseconds / result.Refreshes);
        Assert.IsLessThanOrEqualTo(result.Refreshes * .02, result.Repeats);
        if (moves > 0)
        {
            // Without this, all images wait: three refreshes with four of them.
            Assert.IsLessThanOrEqualTo(1000 / realRate * (images - 1.5), result.Middle);
        }
    }
}

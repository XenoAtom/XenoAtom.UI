// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>
/// How old the place of the pointer is that the display shows while the user drags something. The limits are the ones of <c>doc/window-systems.md</c>: one refresh, the time between
/// two moves, and the work for the frame. The clock is one of the model, so the numbers are the same on every computer.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class LatencyTests
{
    // The app, the frame and the GPU take 2 ms together. The place is a whole number of pixels, one for each millisecond.
    private const double Work = 2.5;

    // A frame of 50 is left out so that the display catches up, and some are at the edge of a refresh.
    private const double Repeats = .04;

    [TestMethod]
    [DataRow(60, 2)]
    [DataRow(60, 3)]
    [DataRow(60, 4)]
    [DataRow(144, 2)]
    [DataRow(144, 3)]
    [DataRow(144, 4)]
    public void TheDisplay_ShowsTheNewestPlace(int rate, int images)
    {
        foreach (var hasMotion in new[] { false, true })
        foreach (var moves in new[] { 125, 500, 1000 })
        {
            var result = Run(new LatencyModel { Rate = rate, Images = images, Moves = moves, HasMotion = hasMotion });
            Assert.IsLessThanOrEqualTo((1000.0 / rate) + (1000.0 / moves) + Work, result.Worst);

            // A pointer with 125 moves a second has nothing new for each refresh of 144.
            if (moves > rate || hasMotion)
            {
                Assert.IsLessThanOrEqualTo(Math.Ceiling(result.Refreshes * Repeats), result.Repeats);
            }
        }
    }

    [TestMethod]
    [DataRow(60, .99)]
    [DataRow(60, .999)]
    [DataRow(60, 1.001)]
    [DataRow(60, 1.01)]
    [DataRow(144, .99)]
    [DataRow(144, .999)]
    [DataRow(144, 1.001)]
    [DataRow(144, 1.01)]
    public void AClockThatIsNotTheOneOfTheDisplay_FillsNoQueue(int rate, double part)
    {
        // After a minute with 0.1 % too much, all images would wait. The threads wake up to 1 ms late, another time each time.
        var result = Run(new LatencyModel { Rate = rate, RealRate = rate * part, HasMotion = true, Length = TimeSpan.FromSeconds(60), Lateness = TimeSpan.FromMilliseconds(1) });
        // A frame has three of these: when it is due, for the app, and for its answer.
        Assert.IsLessThanOrEqualTo((1000.0 / rate / part) + 1 + Work + 3, result.Worst);
        Assert.IsLessThanOrEqualTo(result.Refreshes * (Repeats + Math.Max(0, part - 1)), result.Repeats);
    }

    [TestMethod]
    [DataRow(60, 3)]
    [DataRow(144, 3)]
    [DataRow(144, 4)]
    public void ThreadsThatWakeLate_LoseFewFrames(int rate, int images)
    {
        // With two images it is one of 12 at 144 Hz, because none is spare. The desktop drivers give at least three.
        var result = Run(new LatencyModel { Rate = rate, Images = images, HasMotion = true, Length = TimeSpan.FromSeconds(12), Lateness = TimeSpan.FromMilliseconds(1) });
        Assert.IsLessThanOrEqualTo((1000.0 / rate) + 1 + Work + 3, result.Worst);
        Assert.IsLessThanOrEqualTo(result.Refreshes * Repeats, result.Repeats);
    }

    [TestMethod]
    public void ADisplayThatIsSlowerThanTheSystemSays_IsMeasured()
    {
        var result = Run(new LatencyModel { Rate = 144, RealRate = 60, Length = TimeSpan.FromSeconds(10) });
        Assert.IsLessThanOrEqualTo((1000.0 / 60) + 1 + Work + 2, result.P95);
    }

    [TestMethod]
    [DataRow(1, 60)]
    [DataRow(5, 60)]
    [DataRow(1, 144)]
    public void ASlowApp_IsAnsweredByTheSameFrame(int milliseconds, int rate)
    {
        var result = Run(new LatencyModel { Rate = rate, UpdateTime = TimeSpan.FromMilliseconds(milliseconds), HasMotion = true });
        Assert.IsLessThanOrEqualTo((1000.0 / rate) + 1 + Work + milliseconds, result.Worst);
    }

    [TestMethod]
    [DataRow(60, 4)]
    [DataRow(60, 8)]
    [DataRow(144, 4)]
    public void MovesThatComeTogether_AreAllInTheNextFrame(int rate, int pack)
    {
        foreach (var hasMotion in new[] { false, true })
        {
            var result = Run(new LatencyModel { Rate = rate, Pack = pack, UpdateTime = TimeSpan.FromMilliseconds(1), HasMotion = hasMotion });
            Assert.IsLessThanOrEqualTo((1000.0 / rate) + pack + Work + 1, result.Worst);
        }
    }

    [TestMethod]
    public void AnAppThatIsTooSlow_DoesNotHoldUpWhatMoves()
    {
        var result = Run(new LatencyModel { UpdateTime = TimeSpan.FromMilliseconds(25), HasMotion = true });
        Assert.IsLessThanOrEqualTo(Math.Ceiling(result.Refreshes * Repeats), result.Repeats);
    }

    [TestMethod]
    [DataRow(60)]
    [DataRow(144)]
    public void AMotionAlone_HasANewPictureForEachRefresh(int rate)
    {
        var result = Run(new LatencyModel { Rate = rate, Moves = 0, HasMotion = true });
        Assert.AreEqual(0, result.Repeats);
        Assert.AreEqual(0, result.Updates);
    }

    private static LatencyResult Run(LatencyModel model)
    {
        var result = model.Run();
        Console.WriteLine(FormattableString.Invariant($"motion {(model.HasMotion ? "yes" : "no"),-3} {model.Rate,3} Hz x{(model.RealRate ?? model.Rate) / model.Rate:0.000} {model.Images} images {model.Moves,4}/s, app {model.UpdateTime.TotalMilliseconds,4:0.0} ms: middle {result.Middle,5:0.0} p95 {result.P95,5:0.0} worst {result.Worst,6:0.0} ms, repeats {result.Repeats}/{result.Refreshes}, updates {result.Updates}"));
        Assert.AreEqual(0, result.LongestWait, "The window thread has waited for an image.");
        return result;
    }
}

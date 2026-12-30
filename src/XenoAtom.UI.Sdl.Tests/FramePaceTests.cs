// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl.Tests;

[TestClass]
public sealed class FramePaceTests
{
    private static readonly TimeSpan s_interval = TimeSpan.FromMilliseconds(10);

    [TestMethod]
    public void ADriverThatAlwaysWaits_KeepsNearlyAllFrames()
    {
        // It waits as long for each frame, so a refresh that is left out does not help.
        var frames = Run(TimeSpan.FromMinutes(1), static _ => 4);
        Assert.IsGreaterThan(5980, frames);
    }

    [TestMethod]
    public void ADriverThatWaitsOnce_LosesNoFrame()
        => Assert.IsGreaterThanOrEqualTo(998, Run(TimeSpan.FromSeconds(10), static frame => frame == 500 ? 4 : 0));

    [TestMethod]
    public void AFrameThatIsDue_HasRoom()
    {
        var pace = new FramePace { Interval = s_interval };
        for (var time = 0; time < 50; time += 10)
        {
            pace.Begin(Ms(time), Ms(time));
            pace.OnPresented(Ms(time), TimeSpan.Zero);
        }

        // There is no image, and then the display tells that it is slower than the system says.
        pace.OnLate(Ms(50));
        for (var i = 0; i < 4; i++)
        {
            pace.OnShown(Ms(i * 10), Ms((i + 1) * 20), Ms(82));
        }

        Assert.IsFalse(pace.CanPresent(Ms(82)));
        var due = pace.GetNext(Ms(82));
        Assert.IsGreaterThan(Ms(82), due, "Without this, the window asks again and again.");
        Assert.IsTrue(pace.CanPresent(due));
    }

    [TestMethod]
    public void AnotherDisplay_HasItsOwnPace()
    {
        var pace = new FramePace { Interval = s_interval };
        pace.Begin(Ms(60), Ms(60));
        pace.OnPresented(Ms(60), TimeSpan.Zero);
        Assert.AreEqual(Ms(70), pace.GetNext(Ms(60)));
        pace.Interval = Ms(5);
        Assert.AreEqual(Ms(65), pace.GetNext(Ms(60)));
        Assert.IsTrue(pace.CanPresent(Ms(65)));
    }

    [TestMethod]
    [DataRow(false, DisplayName = "The driver waits for each frame")]
    [DataRow(true, DisplayName = "The display tells when it has shown a frame")]
    public void RefreshesThatNobodyNeeds_DoNotMakeTheDisplaySlow(bool tellsShown)
    {
        // Something slow takes every second refresh. When something fast begins, it gets each of them.
        var pace = new FramePace { Interval = s_interval };
        for (var time = 0; time < 1000; time += 20)
        {
            pace.Begin(Ms(time), Ms(time));
            pace.OnPresented(Ms(time + 4), Ms(tellsShown ? 0 : 4));
            if (tellsShown)
            {
                pace.OnShown(Ms(time), Ms(time + 25), Ms(time + 5));
            }

            Assert.AreEqual(Ms(time + 10), pace.GetNext(Ms(time + 4)), "After this frame another one has room.");
            pace.Begin(Ms(time + 10), Ms(time + 10));
            pace.OnLeftOut(Ms(time + 10));
        }
    }

    private static TimeSpan Ms(double time) => TimeSpan.FromMilliseconds(time);

    private static int Run(TimeSpan length, Func<int, double> getWait)
    {
        var pace = new FramePace { Interval = s_interval };
        var (now, frames) = (TimeSpan.FromSeconds(1), 0);
        var end = now + length;
        while (now < end)
        {
            var due = pace.GetNext(now);
            now = due > now ? due : now;
            pace.Begin(due, now);
            var wait = TimeSpan.FromMilliseconds(getWait(frames++));
            now += wait;
            pace.OnPresented(now, wait);
        }

        return frames;
    }
}

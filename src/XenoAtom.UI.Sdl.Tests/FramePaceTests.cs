// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl.Tests;

[TestClass]
public sealed partial class FramePaceTests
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
        for (var time = 0; time < 80; time += 10)
        {
            pace.Begin(Ms(time), Ms(time));
            pace.OnPresented(Ms(time), Ms(time), TimeSpan.Zero);
        }

        // There is no image, and then the display tells that it is slower than the system says.
        pace.OnLate(Ms(80), Ms(80));
        for (var i = 0; i < 4; i++)
        {
            pace.OnShown(i + 1, i, 1, Ms(i * 10), Ms((i + 1) * 20), Ms(82));
        }

        Assert.IsFalse(pace.CanPresent(Ms(82)));
        var due = pace.GetNext(Ms(82));
        Assert.IsGreaterThan(Ms(82), due, "Without this, the window asks again and again.");
        Assert.IsTrue(pace.CanPresent(due));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    public void AnImageThatIsLate_DoesNotMoveTheRhythm_WhileNoFrameWaits(int waiting)
    {
        // Metal has no image for a millisecond now and then. The application needs up to 2 ms from the begin of a frame until it gives it.
        var pace = new FramePace { Interval = s_interval };
        var random = new Random(3);
        var time = 0.0;
        for (var i = 0; i < 200; i++)
        {
            var due = pace.GetNext(Ms(time));
            time = Math.Max(time, due.TotalMilliseconds);
            Assert.AreEqual(i * 10.0, time, .001, "Each refresh has a new frame.");
            pace.Begin(due, Ms(time));
            time += random.NextDouble() * 2;
            if (i % 3 != 0)
            {
                var given = Ms(time);
                time += 1.2;
                pace.OnLate(given, Ms(time));
                pace.OnImageReady(Ms(time));
                Assert.IsTrue(pace.CanPresent(Ms(time)));
                pace.Begin(pace.GetNext(Ms(time)), Ms(time));
            }

            pace.OnPresented(Ms(time), Ms(time), TimeSpan.Zero, waiting);
        }
    }

    [TestMethod]
    [DataRow(60, 3.2)]
    [DataRow(120, 1.0)]
    [DataRow(120, 4.0)]
    public void AnImageThatIsLate_DoesNotCountTheTimeOfTheDrawing(int rate, double drawing)
    {
        // Each frame asks twice, because its image comes after 1.2 ms, and then it is drawn.
        var interval = TimeSpan.FromSeconds(1.0 / rate);
        var pace = new FramePace { Interval = interval };
        for (var i = 0; i < 20; i++)
        {
            var due = pace.GetNext(TimeSpan.Zero);
            Assert.AreEqual((interval * i).TotalMilliseconds, due.TotalMilliseconds, .001, $"Frame {i} leaves no refresh out.");
            pace.Begin(due, due);
            var free = due + Ms(1.2);
            pace.OnLate(due, free);
            pace.OnImageReady(free);
            pace.Begin(pace.GetNext(free), free);
            pace.OnPresented(free, free + Ms(drawing), Ms(.1), waiting: 0);
        }
    }

    [TestMethod]
    public void AFrameThatNobodyNeedsAnyMore_LeavesItsTimeToNoOther()
    {
        // No turn of the window is between them, as while the user drags its edge.
        var pace = new FramePace { Interval = s_interval };
        pace.Begin(Ms(0), Ms(0));
        pace.OnPresented(Ms(0), Ms(0), TimeSpan.Zero, waiting: 0);
        pace.OnLate(Ms(12), Ms(12));
        pace.EndLate();
        pace.OnLate(Ms(20), Ms(20));
        pace.OnPresented(Ms(21), Ms(21), TimeSpan.Zero, waiting: 0);
        Assert.AreEqual(Ms(20) + s_interval, pace.GetNext(Ms(21)));
    }

    [TestMethod]
    public void AFrameThatWaitsBehindOthers_LeavesOneOut()
    {
        // The same as above, but the display still has two frames to show.
        var pace = new FramePace { Interval = s_interval };
        for (var i = 0; i < 2; i++)
        {
            var time = Ms(i * 12);
            pace.Begin(time, time);
            pace.OnLate(time, time);
            pace.OnPresented(time, time + Ms(1), TimeSpan.Zero, waiting: 2);
        }

        Assert.AreEqual(Ms(13 + (2 * 12)), pace.GetNext(Ms(13)));
    }

    [TestMethod]
    public void AnImageThatIsFree_IsUsedAtOnce()
    {
        var pace = new FramePace { Interval = s_interval };
        pace.Begin(Ms(0), Ms(0));
        pace.OnPresented(Ms(0), Ms(0), TimeSpan.Zero);

        // For so long no image got free that the window asks only now and then.
        for (var time = 10; time <= 1500; time += 10)
        {
            pace.OnLate(Ms(time), Ms(time));
        }

        Assert.IsFalse(pace.CanPresent(Ms(1503)));
        pace.OnImageReady(Ms(1503));
        Assert.IsTrue(pace.CanPresent(Ms(1503)));
        Assert.AreEqual(Ms(1503), pace.GetNext(Ms(1503)));
    }

    [TestMethod]
    public void AnotherDisplay_HasItsOwnPace()
    {
        var pace = new FramePace { Interval = s_interval };
        pace.Begin(Ms(60), Ms(60));
        pace.OnPresented(Ms(60), Ms(60), TimeSpan.Zero);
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
        // Something slow takes every second refresh for ten seconds, and then something fast needs each of them for one.
        var pace = new FramePace { Interval = s_interval };
        var (now, slow, fast, told, shown) = (TimeSpan.Zero, 0, 0, 0, new Queue<(TimeSpan Time, int Refreshes)>());
        while (now < Ms(11_000))
        {
            var due = pace.GetNext(now);
            now = due > now ? due : now;
            pace.Begin(due, now);
            if (tellsShown && shown.TryPeek(out var first) && first.Time + Ms(25) <= now)
            {
                shown.Dequeue();
                pace.OnShown(++told, shown.Count, first.Refreshes, first.Time, first.Time + Ms(25), now);
            }

            var isFast = now >= Ms(10_000);
            var needsFrame = isFast || !_isSecond;
            _isSecond = !_isSecond;
            if (needsFrame)
            {
                var wait = Ms(tellsShown ? 0 : 4);
                pace.OnPresented(now, now + wait, wait);
                shown.Enqueue((now, pace.Refreshes));
                (slow, fast) = isFast ? (slow, fast + 1) : (slow + 1, fast);
            }
        }

        Assert.IsInRange(490, 501, slow);
        Assert.IsInRange(95, 101, fast);
    }

    private bool _isSecond;

    [TestMethod]
    public void AnUnevenDisplay_IsNotSlow()
    {
        // Something slow takes every second refresh, and the display shows each frame 22 to 40 ms later.
        var random = new Random(1);
        var pace = new FramePace { Interval = s_interval };
        for (var time = 0; time < 60_000; time += 20)
        {
            pace.Begin(Ms(time), Ms(time));
            pace.OnPresented(Ms(time + 1), Ms(time + 1), TimeSpan.Zero);
            pace.OnShown((time / 20) + 1, 0, pace.Refreshes, Ms(time + 1), Ms(time + 22 + (random.NextDouble() * 18)), Ms(time + 5));
            Assert.AreEqual(Ms(time + 10), pace.GetNext(Ms(time + 5)));
            pace.Begin(Ms(time + 10), Ms(time + 10));
        }
    }

    [TestMethod]
    [DataRow(3, DisplayName = "A little late")]
    [DataRow(8, DisplayName = "Nearly a refresh late")]
    public void ADisplayThatIsLateForAMoment_GetsEachFrameAgain(double later)
    {
        // Each frame is on the screen 25 ms after it was given, and once some come later and later. From then on the display shows what the window gives it.
        var pace = new FramePace { Interval = s_interval };
        var (now, frames, delay, shown) = (TimeSpan.Zero, 0, Ms(25), new Queue<(long Frame, int Refreshes, TimeSpan Presented, TimeSpan Shown)>());
        while (now < Ms(20_000))
        {
            var due = pace.GetNext(now);
            now = due > now ? due : now;
            pace.Begin(due, now);
            while (shown.TryPeek(out var first) && first.Shown <= now)
            {
                shown.Dequeue();
                pace.OnShown(first.Frame, shown.Count, first.Refreshes, first.Presented, first.Shown, now);
            }

            if (pace.CanPresent(now))
            {
                pace.OnPresented(now, now, TimeSpan.Zero);
                frames++;
                delay = frames is > 100 and <= 105 ? delay + Ms(later) : frames == 200 ? Ms(25) : delay;
                shown.Enqueue((frames, pace.Refreshes, now, now + delay));
            }
        }

        Assert.IsGreaterThan(1900, frames);
    }

    [TestMethod]
    public void AnImageThatIsReplacedLater_IsNoSlowDisplay()
    {
        // This driver tells when the third frame after it has replaced an image. Some fast frames, and then slow ones: the images of the fast ones are replaced slowly.
        var pace = new FramePace { Interval = s_interval };
        var given = new List<(TimeSpan Time, int Refreshes)>();
        for (var (time, turn) = (0, 0); time < 10_000; time += 10, turn++)
        {
            Assert.IsLessThanOrEqualTo(Ms(time), pace.GetNext(Ms(time)), $"The display has its own rate again after {time} ms.");
            pace.Begin(Ms(time), Ms(time));
            if (turn % 40 < 6 || turn % 2 == 0)
            {
                pace.OnPresented(Ms(time), Ms(time), TimeSpan.Zero);
                given.Add((Ms(time), pace.Refreshes));
                if (given.Count > 3)
                {
                    var (first, refreshes) = given[^4];
                    pace.OnShown(given.Count - 3, 3, refreshes, first, Ms(time), Ms(time));
                }
            }

            pace.EndTurn();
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
            pace.OnPresented(now, now + wait, wait);
            now += wait;
        }

        return frames;
    }
}

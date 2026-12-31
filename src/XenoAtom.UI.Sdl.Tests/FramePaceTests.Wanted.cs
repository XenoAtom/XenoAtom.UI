// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>The pace of a window whose system asks for each frame, as Wayland does.</summary>
public sealed partial class FramePaceTests
{
    [TestMethod]
    [DataRow(10.0)]
    [DataRow(9.95)]
    [DataRow(10.05)]
    public void ASystemThatAsksForEachFrame_GetsOneForEachRefresh(double refresh)
    {
        // Wherever in a refresh the first frame comes, and also when some threads wake up late.
        for (var first = 0.0; first < 10; first += .5)
        {
            var (frames, uneven) = RunAsked(refresh, first);
            Assert.IsGreaterThanOrEqualTo(998, frames, $"The first frame came {first} ms after a refresh.");
            Assert.IsLessThan(.5, uneven, $"What moves has to move evenly. The first frame came {first} ms after a refresh.");
        }
    }

    [TestMethod]
    public void ASystemThatAsksTooOften_GetsNoMoreThanTwoFramesInARefresh()
    {
        var pace = new FramePace { Interval = s_interval };
        var (time, frames) = (TimeSpan.Zero, 0);
        while (time < TimeSpan.FromSeconds(1))
        {
            var start = pace.Begin(time, time);
            pace.OnPresented(start, time, TimeSpan.Zero);
            pace.OnWanted(time);
            time = pace.GetNext(time);
            frames++;
        }

        Assert.IsLessThanOrEqualTo(201, frames);
    }

    /// <summary>Plays 1000 refreshes of a display that takes what it has got 1 ms before, and then asks for the next frame.</summary>
    /// <returns>How many frames it has shown, and by how many milliseconds the time that a frame is drawn for has differed the most from one refresh after the one before.</returns>
    private static (int Frames, double Uneven) RunAsked(double refresh, double first)
    {
        var pace = new FramePace { Interval = s_interval };
        var random = new Random(7);
        var (time, due, frames, uneven, last) = (first, first, 0, 0.0, double.NaN);
        while (true)
        {
            var start = pace.Begin(Ms(due), Ms(time)).TotalMilliseconds;
            if (frames > 20)
            {
                uneven = Math.Max(uneven, Math.Abs(start - last - refresh));
            }

            last = start;

            // The frame is there after up to 2 ms.
            var given = time + .5 + (random.NextDouble() * 1.5);
            pace.OnPresented(Ms(time), Ms(given), TimeSpan.Zero);
            var shown = Math.Ceiling((given + 1) / refresh);
            if (shown > 1000)
            {
                return (frames, uneven);
            }

            // The app has asked for its next frame long ago. The thread hears a little later that the system wants it too.
            frames++;
            var wanted = (shown * refresh) + (random.NextDouble() * .8);
            pace.OnWanted(Ms(wanted));
            due = pace.GetNext(Ms(given)).TotalMilliseconds;
            time = Math.Max(wanted, due);
        }
    }
}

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

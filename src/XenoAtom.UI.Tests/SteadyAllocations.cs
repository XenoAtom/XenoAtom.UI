// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Tests;

/// <summary>Measures what code allocates each time, and leaves out what it allocates only once.</summary>
internal static class SteadyAllocations
{
    /// <summary>Runs code five times at most, and gets the smallest number of bytes that a run has allocated on this thread.</summary>
    /// <remarks>A <see cref="Lock"/> allocates 120 bytes when two threads meet at it for the first time, which can be in any run.</remarks>
    public static long Measure(Action action)
    {
        var least = long.MaxValue;
        for (var i = 0; i < 5 && least > 0; i++)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            action();
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        return least;
    }
}

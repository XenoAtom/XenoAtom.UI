// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>How fast something scrolls while the user holds something near its edge.</summary>
internal static class EdgeScroll
{
    /// <summary>Gets how often it scrolls.</summary>
    public static TimeSpan Interval { get; } = TimeSpan.FromSeconds(1) / 60;

    /// <summary>Gets how far it scrolls in a second. It is 0 away from the edges.</summary>
    /// <param name="place">Where the pointer is.</param>
    /// <param name="start">Where the view begins.</param>
    /// <param name="end">Where it ends.</param>
    public static double GetSpeed(double place, double start, double end)
    {
        // Slow at first, so that the user can aim, and 1200 units in a second at the edge.
        var room = Math.Min(32, (end - start) / 4);
        var (before, after) = (start + room - place, place - (end - room));
        return room <= 0 ? 0 : before > 0 ? -GetSpeed(before / room) : after > 0 ? GetSpeed(after / room) : 0;
    }

    /// <summary>Gets whether there is something left in this direction.</summary>
    public static bool CanScroll(double speed, double offset, double max) => speed < 0 ? offset > 0 : speed > 0 && offset < max;

    private static double GetSpeed(double depth) => 60 + (1140 * Math.Min(depth, 1) * Math.Min(depth, 1));
}

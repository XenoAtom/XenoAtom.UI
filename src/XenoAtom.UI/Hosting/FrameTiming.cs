// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>When a frame is seen. What moves is drawn at its place for this moment, so that it runs evenly.</summary>
/// <param name="Time">The time at which the frame gets to the display, on the clock of <see cref="IPlatformSink.TimeProvider"/>: see <see cref="ApplicationInfo.GetTime"/>.</param>
/// <param name="Interval">The time between two frames of the display.</param>
public readonly record struct FrameTiming(TimeSpan Time, TimeSpan Interval)
{
    /// <summary>Gets whether the time was calculated, because the system does not tell it.</summary>
    public bool IsEstimated { get; init; }
}

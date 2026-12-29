// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>What the UI thread did for one scene: the picture of a window that it gives to the window thread.</summary>
public readonly record struct UpdateStatistics
{
    /// <summary>Gets the number of the scene in its window.</summary>
    public long Scene { get; init; }

    /// <summary>Gets the time for measuring, arranging and recording this window.</summary>
    public TimeSpan Time { get; init; }

    /// <summary>Gets the part of <see cref="Time"/> for measuring.</summary>
    public TimeSpan MeasureTime { get; init; }

    /// <summary>
    /// Gets the part of <see cref="Time"/> for arranging. When a visual is measured in the middle of it, the time until the next one is arranged belongs to
    /// <see cref="MeasureTime"/>.
    /// </summary>
    public TimeSpan ArrangeTime { get; init; }

    /// <summary>Gets the part of <see cref="Time"/> for recording what is drawn.</summary>
    public TimeSpan RecordTime { get; init; }

    /// <summary>Gets how often layout began. More than 1 means that a visual was measured again because of what was arranged.</summary>
    public int Rounds { get; init; }

    /// <summary>
    /// Gets how often a visual was measured. One that is asked for several sizes counts for each. All other answers were reused.
    /// </summary>
    public int Measured { get; init; }

    /// <summary>Gets how often a visual gave places to those in it. A visual with nothing in it does not count.</summary>
    public int Arranged { get; init; }

    /// <summary>Gets the number of groups that were recorded. A group is some visuals that share a picture.</summary>
    public int RecordedGroups { get; init; }

    /// <summary>Gets the number of groups in the scene that were recorded for an earlier one.</summary>
    public int ReusedGroups { get; init; }

    /// <summary>Gets the managed memory that the UI thread allocated for the update, in bytes. What handlers allocate does not count.</summary>
    public long AllocatedBytes { get; init; }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Testing;

/// <summary>What the application did for an action. The numbers are the same on each computer, so a test can expect them.</summary>
public readonly record struct WorkCount
{
    /// <summary>Gets the number of scenes that the UI thread has made. Without a change there is none.</summary>
    public int Scenes { get; init; }

    /// <summary>Gets the number of frames that were shown.</summary>
    public int Frames { get; init; }

    /// <summary>Gets how often layout began. More than <see cref="Scenes"/> means that a visual was measured again because of what was arranged.</summary>
    public int Rounds { get; init; }

    /// <summary>Gets how often a visual was measured.</summary>
    public int Measured { get; init; }

    /// <summary>Gets how often a visual gave places to those in it. A visual with nothing in it does not count.</summary>
    public int Arranged { get; init; }

    /// <summary>Gets how often a group was recorded. A group is some visuals that share a picture.</summary>
    public int RecordedGroups { get; init; }

    /// <summary>Gets how often a scene has used a group that was recorded for an earlier one.</summary>
    public int ReusedGroups { get; init; }

    /// <summary>
    /// Gets how many pixels of all frames together had to be drawn, as a system without a GPU does it: the ones that can differ from the frame before. In a larger window or at
    /// another <see cref="TestOptions.Scale"/> it is another number.
    /// </summary>
    public long DrawnPixels { get; init; }
}

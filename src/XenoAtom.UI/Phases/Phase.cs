// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Phases;

/// <summary>What the UI thread does for a frame, in this order. A run of a later phase never runs before one of an earlier phase.</summary>
internal enum Phase
{
    /// <summary>Adds and removes visuals, those around first.</summary>
    Build,

    /// <summary>Asks the visuals for their sizes, those deep in the tree first.</summary>
    Measure,

    /// <summary>Gives the visuals their places, from the window down.</summary>
    Arrange,

    /// <summary>Decides which visuals are recorded together.</summary>
    Group,

    /// <summary>Records what the visuals look like.</summary>
    Record,
}

internal static class PhaseExtensions
{
    // The queue keeps an order in 32 bits.
    private const int MaxDepth = (1 << 24) - 1;

    /// <summary>Gets the <see cref="Run.Order"/> of a run.</summary>
    /// <param name="phase">The phase.</param>
    /// <param name="depth">The depth of the visual in the tree.</param>
    public static int GetOrder(this Phase phase, int depth)
    {
        depth = Math.Min(depth, MaxDepth);
        return ((int)phase << 24) + (phase == Phase.Measure ? MaxDepth - depth : depth);
    }
}

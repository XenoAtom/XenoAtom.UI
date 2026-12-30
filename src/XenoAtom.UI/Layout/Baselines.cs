// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Layout;

/// <summary>What the visuals on one line need above and below it. So texts of different sizes stand on the same line, also those in buttons.</summary>
internal readonly record struct Baselines(double Above, double Below)
{
    public double Height => Above + Below;

    /// <summary>Gets whether a visual in a row stands on the line of the texts. It does when it has a text and does not want another place.</summary>
    public static bool Has(Visual visual, in SizeHints hints)
        => hints is { Baseline: not null, GrowY: 0 } && !visual.IsCollapsed && visual.GetVerticalAlignment() == VerticalAlignment.Auto;

    public Baselines Add(in SizeHints hints)
        => new(Math.Max(Above, hints.Baseline!.Value), Math.Max(Below, hints.Natural.Height - hints.Baseline.Value));
}

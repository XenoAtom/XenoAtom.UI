// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Layout;

/// <summary>What the visuals on one line need above and below it. So texts of different sizes stand on the same line, also those in buttons.</summary>
internal readonly record struct Baselines
{
    /// <summary>Gets whether one of them has a line.</summary>
    public bool HasLine { get; private init; }

    /// <summary>Gets the distance from the top to the line. It can be negative, because a margin can be.</summary>
    public double Above { get; private init; }

    public double Below { get; private init; }

    public double Height => Math.Max(0, Above + Below);

    /// <summary>Gets whether a visual in a row stands on the line of the texts. It does when it has a text and does not want another place.</summary>
    public static bool Has(Visual visual, in SizeHints hints)
        => hints is { Baseline: not null, GrowY: 0 } && !visual.IsCollapsed && visual.GetVerticalAlignment() == VerticalAlignment.Auto;

    public Baselines Add(in SizeHints hints)
    {
        var above = hints.Baseline!.Value;
        var below = hints.Natural.Height - above;
        return new Baselines { HasLine = true, Above = HasLine ? Math.Max(Above, above) : above, Below = HasLine ? Math.Max(Below, below) : below };
    }
}

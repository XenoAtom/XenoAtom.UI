// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Where a chart says which color belongs to which series.</summary>
public enum ChartLegend
{
    /// <summary>The names stand at the ends of the lines when a <see cref="LineChart"/> is wide enough for it, and above the chart otherwise. One series alone has none.</summary>
    Auto,

    /// <summary>There is none.</summary>
    None,

    /// <summary>The names stand in a row above the chart.</summary>
    Top,

    /// <summary>The names stand at the right side, each beside the end of its line. Bars have no such ends, so theirs stand above the chart.</summary>
    Ends,
}

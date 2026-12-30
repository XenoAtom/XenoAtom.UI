// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>How a <see cref="Splitter"/> has divided its room.</summary>
/// <param name="Length">The length of the first part.</param>
/// <param name="Total">The length of both parts, without the seam. It is 0 when there is nothing to divide.</param>
/// <param name="Min">The shortest length of the first part.</param>
/// <param name="Max">The longest length of the first part.</param>
/// <param name="Seam">The thickness of the seam.</param>
internal readonly record struct SplitterRoom(double Length, double Total, double Min, double Max, double Seam)
{
    /// <summary>Gets whether the parts need more than there is, so they are cut off.</summary>
    public bool IsTooSmall { get; init; }

    /// <summary>Gets whether there is another place for the seam.</summary>
    public bool CanMove => Max > Min;
}

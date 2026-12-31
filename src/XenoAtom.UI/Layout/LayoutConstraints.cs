// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>
/// The room that a visual can have at most. A panel gives it to each visual in it when it asks for the size, and <see cref="Rendering.MeasureContext.Constraints"/> has it.
/// </summary>
/// <param name="MaxWidth">The largest width, or <see cref="double.PositiveInfinity"/>.</param>
/// <param name="MaxHeight">The largest height, or <see cref="double.PositiveInfinity"/>.</param>
public readonly record struct LayoutConstraints(double MaxWidth, double MaxHeight)
{
    /// <summary>Gets constraints without a limit.</summary>
    public static LayoutConstraints Unbounded => new(double.PositiveInfinity, double.PositiveInfinity);

    /// <summary>Creates constraints from a size.</summary>
    /// <param name="size">The room.</param>
    public LayoutConstraints(SizeF64 size) : this(size.Width, size.Height)
    {
    }

    /// <summary>Takes something off each side.</summary>
    /// <param name="insets">What to take off.</param>
    /// <returns>The room that is left, which is never negative.</returns>
    public LayoutConstraints Deflate(InsetsF64 insets)
        => new(Math.Max(0, MaxWidth - insets.Size.Width), Math.Max(0, MaxHeight - insets.Size.Height));
}

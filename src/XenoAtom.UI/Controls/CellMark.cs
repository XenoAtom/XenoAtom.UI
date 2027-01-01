// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A colored frame around some cells of a <see cref="CellGrid"/>, such as those that a formula names, or those that a search has found. See <see cref="CellGrid.Marks"/>.</summary>
/// <remarks>It follows the rows and columns: when some are inserted before it, it is still around the same cells.</remarks>
public sealed class CellMark
{
    private readonly CellPlace _place;

    /// <summary>Initializes a new instance of the <see cref="CellMark"/> class.</summary>
    /// <param name="source">The sheet. The mark is seen while the grid shows this one.</param>
    /// <param name="range">The cells.</param>
    /// <param name="color">The color of the frame.</param>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    public CellMark(CellSource source, CellRange range, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(source);
        (_place, Color) = (new CellPlace(source, range), color);
    }

    /// <summary>Gets the sheet.</summary>
    public CellSource Source => _place.Source;

    /// <summary>Gets where the cells are now. It is empty when all of them have gone.</summary>
    public CellRange Range => _place.Range;

    /// <summary>Gets the color of the frame.</summary>
    public ThemeColor Color { get; }

    /// <summary>Gets whether the frame is dashed.</summary>
    public bool IsDashed { get; init; }

    /// <summary>Gets whether the cells have a light ground of the same color, above what is in them.</summary>
    public bool HasGround { get; init; }

    /// <summary>Gets whether no row and no column has come or gone since it was made.</summary>
    internal bool IsUntouched => _place.IsUntouched;
}

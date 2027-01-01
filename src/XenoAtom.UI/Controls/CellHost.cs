// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Has something above the cells of a <see cref="CellGrid"/>, and is scrolled as the cells below it are. It is as large as their part of the grid.</summary>
internal abstract partial class CellHost : Visual
{
    private protected CellHost(CellSurface surface)
    {
        Surface = surface;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
    }

    public CellSurface Surface { get; }

    /// <summary>Gets or sets which parts of the grid have the cells, or <see langword="null"/> when nobody can see them now, such as while the grid shows another sheet.</summary>
    [Bindable]
    internal partial (CellPartKind Rows, CellPartKind Columns)? Part { get; private set; }

    /// <summary>Gets or sets where it can be seen in the surface.</summary>
    [Bindable]
    internal partial RectF64 SeenPart { get; private protected set; }

    /// <summary>Gets the parts with the cells, where they are in them, and where these can be seen in the surface.</summary>
    public abstract CellHostPlace? FindPlace();

    /// <summary>Takes the parts that have the cells now.</summary>
    public void Update() => Part = FindPlace() is { } place ? (place.Rows.Kind, place.Columns.Kind) : null;

    /// <inheritdoc/>
    internal override ScrollLink? FollowedScroll
    {
        get
        {
            if (Part is not var (rows, columns))
            {
                return null;
            }

            var (x, y) = (columns == CellPartKind.Scrolled ? 1 : 0, rows == CellPartKind.Scrolled ? 1 : 0);
            return x + y > 0 && Surface.Grid.ScrollPart.Scroller is { } scroller ? new ScrollLink(scroller, new SizeF64(x, y), SeenPart) : null;
        }
    }

    /// <summary>Gets whether the surface shows the cells of a source.</summary>
    private protected bool IsShown(CellSource source) => ReferenceEquals(source, Surface.Grid.Source) && ReferenceEquals(source.Rows, Surface.Rows.Axis) && ReferenceEquals(source.Columns, Surface.Columns.Axis);

    /// <summary>Takes where it can be seen.</summary>
    private protected void SetSeen(in CellHostPlace place)
    {
        var width = Surface.Bounds.Width;
        var (start, end) = place.SeenColumns;
        var (left, right) = IsRightToLeft ? (width - end, width - start) : (start, end);
        SeenPart = new RectF64(left, place.SeenRows.Start, right, place.SeenRows.End);
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context) => default;
}

/// <summary>Where the cells are that have something above them.</summary>
/// <param name="Rows">The part with the rows.</param>
/// <param name="Columns">The part with the columns.</param>
/// <param name="Cells">The place of the cells in these parts.</param>
/// <param name="SeenRows">From where to where they can be seen in the surface.</param>
/// <param name="SeenColumns">The same for the columns, from the side where they begin.</param>
internal readonly record struct CellHostPlace(CellPart Rows, CellPart Columns, RectF64 Cells, (double Start, double End) SeenRows, (double Start, double End) SeenColumns);

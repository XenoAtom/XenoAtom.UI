// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Layout;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Controls;

/// <summary>Puts visuals into the cells of a table. A visual can cover several rows and columns.</summary>
/// <remarks>
/// <para>
/// <see cref="Columns"/> and <see cref="Rows"/> say how large the tracks are. One that nobody has declared is <see cref="Track.Auto"/>, so most grids
/// declare only their columns. First the columns get their widths, and then the rows get the heights that the visuals need with these widths: a text with
/// more lines makes its row higher.
/// </para>
/// <para>
/// The first lines of all texts that begin in a row stand on one line, as in an <see cref="HStack"/>. Otherwise a visual stands at the start and at the
/// top of its cell, unless its alignment asks for another place. <see cref="Visual.Grow"/> and <see cref="Visual.Shrink"/> count in both
/// directions. Several visuals can have the same cell, and then the last one is in front.
/// </para>
/// <para>
/// A visual that is not visible takes no part in the size of its tracks. An <see cref="Track.Auto"/> track without anything visible is not there, and
/// takes no spacing either.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// new Grid { ColumnSpacing = 12, RowSpacing = 8 }
///     .Columns(Track.Auto, Track.Share(1))
///     .Cell(0, 0, "Name")
///     .Cell(0, 1, new TextBox())
/// </code>
/// </example>
public sealed partial class Grid : Panel
{
    // It does not keep a visual that has left the grid.
    private readonly ConditionalWeakTable<Visual, StrongBox<GridCell>> _cells = new();
    private int _version;

    /// <summary>Initializes a new instance of the <see cref="Grid"/> class.</summary>
    public Grid() => (ColumnTracks, RowTracks) = ([], []);

    /// <summary>Gets or sets the distance between two columns.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial double ColumnSpacing { get; set; }

    /// <summary>Gets or sets the distance between two rows.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial double RowSpacing { get; set; }

    [Bindable(Kind = PropertyKind.Content)]
    private partial Track[] ColumnTracks { get; set; }

    [Bindable(Kind = PropertyKind.Content)]
    private partial Track[] RowTracks { get; set; }

    [Bindable(Kind = PropertyKind.Content)]
    private partial int CellsVersion { get; set; }

    /// <summary>Says how wide the columns are. This replaces what was said before.</summary>
    /// <param name="tracks">The columns, from the start. Those after them are <see cref="Track.Auto"/>.</param>
    /// <returns>The grid.</returns>
    public Grid Columns(params ReadOnlySpan<Track> tracks)
    {
        ColumnTracks = tracks.ToArray();
        return this;
    }

    /// <summary>Says how high the rows are. This replaces what was said before.</summary>
    /// <param name="tracks">The rows, from the top. Those after them are <see cref="Track.Auto"/>.</param>
    /// <returns>The grid.</returns>
    public Grid Rows(params ReadOnlySpan<Track> tracks)
    {
        RowTracks = tracks.ToArray();
        return this;
    }

    /// <summary>Puts a visual into a cell. One that is in this grid already moves there.</summary>
    /// <param name="row">The row. The first one is 0.</param>
    /// <param name="column">The column. The first one is 0.</param>
    /// <param name="visual">The visual.</param>
    /// <returns>The grid.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="visual"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="row"/> or <paramref name="column"/> is negative or too large.</exception>
    /// <exception cref="ArgumentException"><paramref name="visual"/> is a window, or is around this grid.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="visual"/> is in another visual, or belongs to another app.</exception>
    public Grid Cell(int row, int column, Visual visual) => Cell(row, column, 1, 1, visual);

    /// <summary>Puts a visual into several cells beside each other. One that is in this grid already moves there.</summary>
    /// <param name="row">The first row.</param>
    /// <param name="column">The first column.</param>
    /// <param name="rowSpan">The number of rows.</param>
    /// <param name="columnSpan">The number of columns.</param>
    /// <param name="visual">The visual.</param>
    /// <returns>The grid.</returns>
    /// <remarks>
    /// When the visual needs more than its tracks have, those with a <see cref="Track.Share"/> get larger, or else all that are
    /// <see cref="Track.Auto"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="visual"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="row"/> or <paramref name="column"/> is negative, <paramref name="rowSpan"/> or <paramref name="columnSpan"/> is less than 1, or the
    /// last row or column is too large.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="visual"/> is a window, or is around this grid.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="visual"/> is in another visual, or belongs to another app.</exception>
    public Grid Cell(int row, int column, int rowSpan, int columnSpan, Visual visual)
    {
        ArgumentNullException.ThrowIfNull(visual);
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfLessThan(rowSpan, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(columnSpan, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(row, Array.MaxLength - rowSpan);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(column, Array.MaxLength - columnSpan);
        VerifyAccess();
        if (!ReferenceEquals(visual.Parent, this))
        {
            Add(visual);
        }

        _cells.GetOrCreateValue(visual).Value = new GridCell(row, column, rowSpan, columnSpan);
        CellsVersion = ++_version;
        return this;
    }

    /// <summary>Gets the cell of a visual. One that came with <see cref="Panel.Add"/> is in the first cell.</summary>
    internal GridCell GetCell(Visual visual)
    {
        _ = CellsVersion;
        return _cells.TryGetValue(visual, out var cell) ? cell.Value : new GridCell(0, 0, 1, 1);
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var padding = context.Round(Padding);
        using var layout = new GridLayout(new ChildSizes(context), this, ColumnTracks, RowTracks);
        return layout.Calculate(context.Constraints.Deflate(padding)).Inflate(padding);
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var area = context.Bounds.Deflate(context.Round(Padding));
        using var layout = new GridLayout(new ChildSizes(context), this, ColumnTracks, RowTracks);
        layout.Calculate(new LayoutConstraints(area.Size));
        var children = Children;
        for (var i = 0; i < children.Length; i++)
        {
            context.Arrange(children[i], layout.GetPlace(i).Offset(new SizeF64(area.Left, area.Top)));
        }
    }
}

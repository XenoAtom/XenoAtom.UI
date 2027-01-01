// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A part of a <see cref="CellGrid"/> that goes together when it is scrolled, such as the titles of the rows, or the cells of the rows that stay. It has the tiles near the view.</summary>
internal sealed partial class CellPane : Visual
{
    public const int RowNumbersSlot = (int)CellArea.ColumnOutlines + 1;

    public const int ColumnNumbersSlot = RowNumbersSlot + 1;

    public const int SlotCount = ColumnNumbersSlot + 1;

    private readonly CellSurface _surface;
    private readonly List<CellTile> _tiles = [];
    private readonly CellCover? _cover;
    private readonly CellReader? _reader;

    public CellPane(CellSurface surface, CellPart rows, CellPart columns)
    {
        (_surface, RowPart, ColumnPart) = (surface, rows, columns);
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        if (Area is CellArea.Cells or CellArea.ColumnTitles or CellArea.RowTitles)
        {
            AddChild(_cover = new CellCover(this, surface));
        }

        if (Area == CellArea.Cells)
        {
            AddChild(_reader = new CellReader(this, surface));
        }
    }

    public CellPart RowPart { get; }

    public CellPart ColumnPart { get; }

    public ReadOnlySpan<CellTile> Tiles => System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_tiles);

    public CellArea Area => GetArea(RowPart.Kind, ColumnPart.Kind);

    /// <summary>Gets what stands for the active cell, when it is here.</summary>
    public Visual? ActiveCell => _reader is { Active: not null } reader ? reader.Cell : null;

    /// <summary>Gets what the cells of a row and a column of two parts are.</summary>
    public static CellArea GetArea(CellPartKind rows, CellPartKind columns) => (rows, columns) switch
    {
        (CellPartKind.Titles, CellPartKind.Titles) => CellArea.Corner,
        (CellPartKind.Outlines, CellPartKind.Outlines) => CellArea.None,
        (_, CellPartKind.Outlines) => CellArea.RowOutlines,
        (CellPartKind.Outlines, _) => CellArea.ColumnOutlines,
        (CellPartKind.Titles, _) => CellArea.ColumnTitles,
        (_, CellPartKind.Titles) => CellArea.RowTitles,
        _ => CellArea.Cells,
    };

    /// <summary>Gets a number for what it shows. All parts with the same one have the same source.</summary>
    public int Slot => (RowPart.Kind, ColumnPart.Kind) switch
    {
        (CellPartKind.Titles, CellPartKind.Outlines) => RowNumbersSlot,
        (CellPartKind.Outlines, CellPartKind.Titles) => ColumnNumbersSlot,
        _ => (int)Area,
    };

    /// <summary>Gets or sets what it shows.</summary>
    public CellSource? Source { get; private set; }

    /// <summary>Gets a list for the tile that is drawn now.</summary>
    public List<CellRange> Merges => _surface.Merges;

    /// <summary>Gets or sets how wide a # is in the look of the last number that had no room.</summary>
    public (ThemeText Look, double Width) HashWidth { get; set; }

    /// <summary>Gets whether there are lines between the cells. Titles always have them, and groups never.</summary>
    public bool ShowsLines => Area is CellArea.Cells ? _surface.Grid.ShowsLines : Area is CellArea.ColumnTitles or CellArea.RowTitles or CellArea.Corner;

    /// <summary>Gets a number that changes when all tiles have to be drawn again.</summary>
    [Bindable]
    internal partial int LookVersion { get; private set; }

    /// <summary>Gets or sets where it is seen in the surface.</summary>
    [Bindable]
    internal partial RectF64 SeenPart { get; set; }

    /// <inheritdoc/>
    internal override ScrollLink? FollowedScroll
    {
        get
        {
            var (x, y) = (ColumnPart.Kind == CellPartKind.Scrolled ? 1 : 0, RowPart.Kind == CellPartKind.Scrolled ? 1 : 0);
            return x + y > 0 && _surface.Grid.ScrollPart.Scroller is { } scroller ? new ScrollLink(scroller, new SizeF64(x, y), SeenPart) : null;
        }
    }

    /// <summary>Gets whether the columns on the other side of the line at the columns that stay are the next ones, and not some that were scrolled there.</summary>
    public bool GoesOnBeyondEdge => ColumnPart.Kind == CellPartKind.Start ? _surface.Joins.AtStart : _surface.Joins.AtEnd;

    /// <summary>Another cell waits for its content, or one no longer does.</summary>
    public void OnWaiting() => _surface.Loader.Post();

    /// <summary>Gets whether a cell that is not here could not be loaded.</summary>
    public bool HasFailed(CellPosition cell) => _surface.Loader.HasFailed(Source!, cell);

    /// <summary>Takes what it shows.</summary>
    /// <returns>Whether it is another source.</returns>
    public bool SetSource(CellSource source)
    {
        if (ReferenceEquals(source, Source))
        {
            return false;
        }

        (Source, LookVersion) = (source, Bind.LookVersion.Peek() + 1);
        return true;
    }

    /// <summary>Makes a tile for each block of rows and columns.</summary>
    public void UpdateTiles()
    {
        for (var i = _tiles.Count - 1; i >= 0; i--)
        {
            var tile = _tiles[i];
            if (!RowPart.Blocks.Contains(tile.Rows) || !ColumnPart.Blocks.Contains(tile.Columns))
            {
                _tiles.RemoveAt(i);
                RemoveChild(tile);
                if (tile.IsWaiting)
                {
                    OnWaiting();
                }
            }
        }

        foreach (var rows in RowPart.Blocks)
        {
            foreach (var columns in ColumnPart.Blocks)
            {
                if (!HasTile(rows, columns))
                {
                    var tile = new CellTile(this, rows, columns);
                    // What is selected stays above all cells.
                    InsertChild(_tiles.Count, tile);
                    _tiles.Add(tile);
                }
            }
        }
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context) => default;

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        (_, _) = (_surface.PlacesVersion, Children.Length);
        foreach (var tile in _tiles)
        {
            context.Arrange(tile, RectF64.FromSize(tile.Columns.Start, tile.Rows.Start, tile.Columns.Length, tile.Rows.Length), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        if (_cover is not null)
        {
            context.Arrange(_cover, _cover.GetPlace(), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        if (_reader is not null)
        {
            context.Arrange(_reader, _reader.GetPlace(), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
    }

    private bool HasTile(CellBlock rows, CellBlock columns)
    {
        foreach (var tile in _tiles)
        {
            if (ReferenceEquals(tile.Rows, rows) && ReferenceEquals(tile.Columns, columns))
            {
                return true;
            }
        }

        return false;
    }
}

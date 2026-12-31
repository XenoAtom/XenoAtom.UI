// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI;

/// <summary>What the lines of tiles depend on, in units.</summary>
/// <param name="TileWidth">The least width of a tile.</param>
/// <param name="Spacing">The room between two tiles.</param>
/// <param name="RowHeight">The height of a line, or <see cref="double.NaN"/>.</param>
/// <param name="Shape">What tells the shape of an item, or <see langword="null"/> when all tiles are equally wide.</param>
internal readonly record struct TileSettings(double TileWidth, double Spacing, double RowHeight, Delegate? Shape);

/// <summary>What the lines of tiles need to know of the items.</summary>
internal interface ITileItems
{
    /// <summary>Gets the header of the group of an item, and the end of the group, or <see langword="null"/> without groups.</summary>
    (int First, int End)? FindGroup(int index);

    /// <summary>Gets how much wider than high an item is.</summary>
    double GetShape(int index);
}

/// <summary>
/// The lines of a list of tiles. Either all tiles have the same size, or each line has its own height, so that tiles of different shapes fill it from side to side. The header of a group has
/// a line of its own.
/// </summary>
/// <remarks>
/// All tiles of the same size are as high as the highest one that was measured. So the place of each item is known without its neighbors, and nothing moves while somebody scrolls. The lines
/// are found again after a change, which costs some microseconds for 100,000 items.
/// </remarks>
internal sealed class TileLines(ITileItems items) : ItemLayout
{
    // Tiles for somebody who asks how wide the list would like to be.
    private const int NaturalColumns = 4;

    // The height of a line of different shapes when the app wants no other one.
    private const double WallHeight = 180;

    // A picture that is much longer than high would be a thread, or push all others away.
    private const double LeastShape = .4;
    private const double MostShape = 4;

    private readonly List<Line> _lines = [];
    private TileSettings _settings;
    private double _scale = 1;
    private double _wanted = double.NaN;
    private int _count;
    private bool _areLinesOld = true;
    private int _version;
    private bool _hasEstimate;
    private long _total;

    // In pixels.
    private int _width;
    private int _gap;
    private int _tileWidth;
    private int _columns = 1;

    private Learned _tile;
    private Learned _header;

    /// <inheritdoc/>
    public override int Count => _count;

    /// <inheritdoc/>
    public override int Estimate => GetTileHeight();

    /// <inheritdoc/>
    public override bool HasEstimate => _hasEstimate;

    /// <inheritdoc/>
    public override bool HasSides => true;

    /// <inheritdoc/>
    public override long Total
    {
        get
        {
            FindLines();
            return _total;
        }
    }

    /// <inheritdoc/>
    public override int Version
    {
        get
        {
            FindLines();
            return _version;
        }
    }

    private bool IsWall => _settings.Shape is not null;

    /// <inheritdoc/>
    public override bool IsFixedHeight => IsWall || _settings.RowHeight > 0;

    /// <inheritdoc/>
    public override void Configure(in TileSettings settings, double scale)
    {
        (_settings, _scale, _areLinesOld) = (settings, scale, true);
        SetWidth(_wanted);
    }

    /// <inheritdoc/>
    public override void SetWidth(double width)
    {
        _wanted = width;
        _gap = (int)Math.Round(Math.Max(0, _settings.Spacing) * _scale);
        var least = Math.Max(1, (int)Math.Round(_settings.TileWidth * _scale));
        _width = double.IsPositiveInfinity(width) ? (NaturalColumns * (least + _gap)) - _gap : double.IsNaN(width) ? 0 : (int)Math.Round(width * _scale);
        _columns = Math.Max(1, (int)(((long)_width + _gap) / (least + _gap)));
        _tileWidth = Math.Max(0, (_width - ((_columns - 1) * _gap)) / _columns);
        _areLinesOld = true;
    }

    /// <inheritdoc/>
    public override double GetWanted(double width) => _width / _scale;

    /// <inheritdoc/>
    public override void Reset(int count, int estimate = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        (_count, _areLinesOld) = (count, true);
        _tile.Forget();
        _header.Forget();
    }

    /// <inheritdoc/>
    public override void StartFrom(ItemLayout other, ReadOnlySpan<ItemRow> rows)
    {
        var lines = (TileLines)other;
        (_tile, _header, _hasEstimate, _areLinesOld) = (lines._tile, lines._header, lines._hasEstimate, true);
        _tile.Forget();
        _header.Forget();
    }

    /// <inheritdoc/>
    public override void Insert(int index, int count)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)index, (uint)Count, nameof(index));
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        _count = checked(_count + count);
        _areLinesOld = true;
    }

    /// <inheritdoc/>
    public override void Remove(int index, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, Count - index);
        _count -= count;
        _areLinesOld = true;
    }

    /// <inheritdoc/>
    public override void Replace() => _areLinesOld |= IsWall;

    /// <inheritdoc/>
    public override long GetTop(int index)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)index, (uint)Count, nameof(index));
        FindLines();
        return index == Count ? _total : _lines[FindLine(index)].Top;
    }

    /// <inheritdoc/>
    public override int GetHeight(int index)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)Count, nameof(index));
        FindLines();
        return _lines[FindLine(index)].Height;
    }

    /// <inheritdoc/>
    public override bool IsKnown(int index)
    {
        FindLines();
        return _lines[FindLine(index)].Kind == LineKind.Header ? _header.IsKnown : IsFixedHeight || _tile.IsKnown;
    }

    /// <inheritdoc/>
    public override int Find(long y)
    {
        FindLines();
        if (_lines.Count == 0)
        {
            return -1;
        }

        var (start, end) = (0, _lines.Count - 1);
        while (start < end)
        {
            var middle = (start + end + 1) / 2;
            (start, end) = _lines[middle].Top <= y ? (middle, end) : (start, middle - 1);
        }

        return _lines[start].First;
    }

    /// <inheritdoc/>
    public override (int First, int Last) GetLine(int index)
    {
        FindLines();
        var line = FindLine(index);
        return (_lines[line].First, GetEnd(line) - 1);
    }

    /// <inheritdoc/>
    public override (int First, int Last) GetTouched(int line, int left, int right)
    {
        var (first, last) = GetLine(line);
        while (first <= last && GetSide(first) is var side && side.Left + side.Width <= left)
        {
            first++;
        }

        while (last >= first && GetSide(last).Left > right)
        {
            last--;
        }

        return (first, last);
    }

    /// <inheritdoc/>
    public override (int Left, int Width) GetSide(int index)
    {
        FindLines();
        var place = FindLine(index);
        var line = _lines[place];
        if (line.Kind == LineKind.Header)
        {
            return (0, _width);
        }

        if (!IsWall)
        {
            return (GetLeft(index - line.First), _tileWidth);
        }

        var (all, before, end) = (0d, 0d, GetEnd(place));
        for (var i = line.First; i < end; i++)
        {
            before = i == index ? all : before;
            all += GetShape(i);
        }

        var gaps = (index - line.First) * _gap;
        var height = line.Kind == LineKind.Full ? (_width - ((end - line.First - 1) * _gap)) / all : line.Height;
        var left = (int)Math.Round(before * height);
        return (left + gaps, Math.Max(1, Math.Min((int)Math.Round((before + GetShape(index)) * height) - left, _width)));
    }

    /// <inheritdoc/>
    public override bool WouldChange(ItemRow row, int index, int height)
        => row.IsHeader ? _header.WouldChange(height) : !IsFixedHeight && (_tile.WouldChange(height) || HasGotLower(row, index, height));

    /// <inheritdoc/>
    public override void Measured(ItemRow row, int index, int height)
    {
        _hasEstimate = true;
        if (row.IsHeader)
        {
            _areLinesOld |= _header.Take(height, isLower: false);
        }
        else if (!IsFixedHeight)
        {
            _areLinesOld |= _tile.Take(height, HasGotLower(row, index, height));
            if (row is TileRow tile)
            {
                tile.Measured = (index, _tileWidth, height);
            }
        }
    }

    /// <inheritdoc/>
    public override void Improve()
    {
        _areLinesOld |= _tile.EndPass();
        _areLinesOld |= _header.EndPass();
    }

    /// <inheritdoc/>
    public override (long Top, int Left)? GetCell(int place)
    {
        FindLines();
        return IsWall || _lines.Count == 0 || _lines[0].Kind == LineKind.Header ? null : ((long)(place / _columns) * (GetTileHeight() + _gap), GetLeft(place % _columns));
    }

    // What does not divide evenly goes between the tiles, so that all of them have one width and the last one ends at the edge.
    private int GetLeft(int column) => _columns > 1 ? (int)((long)column * (_width - _tileWidth) / (_columns - 1)) : 0;

    // The app shows less in the same tile now. So the others can be lower too, and those that are not in view do not count any more.
    private bool HasGotLower(ItemRow row, int index, int height)
        => row is TileRow { Measured: var last } && last.Index == index && last.Width == _tileWidth && height < last.Height;

    private int GetTileHeight() => _settings.RowHeight > 0 ? Math.Max(1, (int)Math.Round(_settings.RowHeight * _scale))
        : IsWall ? (int)Math.Round(WallHeight * _scale)
        : _tile.Height > 0 ? _tile.Height
        : Math.Max(1, _tileWidth);

    private double GetShape(int index) => items.GetShape(index) is > 0 and var shape ? Math.Clamp(shape, LeastShape, MostShape) : 1;

    private int GetEnd(int line) => line + 1 < _lines.Count ? _lines[line + 1].First : Count;

    private int FindLine(int index)
    {
        var lines = CollectionsMarshal.AsSpan(_lines);
        var (start, end) = (0, lines.Length - 1);
        while (start < end)
        {
            var middle = (start + end + 1) / 2;
            (start, end) = lines[middle].First <= index ? (middle, end) : (start, middle - 1);
        }

        return start;
    }

    /// <summary>Finds the lines when something has changed.</summary>
    private void FindLines()
    {
        if (!_areLinesOld)
        {
            return;
        }

        _areLinesOld = false;
        _version++;
        _lines.Clear();
        _total = 0;
        for (var index = 0; index < _count;)
        {
            var end = _count;
            if (items.FindGroup(index) is var (header, last))
            {
                end = Math.Clamp(last, index + 1, _count);
                if (header == index)
                {
                    Add(index++, Math.Max(1, _header.Height), LineKind.Header);
                }
            }

            if (IsWall)
            {
                AddWall(index, end);
            }
            else
            {
                for (var height = GetTileHeight(); index < end; index += _columns)
                {
                    Add(index, height, LineKind.Tiles);
                }
            }

            index = end;
        }

        // There is no room after the last one.
        _total = Math.Max(0, _total - _gap);
    }

    private void Add(int first, int height, LineKind kind)
    {
        _lines.Add(new Line(first, height, _total, kind));
        _total += height + _gap;
    }

    /// <summary>Fills each line from side to side, with a height near the wanted one.</summary>
    private void AddWall(int first, int end)
    {
        double wanted = GetTileHeight();
        var sum = 0d;
        for (var index = first; index < end; index++)
        {
            var (shape, others) = (GetShape(index), index - first);
            var room = Math.Max(1, _width - (others * _gap));
            if ((sum + shape) * wanted < room)
            {
                sum += shape;
                continue;
            }

            // It is full with this one, or without it when that is nearer to what is wanted.
            var (with, without) = (room / (sum + shape), others > 0 ? (room + _gap) / sum : double.PositiveInfinity);
            if (without / wanted < wanted / with)
            {
                Add(first, Math.Max(1, (int)Math.Round(without)), LineKind.Full);
                (first, sum) = (index, 0);
                index--;
            }
            else
            {
                Add(first, Math.Max(1, (int)Math.Round(with)), LineKind.Full);
                (first, sum) = (index + 1, 0);
            }
        }

        if (first < end)
        {
            Add(first, (int)wanted, LineKind.Tiles);
        }
    }

    private enum LineKind
    {
        Tiles,
        Header,

        /// <summary>Tiles of different shapes that go from side to side.</summary>
        Full,
    }

    private readonly record struct Line(int First, int Height, long Top, LineKind Kind);

    /// <summary>The height of all tiles or of all headers: that of the highest one that was measured.</summary>
    private struct Learned
    {
        private int _highest;
        private bool _isLower;

        public int Height { get; private set; }

        public bool IsKnown { get; private set; }

        /// <summary>The height is only expected from now on.</summary>
        public void Forget() => (IsKnown, _isLower, _highest) = (false, false, 0);

        public readonly bool WouldChange(int height) => IsKnown ? height > Height : height != Height;

        public bool Take(int height, bool isLower)
        {
            var old = Height;
            Height = IsKnown ? Math.Max(Height, height) : height;
            (IsKnown, _isLower, _highest) = (true, _isLower || isLower, Math.Max(_highest, height));
            return Height != old;
        }

        /// <summary>All rows were measured.</summary>
        public bool EndPass()
        {
            var old = Height;
            Height = _isLower ? _highest : Height;
            (_isLower, _highest) = (false, 0);
            return Height != old;
        }
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>The rows or the columns of a <see cref="CellGrid"/> as they are on the screen: their parts, and their edges at whole pixels.</summary>
internal sealed class CellLines
{
    // The smallest room in which the others can still be scrolled beside those that stay.
    private const double RoomToScroll = 60;

    private readonly CellPart[] _parts;
    private double _zoom = 1;
    private double _scale = 1;
    private long _changes = -1;
    private long _titleChanges = -1;
    private (int Count, int CountAtEnd, CellAxis? Titles, CellAxis? Outlines, int Levels, double Viewport) _last;

    // The line that the hand makes larger or smaller. Its axis hears of it when the hand lets go.
    private (int Line, double Size)? _held;
    private bool _isHeldNew;

    // The first line in view, and how much of it is scrolled away. Before there is a view nothing keeps its place.
    private (int Line, double Inside)? _anchor;

    // How far the lines were scrolled then.
    private double _seen;

    public CellLines() => _parts = [new(this, CellPartKind.Titles), new(this, CellPartKind.Start), new(this, CellPartKind.Scrolled), new(this, CellPartKind.End), new(this, CellPartKind.Outlines)];

    public CellAxis? Axis { get; private set; }

    public ReadOnlySpan<CellPart> Parts => _parts;

    public CellPart Scrolled => _parts[(int)CellPartKind.Scrolled];

    /// <summary>Gets the length of all: the levels of the groups, the titles, and all lines.</summary>
    public double Extent => _parts[0].Length + _parts[1].Length + _parts[2].Length + _parts[3].Length + _parts[4].Length;

    /// <summary>Gets how long the view of the lines is that are scrolled.</summary>
    public double ScrolledView => Math.Max(0, Scrolled.Seen.End - Scrolled.Seen.Start);

    /// <summary>Gets the lines from which on the content can have changed because they have another index, or the largest number.</summary>
    public int FirstMoved { get; private set; }

    /// <summary>Gets how far the lines were scrolled at the last update.</summary>
    public double Seen => _seen;

    /// <summary>Gives a line another size until the hand lets go.</summary>
    public void Hold((int Line, double Size)? held) => (_held, _isHeldNew) = (held, true);

    /// <summary>Gets where a line starts, at a whole pixel.</summary>
    public double GetEdge(CellAxis axis, int line)
    {
        var start = axis.GetStart(line);
        if (_held is var (held, size) && line > held && ReferenceEquals(axis, Axis))
        {
            start += size - axis.GetSize(held);
        }

        return Visual.Round(start * _zoom, _scale);
    }

    /// <summary>Gets the line at a place.</summary>
    public int Find(CellAxis axis, double edge)
    {
        var place = edge / _zoom;
        if (_held is var (held, size) && ReferenceEquals(axis, Axis) && axis.GetStart(held) is var start && place >= start)
        {
            if (place < start + size)
            {
                return held;
            }

            place -= size - axis.GetSize(held);
        }

        var line = axis.Find(place);

        // The edges are at whole pixels, so the next line can begin a bit before its place.
        while (line >= 0 && line + 1 < axis.Count && GetEdge(axis, line + 1) <= edge && axis.Find(axis.GetStart(line + 1)) is var next && next > line)
        {
            line = next;
        }

        return line;
    }

    /// <summary>Gets a size on the screen in units of the axis.</summary>
    public double GetUnits(double size) => size / _zoom;

    /// <summary>Takes the lines as they are now.</summary>
    /// <param name="axis">The rows or the columns.</param>
    /// <param name="titles">The lines of the titles in this direction, or <see langword="null"/>.</param>
    /// <param name="outlines">The levels of the groups of the other direction, or <see langword="null"/>.</param>
    /// <param name="count">How many stay at the start.</param>
    /// <param name="countAtEnd">How many stay at the end.</param>
    /// <param name="viewport">The length of the view, with everything that stays.</param>
    /// <param name="zoom">How large a unit of the axis is.</param>
    /// <param name="scale">The pixels for a unit.</param>
    /// <param name="shift">How far the lines have gone that the user sees, because something before them has changed.</param>
    /// <returns>Whether something is another one.</returns>
    public bool Sync(CellAxis axis, CellAxis? titles, CellAxis? outlines, int count, int countAtEnd, double viewport, double zoom, double scale, out double shift)
    {
        shift = 0;
        FirstMoved = int.MaxValue;
        var isOtherAxis = !ReferenceEquals(axis, Axis);
        _changes = isOtherAxis ? -1 : _changes;
        var isKnown = axis.TryGetChanges(ref _changes, out var changes);
        _titleChanges = ReferenceEquals(titles, _last.Titles) ? _titleChanges : -1;
        var areTitlesKnown = true;
        ReadOnlySpan<CellAxisChange> titleChanges = default;
        if (titles is not null)
        {
            areTitlesKnown = titles.TryGetChanges(ref _titleChanges, out titleChanges);
        }

        var last = (count, countAtEnd, titles, outlines, outlines?.Count ?? 0, viewport);
        if (isKnown && changes.IsEmpty && areTitlesKnown && titleChanges.IsEmpty && last == _last && zoom == _zoom && scale == _scale && !_isHeldNew)
        {
            return false;
        }

        (Axis, _last, _zoom, _scale, _isHeldNew) = (axis, last, zoom, scale, false);
        var anchor = isOtherAxis ? 0 : _anchor?.Line ?? 0;
        FirstMoved = isKnown ? int.MaxValue : 0;
        foreach (ref readonly var change in changes)
        {
            if (change.Kind != CellAxisChangeKind.Size)
            {
                // What comes directly before the first line in view is seen.
                var isSeen = change.Kind == CellAxisChangeKind.Insert && change.First == anchor;
                FirstMoved = Math.Min(FirstMoved, change.Kind == CellAxisChangeKind.Move ? Math.Min(change.First, change.NewIndex) : change.First);
                anchor = isSeen ? anchor : change.Map(anchor) is >= 0 and var line ? line : change.First;
            }
        }

        // Without room beside them nobody could reach the others.
        var all = axis.Count;
        count = Math.Clamp(count, 0, all);
        countAtEnd = Math.Clamp(countAtEnd, 0, all - count);
        var room = viewport - (titles is null ? 0 : Visual.Round(titles.Length * zoom, scale)) - (outlines is null ? 0 : Visual.Round(outlines.Length * zoom, scale)) - RoomToScroll;
        if (GetEdge(axis, all) > room + RoomToScroll)
        {
            countAtEnd = countAtEnd > 0 && GetEdge(axis, all) - GetEdge(axis, all - countAtEnd) + GetEdge(axis, count) > room ? 0 : countAtEnd;
            count = GetEdge(axis, count) > room ? 0 : count;
        }

        _parts[0].Set(titles ?? axis, 0, titles?.Count ?? 0);
        _parts[4].Set(outlines ?? axis, 0, outlines?.Count ?? 0);
        _parts[1].Set(axis, 0, count);
        _parts[2].Set(axis, count, all - countAtEnd);
        _parts[3].Set(axis, all - countAtEnd, all);
        var titlesAt = _parts[4].Length;
        var cellsAt = titlesAt + _parts[0].Length;
        var (before, atEnd) = (cellsAt + _parts[1].Length, _parts[3].Length);
        var end = Math.Max(before, Math.Min(viewport - atEnd, before + Scrolled.Length));
        (_parts[0].Place, _parts[1].Place) = (titlesAt, cellsAt);
        (_parts[2].Place, _parts[3].Place) = (before, end);
        _parts[4].Seen = (0, Math.Min(viewport, titlesAt));
        _parts[0].Seen = (titlesAt, Math.Min(viewport, cellsAt));
        _parts[1].Seen = (cellsAt, Math.Min(viewport, before));
        _parts[2].Seen = (before, end);
        _parts[3].Seen = (end, Math.Min(viewport, end + atEnd));
        if (!isOtherAxis && all > 0 && _anchor is { Inside: var inside })
        {
            shift = Scrolled.GetPlace(Math.Clamp(anchor, 0, all - 1)) + inside - _seen;
        }

        return true;
    }

    /// <summary>Makes the blocks near the view.</summary>
    /// <param name="seen">How far the lines are scrolled now.</param>
    /// <param name="target">How far they go.</param>
    /// <param name="isOther">What <see cref="Sync"/> has said.</param>
    /// <param name="ahead">How many blocks outside of the view can be made now. It is less than 0 when one is missing after this.</param>
    /// <param name="hasOtherBlocks">Becomes true when there are more or fewer blocks.</param>
    /// <returns>Whether a block has another place or length.</returns>
    public bool Update(double seen, double target, bool isOther, ref int ahead, ref bool hasOtherBlocks)
    {
        var (isElsewhere, view) = (false, ScrolledView);
        foreach (var part in _parts)
        {
            // On a short way the lines at its end are made too. On a long one the view follows from frame to frame.
            var isNear = Math.Abs(seen - target) < 3 * view;
            isElsewhere |= part.Kind != CellPartKind.Scrolled
                ? part.Update(0, part.Seen.End - part.Seen.Start, 0, isOther, ref ahead, ref hasOtherBlocks)
                : part.Update(isNear ? Math.Min(seen, target) : seen, (isNear ? Math.Max(seen, target) : seen) + view, view / 2, isOther, ref ahead, ref hasOtherBlocks);
        }

        (_seen, _anchor) = (seen, null);
        if (Scrolled.Count > 0 && view > 0)
        {
            var line = Math.Max(0, Scrolled.Find(seen));
            _anchor = (line, seen - Scrolled.GetPlace(line));
        }

        return isElsewhere;
    }

    /// <summary>Gets from which offset to which one there is something to see.</summary>
    public (double Start, double End) GetMade(double seen)
    {
        var (start, end) = Scrolled.GetMade(seen);
        return (start, end + _last.Viewport - ScrolledView);
    }

    /// <summary>Gets the place of the nearest line, for a pointer that has gone over the edge.</summary>
    /// <param name="place">The place, from the side where the lines begin.</param>
    /// <param name="offset">How far the lines are scrolled.</param>
    /// <param name="max">How far they can be scrolled.</param>
    /// <param name="isFromScrolled">Whether the pointer comes from the lines that are scrolled. It stays there until their end has come.</param>
    public double Clamp(double place, double offset, double max, bool isFromScrolled)
    {
        const double Bit = .01;
        var (start, end) = Scrolled.Seen;
        place = isFromScrolled && place < start && offset > 0 ? start : isFromScrolled && place >= end && offset < max ? end - Bit : place;
        var last = _parts[3].Count > 0 ? _parts[3].Seen.End : Math.Min(end, start + Scrolled.Length - offset);
        return Math.Max(_parts[1].Seen.Start, Math.Min(place, last - Bit));
    }

    /// <summary>Finds the part and the line at a place of the surface.</summary>
    /// <param name="place">The place, from the side where the lines begin.</param>
    /// <param name="offset">How far the lines are scrolled.</param>
    /// <returns>The part, the line, and the place in the part, or <see langword="null"/>.</returns>
    public (CellPart Part, int Line, double Inside)? HitTest(double place, double offset)
    {
        foreach (var part in _parts)
        {
            if (place >= part.Seen.Start && place < part.Seen.End && part.Count > 0)
            {
                var inside = place - part.Place + (part.Kind == CellPartKind.Scrolled ? offset : 0);
                return inside < part.Length && part.Find(inside) is >= 0 and var line ? (part, line, inside) : null;
            }
        }

        return null;
    }
}

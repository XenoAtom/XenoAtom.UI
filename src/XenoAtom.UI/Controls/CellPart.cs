// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Which rows or columns of a <see cref="CellGrid"/> go together.</summary>
internal enum CellPartKind
{
    /// <summary>The titles before the cells.</summary>
    Titles,

    /// <summary>Those that stay at the start.</summary>
    Start,

    /// <summary>Those that are scrolled.</summary>
    Scrolled,

    /// <summary>Those that stay at the end.</summary>
    End,

    /// <summary>The levels of the groups, before the titles.</summary>
    Outlines,
}

/// <summary>Some rows or columns of a <see cref="CellGrid"/> that go together, in one direction, and the blocks of them near the view.</summary>
internal sealed class CellPart(CellLines owner, CellPartKind kind)
{
    private readonly List<CellBlock> _blocks = [];
    private int _slots;

    public CellPartKind Kind => kind;

    /// <summary>Gets whether these are rows or columns of the cells, and not of what is beside them.</summary>
    public bool HasCells => kind is CellPartKind.Start or CellPartKind.Scrolled or CellPartKind.End;

    /// <summary>Gets the rows or the columns. Those of the titles and of the groups are others.</summary>
    public CellAxis Axis { get; private set; } = null!;

    /// <summary>Gets the number of the first line, when only those count that are not hidden.</summary>
    public int FirstNumber { get; private set; }

    /// <summary>Gets how many lines it has that are not hidden.</summary>
    public int Count { get; private set; }

    /// <summary>Gets the length of all its lines.</summary>
    public double Length { get; private set; }

    /// <summary>Gets where it is in the surface while nothing is scrolled.</summary>
    public double Place { get; set; }

    /// <summary>Gets where it is seen in the surface.</summary>
    public (double Start, double End) Seen { get; set; }

    public List<CellBlock> Blocks => _blocks;

    /// <summary>Gets where the part begins in its axis.</summary>
    public double Base { get; private set; }

    /// <summary>Takes its lines.</summary>
    /// <param name="axis">The axis.</param>
    /// <param name="first">The first line.</param>
    /// <param name="end">The one after the last one.</param>
    public void Set(CellAxis axis, int first, int end)
    {
        (Axis, FirstNumber) = (axis, axis.CountVisibleBefore(first));
        Count = axis.CountVisibleBefore(end) - FirstNumber;
        Base = owner.GetEdge(axis, first);
        Length = owner.GetEdge(axis, end) - Base;
    }

    /// <summary>Gets where a line starts in this part, also one of another part.</summary>
    public double GetPlace(int line) => owner.GetEdge(Axis, line) - Base;

    /// <summary>Gets the line at a place in this part.</summary>
    public int Find(double place) => owner.Find(Axis, place + Base);

    /// <summary>Makes the blocks that are near the view.</summary>
    /// <param name="from">Where the view begins in this part.</param>
    /// <param name="to">Where it ends.</param>
    /// <param name="room">How much more there should be at both sides.</param>
    /// <param name="isOther">Whether lines have changed, so that all blocks are read again.</param>
    /// <param name="ahead">How many blocks outside of the view can be made now. It is less than 0 when one is missing after this.</param>
    /// <param name="hasOtherBlocks">Becomes true when there are more or fewer blocks.</param>
    /// <returns>Whether a block has another place or length.</returns>
    public bool Update(double from, double to, double room, bool isOther, ref int ahead, ref bool hasOtherBlocks)
    {
        var isEmpty = Count == 0 || Length <= 0 || to <= from;
        var (first, last) = isEmpty ? (0, -1) : (GetBlock(from - room), GetBlock(to + room));
        var (firstSeen, lastSeen) = isEmpty ? (0, -1) : (GetBlock(from), GetBlock(to));
        var (isElsewhere, most) = (false, last - first + 1);

        // Blocks far away stay until they are needed elsewhere, so nothing comes and goes while somebody scrolls.
        var hasTooMany = _blocks.Count > most + Math.Max(2, most / 2);
        for (var i = _blocks.Count - 1; i >= 0; i--)
        {
            var block = _blocks[i];
            var isGone = block.Number * CellBlock.Size >= Count || most == 0;
            if (isGone || (hasTooMany && (block.Number < first || block.Number > last)))
            {
                _blocks.RemoveAt(i);
                hasOtherBlocks = isElsewhere = true;
            }
            else if (isOther)
            {
                isElsewhere |= block.Update(this, block.Number);
            }
        }

        // Those in view come first, and after them the next ones at both ends.
        for (var i = 0; i < most; i++)
        {
            var seen = lastSeen - firstSeen + 1;
            var number = i < seen ? firstSeen + i : i - seen < last - lastSeen ? lastSeen + 1 + i - seen : firstSeen - 1 - (i - seen - (last - lastSeen));
            if (FindBlock(number) is not null)
            {
                continue;
            }

            if (i >= seen && --ahead < 0)
            {
                break;
            }

            if (TakeFarthest(first, last) is not { } block)
            {
                _blocks.Add(block = new CellBlock(_slots++));
                hasOtherBlocks = true;
            }

            _ = block.Update(this, number);
            isElsewhere = true;
        }

        return isElsewhere;
    }

    /// <summary>Gets from where to where there are blocks without a gap around a place.</summary>
    public (double Start, double End) GetMade(double at)
    {
        if (Count == 0 || FindBlock(GetBlock(at)) is not { } block)
        {
            return default;
        }

        var (first, last) = (block, block);
        while (FindBlock(first.Number - 1) is { } before)
        {
            first = before;
        }

        while (FindBlock(last.Number + 1) is { } after)
        {
            last = after;
        }

        return (first.Number == 0 ? 0 : first.Start, (last.Number + 1) * CellBlock.Size >= Count ? double.PositiveInfinity : last.End);
    }

    /// <summary>Gets from where to where there are cells near the view.</summary>
    public (double Start, double End) Near => kind == CellPartKind.Scrolled && GetMade(owner.Seen) is var (start, end) ? (start, Math.Min(end, Length)) : (0, Length);

    /// <summary>Gets where the line is in a block that shows where the lines end that stay, or <see langword="null"/> when it is in none of its lines.</summary>
    public double? GetEdge(CellBlock block) => kind switch
    {
        CellPartKind.Start when (block.Number * CellBlock.Size) + block.Count == Count => block.Length - 1,
        CellPartKind.End when block.Number == 0 => 0,
        _ => null,
    };

    private int GetBlock(double place) => Find(Math.Clamp(place, 0, Length)) is >= 0 and var line ? Math.Clamp(Axis.CountVisibleBefore(line) - FirstNumber, 0, Count - 1) / CellBlock.Size : 0;

    private CellBlock? FindBlock(int number)
    {
        foreach (var block in _blocks)
        {
            if (block.Number == number)
            {
                return block;
            }
        }

        return null;
    }

    private CellBlock? TakeFarthest(int first, int last)
    {
        CellBlock? found = null;
        var most = 0;
        foreach (var block in _blocks)
        {
            var distance = block.Number < first ? first - block.Number : block.Number - last;
            if (distance > most)
            {
                (found, most) = (block, distance);
            }
        }

        return found;
    }
}

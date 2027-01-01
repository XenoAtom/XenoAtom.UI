// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>A few neighboring rows or columns of a <see cref="CellGrid"/> that are drawn together. Hidden ones are not in it. When it is scrolled away, it becomes others at the other end.</summary>
/// <param name="slot">Its number among the blocks of its part, which stays.</param>
internal sealed class CellBlock(int slot)
{
    /// <summary>How many lines it has, except at the end.</summary>
    public const int Size = 16;

    /// <summary>How many lines beside it are asked for a long text that goes over empty cells.</summary>
    public const int Beside = 32;

    private readonly int[] _lines = new int[Size];
    private readonly double[] _edges = new double[Size + 1];

    // The lines before and after it, and their edges. Only a text that goes over empty cells needs them.
    private (int Line, double Start, double End)[]? _beside;
    private bool _hasBeside;

    public int Slot => slot;

    /// <summary>Gets which of the blocks it is, from the start of the part, or -1.</summary>
    public int Number { get; private set; } = -1;

    public int Count { get; private set; }

    /// <summary>Gets where it starts in its part.</summary>
    public double Start { get; private set; }

    public double End => Start + _edges[Count];

    public double Length => _edges[Count];

    /// <summary>Gets a number that changes when it has other lines, or when one has another size. Where it is does not count.</summary>
    public State<int> Version { get; } = new(0);

    /// <summary>Gets the index of a line in its axis.</summary>
    public int GetLine(int at) => _lines[at];

    /// <summary>Gets where a line starts, from the start of the block.</summary>
    public double GetEdge(int at) => _edges[at];

    /// <summary>Reads its lines again.</summary>
    /// <param name="part">The part of the grid.</param>
    /// <param name="number">Which of the blocks it is from now on.</param>
    /// <returns>Whether it has another place or length than before.</returns>
    public bool Update(CellPart part, int number)
    {
        var (first, count) = (part.FirstNumber + (number * Size), Math.Min(Size, part.Count - (number * Size)));
        var (hasChanged, start) = (count != Count, 0d);
        for (var i = 0; i < count; i++)
        {
            var line = part.Axis.GetVisible(first + i);
            var edge = part.GetPlace(line);
            start = i == 0 ? edge : start;
            hasChanged |= _lines[i] != line || _edges[i] != edge - start;
            (_lines[i], _edges[i]) = (line, edge - start);
        }

        var length = count == 0 ? 0 : part.GetPlace(_lines[count - 1] + 1) - start;
        hasChanged |= _edges[count] != length;
        _edges[count] = length;
        var isElsewhere = hasChanged || Start != start;
        (Number, Count, Start, _hasBeside) = (number, count, start, false);
        if (hasChanged)
        {
            Version.Value = Version.Peek() + 1;
        }

        return isElsewhere;
    }

    /// <summary>Gets a line beside the block: -1 is the one before it, and <see cref="Count"/> the one after it. The edges count from the start of the block.</summary>
    /// <returns>The line, or -1 when there is none.</returns>
    public (int Line, double Start, double End) GetBeside(CellPart part, int at)
    {
        if ((uint)at < (uint)Count)
        {
            return (_lines[at], _edges[at], _edges[at + 1]);
        }

        if (at < -Beside || at >= Count + Beside)
        {
            return (-1, 0, 0);
        }

        _beside ??= new (int, double, double)[2 * Beside];
        if (!_hasBeside)
        {
            _hasBeside = true;
            Array.Fill(_beside, (-2, 0, 0));
        }

        ref var found = ref _beside[at < 0 ? at + Beside : at - Count + Beside];
        if (found.Line == -2)
        {
            // Also from another part: a text goes on where the columns begin that are scrolled.
            var line = part.Axis.GetVisible(part.FirstNumber + (Number * Size) + at);
            found = line < 0 ? (-1, 0, 0) : (line, part.GetPlace(line) - Start, part.GetPlace(line + 1) - Start);
        }

        return found;
    }
}

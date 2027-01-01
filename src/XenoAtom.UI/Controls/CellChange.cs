// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>
/// One action of somebody on the cells of a <see cref="CellGrid"/>, whatever its size: a <see cref="CellSource"/> gets it with one call of <see cref="CellSource.Write"/>, and it is one step to take back.
/// It has its own copy of all values, so a history can keep it.
/// </summary>
public sealed class CellChange
{
    private readonly Func<CellPosition, object?> _getValue;

    /// <summary>Initializes a new instance of the <see cref="CellChange"/> class. The grid makes them for what its user does. A command of the app can make one for what it does by itself.</summary>
    /// <param name="source">The sheet that gets the values.</param>
    /// <param name="kind">What somebody does.</param>
    /// <param name="targets">The cells that get another value.</param>
    /// <param name="getValue">Gets the value of each of these cells: a text, or what the <see cref="CellEditor"/> of the source gives. It gives the same value each time.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public CellChange(CellSource source, CellChangeKind kind, IReadOnlyList<CellRange> targets, Func<CellPosition, object?> getValue)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(getValue);
        (Source, Kind, Targets, _getValue) = (source, kind, targets, getValue);
    }

    /// <summary>Gets the sheet that gets the values.</summary>
    public CellSource Source { get; }

    /// <summary>Gets what somebody does.</summary>
    public CellChangeKind Kind { get; }

    /// <summary>
    /// Gets the cells that get another value, without those of hidden rows and columns. A whole column without hidden rows is one range that goes up to the end. Only <see cref="CellChangeKind.Move"/> has
    /// hidden ones too: a range goes to its new place as a whole. To write the values, use <see cref="Cells"/>: of merged cells whose first one is hidden, the targets have only those that can be seen.
    /// </summary>
    public IReadOnlyList<CellRange> Targets { get; }

    /// <summary>
    /// Gets where the values come from when somebody moves, copies or fills cells. For <see cref="CellChangeKind.Edit"/> it is the cell in which somebody writes, also when the value goes into all selected
    /// ones. Otherwise it is <see langword="null"/>.
    /// </summary>
    public CellRange? Origin { get; init; }

    /// <summary>Gets the sheet of the <see cref="Origin"/>. It can be another one than <see cref="Source"/> when somebody has cut cells there.</summary>
    public CellSource? OriginSource { get; init; }

    /// <summary>Gets or sets what <see cref="GetOrigin"/> answers. Without it, each cell is as far from the first target as its origin is from the first cell of the <see cref="Origin"/>.</summary>
    internal Func<CellPosition, CellPosition?>? OriginFinder { get; init; }

    /// <summary>Gets whether the cells of the <see cref="Origin"/> keep their values. Cells that are moved leave empty ones behind.</summary>
    public bool KeepsOrigin { get; init; }

    /// <summary>Gets what was in the clipboard for <see cref="CellChangeKind.Paste"/>: the text, and the <see cref="CellSource.PasteFormats"/> that were there. Otherwise it is <see langword="null"/>.</summary>
    public ClipboardData? Clipboard { get; init; }

    /// <summary>Gets in which direction the cells go on for <see cref="CellChangeKind.Fill"/>.</summary>
    public CellDirection Direction { get; init; }

    /// <summary>Gets whether <see cref="CellChangeKind.Fill"/> counts on, such as 1, 2, 3. Otherwise it repeats the cells.</summary>
    public bool IsSeries { get; init; }

    /// <summary>
    /// Gets the cells that get another value, one after the other. For merged cells it is the first one, which has their content, also when it is hidden and others of them are not. Where the targets go up to
    /// the end, it ends with the last cell in use, and for <see cref="CellChangeKind.Clear"/> it leaves out empty cells.
    /// </summary>
    public IEnumerable<CellPosition> Cells
    {
        get
        {
            var (rows, columns, merges) = (Source.Rows, Source.Columns, Source.Merges);
            var used = (Source.UsedRange ?? CellRange.All).Clamp(rows, columns);
            var (rowEnd, columnEnd) = (used.RowEnd, used.ColumnEnd);
            if (Kind != CellChangeKind.Edit && Origin is { } origin && OriginSource is { } other)
            {
                // What comes from the last row in use goes there.
                var first = Targets.Count == 0 ? default : Targets[0].Start;
                var last = (other.UsedRange ?? CellRange.All).Clamp(other.Rows, other.Columns);
                (rowEnd, columnEnd) = (Math.Max(rowEnd, last.RowEnd + first.Row - origin.Row), Math.Max(columnEnd, last.ColumnEnd + first.Column - origin.Column));
            }

            foreach (var target in Targets)
            {
                var range = target.Clamp(rows, columns);
                if (Kind == CellChangeKind.Clear && merges is not null && (rows.VisibleCount < rows.Count || columns.VisibleCount < columns.Count))
                {
                    // Below, only cells with something in them are found, and that is in the hidden ones here.
                    var found = new List<CellRange>();
                    merges.FindIn(range, found);
                    foreach (var merged in found)
                    {
                        if (!range.Contains(merged.Start) && range.Contains(merges.FindShown(merged)) && !IsTarget(merged.Start) && !Source.IsKnownEmpty(merged.Start))
                        {
                            yield return merged.Start;
                        }
                    }
                }

                range = Kind == CellChangeKind.Clear
                    ? range.Intersect(used) ?? default
                    : CellRange.FromEnds(
                        range.Row,
                        range.Column,
                        target.RowCount == CellRange.ToEnd ? Math.Max(range.Row, Math.Min(range.RowEnd, rowEnd)) : range.RowEnd,
                        target.ColumnCount == CellRange.ToEnd ? Math.Max(range.Column, Math.Min(range.ColumnEnd, columnEnd)) : range.ColumnEnd);
                if (Kind == CellChangeKind.Clear)
                {
                    foreach (var cell in GetFilled(range))
                    {
                        if (merges?.Find(cell) is not { } merged || merged.Start == cell)
                        {
                            yield return cell;
                        }
                    }

                    continue;
                }

                for (var row = range.Row; row < range.RowEnd; row++)
                {
                    for (var column = range.Column; column < range.ColumnEnd; column++)
                    {
                        if (GetContent(new CellPosition(row, column)) is { } cell)
                        {
                            yield return cell;
                        }
                    }
                }
            }
        }
    }

    /// <summary>Goes along the longer side from one cell with something in it to the next one. A source that knows where they are finds them at once in a large sheet.</summary>
    private IEnumerable<CellPosition> GetFilled(CellRange range)
    {
        var isDown = range.RowCount > range.ColumnCount;
        var (direction, end) = isDown ? (CellDirection.Down, range.RowEnd) : (CellDirection.End, range.ColumnEnd);
        for (var line = isDown ? range.Column : range.Row; line < (isDown ? range.ColumnEnd : range.RowEnd); line++)
        {
            CellPosition? next = isDown ? new CellPosition(range.Row, line) : new CellPosition(line, range.Column);
            if (Source.IsKnownEmpty(next.Value))
            {
                next = Source.FindFilled(next.Value, direction, end);
            }

            while (next is { } cell && (isDown ? cell.Row : cell.Column) < end)
            {
                yield return cell;
                next = isDown ? cell with { Row = cell.Row + 1 } : cell with { Column = cell.Column + 1 };
                if ((isDown ? cell.Row : cell.Column) + 1 < end && Source.IsKnownEmpty(next.Value))
                {
                    next = Source.FindFilled(next.Value, direction, end);
                }
            }
        }
    }

    private bool IsTarget(CellPosition cell)
    {
        foreach (var target in Targets)
        {
            if (target.Contains(cell))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets the cell that gets the value of a target: the first one of merged cells, for the one of them that shows their content. The others get none.</summary>
    internal CellPosition? GetContent(CellPosition target)
        => Source.Merges is not { } merges || merges.Find(target) is not { } merged || merged.Start == target ? target
            : merges.FindShown(merged) == target && !IsTarget(merged.Start) ? merged.Start
            : null;

    /// <summary>Gets the target whose value a cell gets. It is another one for merged cells whose first one is hidden.</summary>
    private CellPosition GetTarget(CellPosition cell)
    {
        if (Source.Merges?.Find(cell) is not { } merged || merged.Start != cell)
        {
            return cell;
        }

        CellPosition? shown = null;
        foreach (var target in Targets)
        {
            if (target.Contains(cell))
            {
                return cell;
            }

            shown ??= target.Intersect(merged)?.Start;
        }

        return shown ?? cell;
    }

    /// <summary>Gets the new value of a cell.</summary>
    /// <param name="cell">One of the <see cref="Cells"/>.</param>
    /// <returns>The value: a text, or what the <see cref="CellEditor"/> of the source has given. For an empty cell it is an empty text.</returns>
    public object? GetValue(CellPosition cell) => _getValue(GetTarget(cell));

    /// <summary>Gets from which cell the value of another one comes. A document needs it for what follows with the value: the references of a formula go as far as the value does, and its look goes with it.</summary>
    /// <param name="cell">One of the <see cref="Cells"/>.</param>
    /// <returns>
    /// A cell of the <see cref="OriginSource"/>. For <see cref="CellChangeKind.Paste"/> it is the row and the column in what was in the clipboard, and its first cell is 0, 0. It is
    /// <see langword="null"/> when the value comes from no cell.
    /// </returns>
    public CellPosition? GetOrigin(CellPosition cell)
    {
        cell = GetTarget(cell);
        if (OriginFinder is { } find)
        {
            return find(cell);
        }

        return Origin is not { } origin ? null
            : Kind == CellChangeKind.Edit || Targets.Count == 0 ? origin.Start
            : new CellPosition(origin.Row + cell.Row - Targets[0].Row, origin.Column + cell.Column - Targets[0].Column);
    }

    /// <summary>Gets the new value of a cell as somebody would write it.</summary>
    /// <param name="cell">One of the <see cref="Cells"/>.</param>
    /// <returns>The text.</returns>
    public string GetText(CellPosition cell) => GetValue(cell) switch
    {
        null => "",
        string text => text,
        var value => Convert.ToString(value, CultureInfo.CurrentCulture) ?? "",
    };

    /// <summary>Writes it, and lets the grids draw the cells again.</summary>
    /// <returns>What is wrong, or <see langword="null"/> when it is done.</returns>
    internal string? Apply()
    {
        var (origin, isMoved) = (Origin, Kind == CellChangeKind.Move && !KeepsOrigin);
        if (Source.Write(this) is { } error)
        {
            return error;
        }

        foreach (var target in Targets)
        {
            Source.Invalidate(Source.Merges?.Close(target) ?? target);
        }

        if (isMoved && origin is { } range)
        {
            OriginSource?.Invalidate(range);
        }

        return null;
    }

    /// <summary>Gets the cells of the <see cref="Origin"/> that become empty.</summary>
    internal List<CellPosition> GetEmptied()
    {
        var cells = new List<CellPosition>();
        if (Kind != CellChangeKind.Move || KeepsOrigin || Origin is not { } origin || OriginSource is not { } source)
        {
            return cells;
        }

        foreach (var cell in new CellChange(source, CellChangeKind.Clear, [origin], static _ => "").Cells)
        {
            var isTarget = false;
            foreach (var target in Targets)
            {
                isTarget |= ReferenceEquals(source, Source) && target.Contains(cell);
            }

            if (!isTarget)
            {
                cells.Add(cell);
            }
        }

        return cells;
    }
}

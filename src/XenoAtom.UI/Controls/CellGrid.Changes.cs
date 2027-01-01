// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Helpers;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

public partial class CellGrid
{
    // So many cells are asked whether they are empty when the source does not know it.
    private const long MostLookedAt = 20_000_000;

    // With hidden rows and columns, a change has one range for each part between them.
    private const long MostParts = 1_000_000;

    // What was cut, what the clipboard got for it, and what was in the cells. Another text in either of them ends it.
    private (CellMark Place, string Text, Dictionary<CellPosition, string> Before)? _cut;

    /// <summary>
    /// Gets or sets what takes back the changes of the user with Ctrl+Z. Without one these keys do nothing in the grid, and go to the app, which can have a history of its own for its document.
    /// </summary>
    [Bindable]
    public partial CellHistory? History { get; set; }

    /// <summary>Empties the selected cells.</summary>
    /// <returns>Whether it is done. It is not when the source refuses it, for which the grid shows a hint.</returns>
    public bool Clear()
    {
        VerifyAccess();
        using var untracked = Run.Untracked();
        return !Selection.IsEmpty && EndEditHere() && FindTargets(Source, Selection.Span) is { } targets && Write(new CellChange(Source, CellChangeKind.Clear, targets, static _ => ""), selected: null);
    }

    /// <summary>Goes on with the range that was selected last over a larger one, as the handle at its corner does: numbers with the same step count on, and all else is repeated.</summary>
    /// <param name="target">The larger range. It has all cells of the selected one, and goes beyond it in one direction only.</param>
    /// <returns>Whether it is done. It is not when the source refuses it, for which the grid shows a hint.</returns>
    /// <exception cref="ArgumentException">It is no such range.</exception>
    /// <remarks>Hidden rows and columns are left out. Nothing is written when there are not so many rows or columns.</remarks>
    public bool Fill(CellRange target) => Fill(target, turnsSeries: false);

    /// <summary>Moves the range that was selected last, or copies it. Cells of hidden rows and columns in it go along, so that all keep their distance.</summary>
    /// <param name="target">Where its first cell goes.</param>
    /// <param name="copies">Whether the cells keep their values.</param>
    /// <returns>
    /// Whether it is done. It is not when there is no room, when it would write over hidden cells that are not empty, when merged cells are in the way, or when the source refuses it. The grid shows a hint
    /// that says why.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">There is no such cell.</exception>
    public bool MoveTo(CellPosition target, bool copies)
    {
        VerifyAccess();
        using var untracked = Run.Untracked();
        ArgumentOutOfRangeException.ThrowIfNegative(target.Row, nameof(target));
        ArgumentOutOfRangeException.ThrowIfNegative(target.Column, nameof(target));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(target.Row, Source.Rows.Count, nameof(target));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(target.Column, Source.Columns.Count, nameof(target));
        if (Selection.Last is not { IsEmpty: false } origin)
        {
            return false;
        }

        // Who hears of the end of an edit can show another sheet, or insert a row.
        var place = new CellPlace(Source, origin);
        return EndEditHere() && place.IsUntouched && Move(Source, origin, target, copies);
    }

    /// <summary>Ends an edit before something happens to the cells that are shown.</summary>
    /// <returns>Whether it can go on. An edit in another sheet can bring that one back at its end, and what was selected here is not meant for it.</returns>
    private bool EndEditHere()
    {
        var source = Source;
        return EndEdit(keeps: true) && ReferenceEquals(source, Source);
    }

    /// <summary>
    /// Copies the selected cells, and remembers them: the next <see cref="PasteAsync"/> of this grid moves them. Until then nothing changes, and a dashed frame shows them. Escape, a change of the cells and
    /// another text in the clipboard end it.
    /// </summary>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>Whether they are in the clipboard. Only one range can be cut, and only one in which somebody can write.</returns>
    /// <exception cref="InvalidOperationException">The task fails with it when the system refuses, for example because another program holds the clipboard.</exception>
    /// <exception cref="OperationCanceledException">The task ends with it when the wait has ended, or the application.</exception>
    public async Task<bool> CutAsync(CancellationToken cancellationToken = default)
    {
        VerifyAccess();
        if (SystemWindow?.Application?.Clipboard is not { } clipboard || CreateCut() is not { } data)
        {
            return false;
        }

        await clipboard.SetAsync(data, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Writes the clipboard into the cells: one value into all selected ones, and a block of them from the first selected cell on. A block that fits several times into the selected range is repeated. What
    /// was cut in this grid is moved.
    /// </summary>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>Whether it is done. It is not when the clipboard has nothing for the source, when there is no room, or when the source refuses it, for which the grid shows a hint.</returns>
    /// <exception cref="InvalidOperationException">The task fails with it when the system refuses, for example because another program holds the clipboard.</exception>
    /// <exception cref="OperationCanceledException">The task ends with it when the wait has ended, or the application.</exception>
    public async Task<bool> PasteAsync(CancellationToken cancellationToken = default)
    {
        VerifyAccess();
        if (SystemWindow?.Application?.Clipboard is not { } clipboard || Selection.Last.IsEmpty || !EndEditHere())
        {
            return false;
        }

        // Where it goes is known now. The clipboard can need a while.
        var (source, place) = (Source, new CellPlace(Source, Selection.Last));
        var ranges = Selection.Ranges.ToArray();
        var formats = new Dictionary<string, ReadOnlyMemory<byte>>();
        foreach (var format in source.PasteFormats)
        {
            if (await clipboard.GetAsync(format, cancellationToken).ConfigureAwait(true) is { } bytes)
            {
                formats[format] = bytes;
            }
        }

        var text = await clipboard.GetTextAsync(cancellationToken).ConfigureAwait(true);
        return SystemWindow is not null && ReferenceEquals(source, Source) && place.IsUntouched && Paste(source, place.Range, ranges, text, ClipboardData.Create(text, formats));
    }

    private bool Paste(CellSource source, CellRange selected, CellRange[] ranges, string? text, ClipboardData data)
    {
        using var untracked = Run.Untracked();
        if (_cut is { } cut && cut.Text == text && cut.Place is { IsUntouched: true, Range: { IsEmpty: false } origin } && IsAsBefore(cut.Place.Source, origin, cut.Before))
        {
            return Move(cut.Place.Source, origin, selected.Start, copies: false);
        }

        EndCut();
        if (string.IsNullOrEmpty(text) && data.Formats.Count == 0)
        {
            return false;
        }

        var lines = TabText.Parse(text ?? "");
        var (height, width) = (lines.Count, lines.Max(static line => line.Count));
        if (!Array.Exists(ranges, range => CellSelection.CountVisible(range, source.Rows, source.Columns) > 0))
        {
            // All selected cells are hidden now.
            Refuse(new CellAddress(source, selected.Start), UIStrings.Of(this).NoRoomForCells(height, width));
            return false;
        }

        if (height == 1 && width == 1)
        {
            var value = lines[0][0];
            return FindTargets(source, ranges) is { } targets
                && Write(new CellChange(source, CellChangeKind.Paste, targets, _ => value) { Clipboard = data, OriginFinder = static _ => default(CellPosition) }, selected: null);
        }

        // As often as it fits into what is selected. Otherwise once, from the first cell on.
        var (rows, columns) = (source.Rows, source.Columns);
        var (isOpenDown, isOpenAcross) = (selected.RowCount == CellRange.ToEnd, selected.ColumnCount == CellRange.ToEnd);
        selected = selected.Clamp(rows, columns);
        var (selectedRows, selectedColumns) = (new CellLineMap(rows, selected.Row, selected.RowEnd).Count, new CellLineMap(columns, selected.Column, selected.ColumnEnd).Count);
        if (selectedRows == 0 || selectedColumns == 0)
        {
            // The block goes to the range that was selected last, and that one is hidden now.
            Refuse(new CellAddress(source, selected.Start), UIStrings.Of(this).NoRoomForCells(height, width));
            return false;
        }

        var isRepeated = ranges.Length == 1 && !isOpenDown && !isOpenAcross && selectedRows % height == 0 && selectedColumns % width == 0;
        var (rowCount, columnCount) = isRepeated ? (selectedRows, selectedColumns) : (height, width);
        if (Take(rows, selected.Row, rowCount) is not { } downMap || Take(columns, selected.Column, columnCount) is not { } acrossMap)
        {
            Refuse(new CellAddress(source, selected.Start), UIStrings.Of(this).NoRoomForCells(height, width));
            return false;
        }

        if ((long)rowCount * columnCount > MostCopied)
        {
            Refuse(new CellAddress(source, selected.Start), UIStrings.Of(this).TooManyCells);
            return false;
        }

        var change = new CellChange(source, CellChangeKind.Paste, CellLineMap.Cross(downMap, acrossMap), cell =>
        {
            var line = lines[downMap.Find(cell.Row) % height];
            return acrossMap.Find(cell.Column) % width is var at && at < line.Count ? line[at] : "";
        }) { Clipboard = data, OriginFinder = cell => new CellPosition(downMap.Find(cell.Row) % height, acrossMap.Find(cell.Column) % width) };
        return !IsIntoMerged(change) && Write(change, CellRange.FromEnds(downMap.Runs[0].First, acrossMap.Runs[0].First, downMap.Runs[^1].End, acrossMap.Runs[^1].End));
    }

    /// <summary>Brings rows or columns to another place, as somebody does who drags their titles. What is selected goes with them.</summary>
    /// <param name="axis">Either the <see cref="CellSource.Rows"/> or the <see cref="CellSource.Columns"/> of the <see cref="Source"/>.</param>
    /// <param name="first">The first one.</param>
    /// <param name="count">How many.</param>
    /// <param name="newIndex">Where the first one of them is after that.</param>
    /// <returns>Whether it is done. It is not when merged cells would be torn, or when the source refuses it, for which the grid shows a hint.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="axis"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="axis"/> is one of another source.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Not all of these lines exist, or there is no such place.</exception>
    public bool MoveLines(CellAxis axis, int first, int count, int newIndex)
    {
        ArgumentNullException.ThrowIfNull(axis);
        VerifyAccess();
        using var untracked = Run.Untracked();
        var source = Source;
        var isRows = ReferenceEquals(axis, source.Rows);
        if (!isRows && !ReferenceEquals(axis, source.Columns))
        {
            throw new ArgumentException("These are not the rows or the columns of the source.", nameof(axis));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(first);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, axis.Count - first);
        ArgumentOutOfRangeException.ThrowIfNegative(newIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(newIndex, axis.Count - count);
        if (count == 0 || newIndex == first || !EndEdit(keeps: true) || !source.CanMoveLines(axis))
        {
            return false;
        }

        var error = source.Merges?.IsTornBy(axis, first, count, newIndex) == true ? UIStrings.Of(this).MergedCellsInTheWay : source.MoveLines(axis, first, count, newIndex);
        if (error is not null)
        {
            Refuse(new CellAddress(source, isRows ? new CellPosition(first, 0) : new CellPosition(0, first)), error);
        }

        return error is null;
    }

    private bool Move(CellSource from, CellRange origin, CellPosition target, bool copies)
    {
        var to = Source;
        var there = origin.Clamp(from.Rows, from.Columns);
        var (rowCount, columnCount) = (origin.IsWholeColumns ? CellRange.ToEnd : there.RowCount, origin.IsWholeRows ? CellRange.ToEnd : there.ColumnCount);
        target = new CellPosition(origin.IsWholeColumns ? 0 : target.Row, origin.IsWholeRows ? 0 : target.Column);
        var range = new CellRange(target.Row, target.Column, rowCount, columnCount);
        if (there.IsEmpty || (ReferenceEquals(from, to) && origin.Start == target))
        {
            return false;
        }

        if ((rowCount != CellRange.ToEnd && range.RowEnd > to.Rows.Count) || (columnCount != CellRange.ToEnd && range.ColumnEnd > to.Columns.Count))
        {
            Refuse(new CellAddress(to, target), UIStrings.Of(this).NoRoomForCells(there.RowCount, there.ColumnCount));
            return false;
        }

        if (from.Merges?.IsCutBy(origin) == true)
        {
            // A part of merged cells cannot go without the others, and with them it is larger than the place for it.
            Refuse(new CellAddress(to, target), UIStrings.Of(this).MergedCellsInTheWay);
            return false;
        }

        // Only what is not empty is kept. The rest becomes empty.
        var (texts, count) = (new Dictionary<CellPosition, string>(), 0L);
        foreach (var cell in GetFilled(from, origin))
        {
            if (!from.IsLoaded(cell))
            {
                return RefuseMissing(from, cell);
            }

            if (++count > MostCopied)
            {
                Refuse(new CellAddress(to, target), UIStrings.Of(this).TooManyCells);
                return false;
            }

            var place = new CellPosition(cell.Row - origin.Row + target.Row, cell.Column - origin.Column + target.Column);
            if (place.Row >= to.Rows.Count || place.Column >= to.Columns.Count)
            {
                // A whole row or column goes to a smaller sheet, and something in it has no place there.
                Refuse(new CellAddress(to, target), UIStrings.Of(this).NoRoomForCells(there.RowCount, there.ColumnCount));
                return false;
            }

            texts[place] = from.GetEditText(cell) ?? "";
        }

        // Nobody writes over what nobody sees.
        foreach (var cell in to.Rows.VisibleCount < to.Rows.Count || to.Columns.VisibleCount < to.Columns.Count ? GetFilled(to, range) : [])
        {
            var goesAway = !copies && ReferenceEquals(from, to) && origin.Contains(cell);
            if (!goesAway && to.IsLoaded(cell) && !IsSeen(to, cell))
            {
                Refuse(new CellAddress(to, target), UIStrings.Of(this).HiddenCellsInTheWay);
                return false;
            }
        }

        var change = new CellChange(to, CellChangeKind.Move, [range], cell => texts.GetValueOrDefault(cell, "")) { Origin = origin, OriginSource = from, KeepsOrigin = copies };
        return !IsIntoMerged(change) && Write(change, range);
    }

    /// <summary>Gets the cells of a range that are not empty, or not known.</summary>
    private static IEnumerable<CellPosition> GetFilled(CellSource source, CellRange range) => new CellChange(source, CellChangeKind.Clear, [range], static _ => "").Cells;

    /// <summary>Gets whether some part of a cell can be seen when somebody scrolls to it.</summary>
    private static bool IsSeen(CellSource source, CellPosition cell)
        => CellSelection.CountVisible(source.Merges?.Find(cell) ?? new CellRange(cell), source.Rows, source.Columns) > 0;

    /// <summary>Refuses a change that would bring a value into merged cells and not into the one of them that shows their content. It would be lost.</summary>
    private bool IsIntoMerged(CellChange change)
    {
        if (change.Source.Merges is not { Count: > 0 } merges)
        {
            return false;
        }

        var found = new List<CellRange>();
        foreach (var target in change.Targets)
        {
            found.Clear();
            merges.FindIn(target, found);
            foreach (var merged in found)
            {
                var part = target.Intersect(merged) ?? default;
                for (var row = part.Row; row < part.RowEnd; row++)
                {
                    for (var column = part.Column; column < part.ColumnEnd; column++)
                    {
                        if (new CellPosition(row, column) is var cell && change.GetContent(cell) is null && change.GetText(cell).Length > 0)
                        {
                            Refuse(new CellAddress(change.Source, merged.Start), UIStrings.Of(this).MergedCellsInTheWay);
                            return true;
                        }
                    }
                }
            }
        }

        return false;
    }

    private bool Fill(CellRange target, bool turnsSeries)
    {
        VerifyAccess();
        using var untracked = Run.Untracked();
        var source = Source;
        var seed = Selection.Last.Clamp(source.Rows, source.Columns);
        if ((target.RowCount != CellRange.ToEnd && target.RowEnd > source.Rows.Count) || (target.ColumnCount != CellRange.ToEnd && target.ColumnEnd > source.Columns.Count))
        {
            Refuse(new CellAddress(source, seed.Start), UIStrings.Of(this).NoRoomForCells(target.RowCount, target.ColumnCount));
            return false;
        }

        target = target.Clamp(source.Rows, source.Columns);
        var (isSameRows, isSameColumns) = ((seed.Row, seed.RowEnd) == (target.Row, target.RowEnd), (seed.Column, seed.ColumnEnd) == (target.Column, target.ColumnEnd));
        if (seed.IsEmpty || !target.Contains(seed) || isSameRows == isSameColumns || (isSameColumns ? target.Row < seed.Row && target.RowEnd > seed.RowEnd : target.Column < seed.Column && target.ColumnEnd > seed.ColumnEnd))
        {
            throw new ArgumentException($"{target} does not go on from {seed} in one direction.", nameof(target));
        }

        var place = new CellPlace(source, seed);
        return EndEditHere() && place.IsUntouched && Fill(seed, target, turnsSeries);
    }

    private bool Fill(CellRange seed, CellRange target, bool turnsSeries)
    {
        var source = Source;
        var direction = target.RowEnd > seed.RowEnd ? CellDirection.Down : target.Row < seed.Row ? CellDirection.Up : target.ColumnEnd > seed.ColumnEnd ? CellDirection.End : CellDirection.Start;
        var rest = direction switch
        {
            CellDirection.Down => CellRange.FromEnds(seed.RowEnd, seed.Column, target.RowEnd, seed.ColumnEnd),
            CellDirection.Up => CellRange.FromEnds(target.Row, seed.Column, seed.Row, seed.ColumnEnd),
            CellDirection.End => CellRange.FromEnds(seed.Row, seed.ColumnEnd, seed.RowEnd, target.ColumnEnd),
            _ => CellRange.FromEnds(seed.Row, target.Column, seed.RowEnd, seed.Column),
        };
        if (CellSelection.CountVisible(rest, source.Rows, source.Columns) > MostCopied || CellSelection.CountVisible(seed, source.Rows, source.Columns) > MostCopied)
        {
            Refuse(new CellAddress(source, seed.Start), UIStrings.Of(this).TooManyCells);
            return false;
        }

        foreach (var range in GetVisible(source, [seed]))
        {
            List<CellRange>? hidden = null;
            source.FindMissingContent(range, ref hidden);
            if ((source.FindMissing(range) ?? hidden?[0].Start) is { } missing)
            {
                return RefuseMissing(source, missing);
            }
        }

        var fill = new CellFill(source, seed, rest, direction, turnsSeries, System.Globalization.CultureInfo.CurrentCulture);
        return !fill.IsEmpty && Write(new CellChange(source, CellChangeKind.Fill, fill.Targets, fill.GetValue) { Origin = seed, OriginSource = source, KeepsOrigin = true, Direction = direction, IsSeries = fill.IsSeries, OriginFinder = fill.GetOrigin }, target);
    }

    /// <summary>Goes on with the first row or column of what is selected over the rest of it. From one row alone it takes the one before it.</summary>
    private bool FillSelected(bool isDown)
    {
        var source = Source;
        var range = Selection.Last.Clamp(source.Rows, source.Columns);
        if (range.IsEmpty)
        {
            return false;
        }

        var (lines, axis) = isDown ? (new CellLineMap(source.Rows, range.Row, range.RowEnd), source.Rows) : (new CellLineMap(source.Columns, range.Column, range.ColumnEnd), source.Columns);
        if (lines.Count == 0)
        {
            return false;
        }

        var first = lines.Runs[0].First;
        var seed = lines.Count > 1 ? first : GetNext(axis, first, -1);
        return seed + 1 < (isDown ? range.RowEnd : range.ColumnEnd) && (isDown
            ? Fill(CellRange.FromEnds(seed, range.Column, seed + 1, range.ColumnEnd), CellRange.FromEnds(seed, range.Column, range.RowEnd, range.ColumnEnd), turnsSeries: false)
            : Fill(CellRange.FromEnds(range.Row, seed, range.RowEnd, seed + 1), CellRange.FromEnds(range.Row, seed, range.RowEnd, range.ColumnEnd), turnsSeries: false));
    }

    private bool WriteValue(CellSource source, CellPosition cell, CellRange[] targets, object? value)
        => (targets is [{ IsOneCell: true }] ? [.. targets] : FindTargets(source, targets)) is { } found
            && Write(new CellChange(source, CellChangeKind.Edit, found, _ => value) { Origin = new CellRange(cell), OriginSource = source, KeepsOrigin = true }, selected: null);

    /// <summary>Writes a text into the active cell without a field, for an agent or a screen reader.</summary>
    internal bool WriteActive(string text) => EndEdit(keeps: true) && CanEditActive() && Selection.Active is { } active && WriteValue(Source, active, [new CellRange(active)], text);

    /// <summary>Gives a change to the source, after a look at each cell.</summary>
    /// <param name="change">The change.</param>
    /// <param name="selected">What is selected then, or <see langword="null"/> when it stays as it is.</param>
    private bool Write(CellChange change, CellRange? selected)
    {
        var source = change.Source;
        var words = UIStrings.Of(this);
        if (change.Kind is CellChangeKind.Paste or CellChangeKind.Fill or CellChangeKind.Move && FindCut(change) is { } cut)
        {
            Refuse(new CellAddress(source, cut), words.MergedCellsInTheWay);
            return false;
        }

        if (change.Kind == CellChangeKind.Clear && source.UsedRange is null && change.Targets.Sum(target => CellSelection.CountVisible(target, source.Rows, source.Columns)) > MostLookedAt)
        {
            // The source does not say where its cells are, and a look at each of them would take seconds.
            Refuse(new CellAddress(source, change.Targets[0].Start), words.TooManyCells);
            return false;
        }

        var (count, first) = (0L, (CellPosition?)null);
        foreach (var cell in change.Cells)
        {
            first ??= cell;
            if (++count > MostCopied)
            {
                Refuse(new CellAddress(source, cell), words.TooManyCells);
                return false;
            }

            if (!source.IsLoaded(cell))
            {
                return RefuseMissing(source, cell);
            }

            if (!source.CanWrite(cell))
            {
                return RefuseLocked(source, cell);
            }
        }

        foreach (var cell in change.GetEmptied())
        {
            first ??= cell;
            if (!change.OriginSource!.IsLoaded(cell))
            {
                return RefuseMissing(change.OriginSource, cell);
            }

            if (!change.OriginSource.CanWrite(cell))
            {
                return RefuseLocked(change.OriginSource, cell);
            }
        }

        if (first is not { } begin)
        {
            // All of it is empty already.
            return true;
        }

        EndCut();
        if ((History is { } history ? history.Write(change) : change.Apply()) is { } error)
        {
            Refuse(new CellAddress(source, begin), error);
            return false;
        }

        if (selected is { } range && ReferenceEquals(source, Source))
        {
            Selection.Replace(range, range.Start);
        }

        return true;
    }

    /// <summary>Finds a place where a change would write into some of merged cells and not into all of them. Those that are hidden do not count when the change leaves out hidden ones.</summary>
    private static CellPosition? FindCut(CellChange change)
    {
        var source = change.Source;
        if (source.Merges is not { Count: > 0 } merges)
        {
            return null;
        }

        var (found, counts) = (new List<CellRange>(), new Dictionary<CellRange, long>());
        foreach (var target in change.Targets)
        {
            if (change.Kind == CellChangeKind.Move)
            {
                if (merges.IsCutBy(target))
                {
                    return target.Start;
                }

                continue;
            }

            found.Clear();
            merges.FindIn(target, found);
            foreach (var merged in found)
            {
                counts[merged] = counts.GetValueOrDefault(merged) + CellSelection.CountVisible(target.Intersect(merged) ?? default, source.Rows, source.Columns);
            }
        }

        foreach (var (merged, count) in counts)
        {
            if (count < CellSelection.CountVisible(merged, source.Rows, source.Columns))
            {
                return merged.Start;
            }
        }

        return null;
    }

    private bool RefuseLocked(CellSource source, CellPosition cell)
    {
        Refuse(new CellAddress(source, cell), UIStrings.Of(this).CellIsLocked(ReferenceEquals(source, Source) ? GetCellName(cell) : $"{cell.Row + 1}, {cell.Column + 1}"));
        return false;
    }

    /// <summary>Nobody changes or copies what nobody knows.</summary>
    private bool RefuseMissing(CellSource source, CellPosition cell)
    {
        Refuse(new CellAddress(source, cell), UIStrings.Of(this).CellsAreLoading);
        return false;
    }

    private void Restore(bool isUndone)
    {
        if (History is not { } history || !EndEdit(keeps: true))
        {
            return;
        }

        var change = history.Restore(isUndone, out var refused);
        if (refused is var (source, cell))
        {
            // When the cell is not here, it comes now, and the same key works then.
            if (ReferenceEquals(source, Source))
            {
                ScrollTo(new CellRange(cell));
            }

            if (CellHistory.IsCovered(source, cell))
            {
                Refuse(new CellAddress(source, cell), UIStrings.Of(this).MergedCellsInTheWay);
            }
            else
            {
                _ = source.IsLoaded(cell) ? RefuseLocked(source, cell) : RefuseMissing(source, cell);
            }
        }
        else if (change is not null && ReferenceEquals(change.Source, Source) && change.Targets is [var range, ..])
        {
            // Everybody sees what has changed.
            EndCut();
            foreach (var other in change.Targets)
            {
                range = CellRange.FromEnds(Math.Min(range.Row, other.Row), Math.Min(range.Column, other.Column), Math.Max(range.RowEnd, other.RowEnd), Math.Max(range.ColumnEnd, other.ColumnEnd));
            }

            Selection.Replace(range, null);
            Reveal(range.Start);
        }
    }

    private ClipboardData? CreateCut()
    {
        if (Selection.Ranges is not [var range] || !CanWriteActive() || CreateCopy() is not { } copy)
        {
            return null;
        }

        Raise(CopyingEvent, copy);
        if (copy.IsHandled || copy.Data.Text is not { } text)
        {
            return null;
        }

        EndCut();
        using var untracked = Run.Untracked();
        var (source, before) = (Source, new Dictionary<CellPosition, string>());
        foreach (var cell in GetFilled(source, range))
        {
            before[cell] = source.IsLoaded(cell) ? source.GetEditText(cell) ?? "" : "";
        }

        _cut = (new CellMark(source, range, ThemeColor.Accent) { IsDashed = true }, text, before);
        CutMark = _cut.Value.Place;
        return copy.Data;
    }

    private bool EndCut()
    {
        var hadCut = _cut is not null;
        FieldHelper.Clear(ref _cut);
        CutMark = null;
        return hadCut;
    }

    /// <summary>Ends a cut when somebody else has written into its cells, for example in another grid with the same sheet.</summary>
    /// <param name="source">The sheet that has changed.</param>
    /// <param name="isKnown">Whether it is known which cells have changed.</param>
    /// <param name="changes">The cells.</param>
    internal void OnCellsChanged(CellSource source, bool isKnown, ReadOnlySpan<CellRange> changes)
    {
        if (_cut is not { } cut || !ReferenceEquals(source, cut.Place.Source))
        {
            return;
        }

        using var untracked = Run.Untracked();
        var (origin, isHit) = (cut.Place.Range, !isKnown);
        foreach (var range in changes)
        {
            isHit |= origin.Intersect(range) is not null;
        }

        // A paste looks again, so a large one can wait for it.
        if (isHit && CellSelection.CountVisible(origin, source.Rows, source.Columns) <= 100_000 && !IsAsBefore(source, origin, cut.Before))
        {
            EndCut();
        }
    }

    /// <summary>Gets whether some cells still have the texts that they had. What is not here now is not known to have changed.</summary>
    private static bool IsAsBefore(CellSource source, CellRange range, Dictionary<CellPosition, string> before)
    {
        var count = 0;
        foreach (var cell in GetFilled(source, range))
        {
            if (!before.TryGetValue(cell, out var text) || (source.IsLoaded(cell) && source.GetEditText(cell) != text))
            {
                return false;
            }

            count++;
        }

        return count == before.Count;
    }

    /// <summary>Like a handler of an event: nobody waits for the end.</summary>
    private async void PasteByKey()
    {
        try
        {
            _ = await PasteAsync();
        }
        catch (Exception exception) when (exception is InvalidOperationException or OperationCanceledException)
        {
            // The system does not give it, for example because another program holds the clipboard, or the application ends.
        }
    }

    /// <summary>Gets the parts of some ranges without hidden rows and columns. When there are too many of them, it refuses it.</summary>
    private List<CellRange>? FindTargets(CellSource source, ReadOnlySpan<CellRange> ranges)
    {
        var parts = 0L;
        foreach (var range in ranges)
        {
            var there = range.Clamp(source.Rows, source.Columns);
            parts += (long)new CellLineMap(source.Rows, there.Row, there.RowEnd).Runs.Count * new CellLineMap(source.Columns, there.Column, there.ColumnEnd).Runs.Count;
        }

        if (parts > MostParts)
        {
            Refuse(new CellAddress(source, ranges[0].Start), UIStrings.Of(this).TooManyCells);
            return null;
        }

        return GetVisible(source, ranges);
    }

    /// <summary>Gets the parts of some ranges without hidden rows and columns.</summary>
    private static List<CellRange> GetVisible(CellSource source, ReadOnlySpan<CellRange> ranges)
    {
        var (rows, columns, found) = (source.Rows, source.Columns, new List<CellRange>());
        foreach (var range in ranges)
        {
            var there = range.Clamp(rows, columns);
            var (down, across) = (new CellLineMap(rows, there.Row, there.RowEnd), new CellLineMap(columns, there.Column, there.ColumnEnd));
            if (down.Count == there.RowCount && across.Count == there.ColumnCount)
            {
                found.Add(range);
            }
            else
            {
                found.AddRange(CellLineMap.Cross(down, across));
            }
        }

        return found;
    }

    /// <summary>Gets so many lines from one on, without the hidden ones, or <see langword="null"/> when there are not enough.</summary>
    private static CellLineMap? Take(CellAxis axis, int first, int count)
    {
        var last = axis.CountVisibleBefore(first) + count - 1;
        return last < axis.VisibleCount ? new CellLineMap(axis, first, axis.GetVisible(last) + 1) : null;
    }
}

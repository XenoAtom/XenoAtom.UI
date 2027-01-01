// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>
/// Takes back what somebody has written into the cells of a <see cref="CellGrid"/>, and does it again. Give one to <see cref="CellGrid.History"/>, and Ctrl+Z works. Several grids, and one grid with several
/// sheets, can share one.
/// </summary>
/// <remarks>
/// It remembers the <see cref="CellSource.GetEditText"/> of the cells that a <see cref="CellChange"/> names, and writes it back. So it is for sheets whose cells are texts. A document that also takes back
/// colors, sizes and inserted rows has a history of its own, and does not need this one.
/// </remarks>
/// <example>
/// <code>
/// var history = new CellHistory();
/// var grid = new CellGrid(source) { History = history };
/// var undo = new Button("Undo").IsEnabled(() => history.CanUndo).Click(() => history.Undo());
/// </code>
/// </example>
public sealed class CellHistory
{
    private const int MostSteps = 1000;

    private readonly State<int> _version = new(0);
    private readonly List<Step> _steps = [];
    private int _position;

    /// <summary>Gets whether there is something to take back.</summary>
    public bool CanUndo => _version.Value >= 0 && _position > 0;

    /// <summary>Gets whether there is something to do again.</summary>
    public bool CanRedo => _version.Value >= 0 && _position < _steps.Count;

    /// <summary>Writes a change and remembers it. The grid does this for what its user does. An app does it for its own commands, such as one that sorts a range.</summary>
    /// <param name="change">The change.</param>
    /// <returns>What is wrong, or <see langword="null"/> when it is done.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="change"/> is <see langword="null"/>.</exception>
    public string? Write(CellChange change)
    {
        ArgumentNullException.ThrowIfNull(change);
        _version.VerifyAccess();
        using var untracked = Run.Untracked();
        var (source, origin) = (change.Source, change.OriginSource);
        var emptied = change.GetEmptied();
        var before = new List<Cell>();
        foreach (var cell in change.Cells)
        {
            before.Add(new Cell(source, cell, source.GetEditText(cell) ?? "", "", source.CanWrite(cell)));
        }

        foreach (var cell in emptied)
        {
            before.Add(new Cell(origin!, cell, origin!.GetEditText(cell) ?? "", "", origin.CanWrite(cell)));
        }

        if (change.Apply() is { } error)
        {
            return error;
        }

        // What the source has made of it, such as a number without the spaces around it.
        var cells = new List<Cell>(before.Count);
        foreach (var cell in before)
        {
            var after = cell.Source.GetEditText(cell.Position) ?? "";
            if (after != cell.Before)
            {
                cells.Add(cell with { After = after });
            }
        }

        if (cells.Count == 0)
        {
            return null;
        }

        _steps.RemoveRange(_position, _steps.Count - _position);
        if (_steps.Count == MostSteps)
        {
            _steps.RemoveAt(0);
        }

        _steps.Add(new Step(cells));
        _position = _steps.Count;
        _version.Value = _version.Peek() + 1;
        return null;
    }

    /// <summary>Takes the last change back.</summary>
    /// <returns>What was written, or <see langword="null"/> when there is nothing to take back, when the source refuses it, when one of the cells is locked or covered by merged ones since then, or when one is not loaded now. Then the step stays.</returns>
    public CellChange? Undo() => Restore(isUndone: true, out _);

    /// <summary>Does the last change again that was taken back.</summary>
    /// <returns>What was written, or <see langword="null"/> when there is nothing, when the source refuses it, when one of the cells is locked or covered by merged ones since then, or when one is not loaded now. Then the step stays.</returns>
    public CellChange? Redo() => Restore(isUndone: false, out _);

    /// <summary>Forgets all steps, for example after another file was opened, or after rows were inserted: it does not follow them.</summary>
    public void Clear()
    {
        _version.VerifyAccess();
        _steps.Clear();
        _position = 0;
        _version.Value = _version.Peek() + 1;
    }

    /// <summary>Takes a step back, or does it again.</summary>
    /// <param name="isUndone">Whether it is taken back.</param>
    /// <param name="refused">A cell that is locked, not loaded or covered by merged ones, so that nothing is written.</param>
    internal CellChange? Restore(bool isUndone, out CellAddress? refused)
    {
        _version.VerifyAccess();
        using var untracked = Run.Untracked();
        refused = null;
        if (_position == (isUndone ? 0 : _steps.Count))
        {
            return null;
        }

        var step = _steps[isUndone ? _position - 1 : _position];
        foreach (var cell in step.Cells)
        {
            // The app can write where the user cannot, and take it back.
            if (!cell.Source.IsLoaded(cell.Position) || (cell.WasOpen && !cell.Source.CanWrite(cell.Position)) || IsCovered(cell.Source, cell.Position))
            {
                refused = new CellAddress(cell.Source, cell.Position);
                return null;
            }
        }

        // Cells that went from one sheet to another are two changes.
        CellChange? first = null;
        var done = new List<CellChange>();
        foreach (var group in step.Cells.GroupBy(static cell => cell.Source))
        {
            var change = Create(group.Key, group, isUndone);
            if (change.Apply() is not null)
            {
                // All or nothing.
                foreach (var other in done)
                {
                    _ = Create(other.Source, step.Cells.Where(cell => ReferenceEquals(cell.Source, other.Source)), !isUndone).Apply();
                }

                return null;
            }

            done.Add(change);
            first ??= change;
        }

        _position += isUndone ? -1 : 1;
        _version.Value = _version.Peek() + 1;
        return first;
    }

    /// <summary>Gets whether a cell is part of merged ones, and not the first of them. Nobody would see what is in it.</summary>
    internal static bool IsCovered(CellSource source, CellPosition cell) => source.Merges?.Find(cell) is { } merged && merged.Start != cell;

    private static CellChange Create(CellSource source, IEnumerable<Cell> cells, bool isUndone)
    {
        var texts = new Dictionary<CellPosition, string>();
        foreach (var cell in cells)
        {
            texts[cell.Position] = isUndone ? cell.Before : cell.After;
        }

        return new CellChange(source, CellChangeKind.Restore, GetRanges(texts.Keys), cell => texts[cell]);
    }

    /// <summary>Gets a few ranges that have some cells, and no others.</summary>
    private static List<CellRange> GetRanges(IEnumerable<CellPosition> cells)
    {
        // First the cells of a row that are beside each other, and then rows with the same ones.
        var (done, open) = (new List<CellRange>(), new List<CellRange>());
        foreach (var row in cells.GroupBy(static cell => cell.Row).OrderBy(static row => row.Key))
        {
            var parts = new List<CellRange>();
            foreach (var column in row.Select(static cell => cell.Column).Order())
            {
                if (parts is [.., var last] && last.ColumnEnd == column)
                {
                    parts[^1] = new CellRange(row.Key, last.Column, 1, last.ColumnCount + 1);
                }
                else
                {
                    parts.Add(new CellRange(row.Key, column, 1, 1));
                }
            }

            var isSame = open.Count == parts.Count;
            for (var i = 0; i < parts.Count && isSame; i++)
            {
                isSame = open[i].RowEnd == row.Key && (open[i].Column, open[i].ColumnCount) == (parts[i].Column, parts[i].ColumnCount);
            }

            if (isSame)
            {
                for (var i = 0; i < open.Count; i++)
                {
                    open[i] = CellRange.FromEnds(open[i].Row, open[i].Column, row.Key + 1, open[i].ColumnEnd);
                }
            }
            else
            {
                done.AddRange(open);
                open = parts;
            }
        }

        done.AddRange(open);
        return done;
    }

    private sealed record Step(List<Cell> Cells);

    private readonly record struct Cell(CellSource Source, CellPosition Position, string Before, string After, bool WasOpen);
}

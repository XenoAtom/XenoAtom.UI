// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>
/// What a <see cref="CellGrid"/> shows: cells with the number of a row and of a column. The grid asks only for cells near the view, so a source can have a million rows and keep nothing for those
/// that are empty.
/// </summary>
/// <remarks>
/// <para>For plain data <see cref="Create(int, int, Func{CellPosition, string})"/> is enough. A document with styles derives from this class.</para>
/// <para>A source can also show what another one has, such as a part of it or the same cells in another order: it asks the other one in its own methods.</para>
/// <para>All calls come on the thread of the user interface.</para>
/// </remarks>
/// <example>
/// <code>
/// sealed class Table(double[,] values) : CellSource(new CellAxis(values.GetLength(0), 24), new CellAxis(values.GetLength(1), 90))
/// {
///     public override void Show(CellPosition cell, in CellWriter writer)
///     {
///         var value = values[cell.Row, cell.Column];
///         if (value &lt; 0)
///         {
///             writer.Fill(ThemeColor.FaultSoft);
///         }
///
///         writer.Text(GetText(cell), new CellTextStyle { Kind = TextKind.Numeric, Align = TextAlign.End, Long = LongText.Hashes });
///     }
///
///     public override string GetText(CellPosition cell) => values[cell.Row, cell.Column].ToString("0.00");
/// }
/// </code>
/// </example>
public abstract class CellSource
{
    // So many changes are kept for the grids. Who has missed more draws everything again.
    private const int KeptChanges = 2048;

    private readonly State<long> _version = new(0);
    private readonly List<CellRange> _changes = [];

    /// <summary>Creates a source.</summary>
    /// <param name="rows">The rows, with their sizes.</param>
    /// <param name="columns">The columns, with their sizes.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    protected CellSource(CellAxis rows, CellAxis columns)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(columns);
        (Rows, Columns) = (rows, columns);
    }

    /// <summary>Gets the rows: how many there are, and how high each one is.</summary>
    public CellAxis Rows { get; }

    /// <summary>Gets the columns.</summary>
    public CellAxis Columns { get; }

    /// <summary>Gets the ranges that are one cell, or <see langword="null"/>. The first cell of a range has the content.</summary>
    public virtual CellMerges? Merges => null;

    /// <summary>Shows a cell. The grid calls it for the cells near the view, and again when something has changed that it reads.</summary>
    /// <param name="cell">The cell.</param>
    /// <param name="writer">Takes what is in it. What is empty writes nothing.</param>
    /// <remarks>Change nothing here. It can be called several times for one picture.</remarks>
    public abstract void Show(CellPosition cell, in CellWriter writer);

    /// <summary>Gets the text of a cell, as the clipboard, a screen reader, an agent and a test get it.</summary>
    /// <param name="cell">The cell.</param>
    /// <returns>The text, or an empty one.</returns>
    public abstract string GetText(CellPosition cell);

    /// <summary>Gets whether a cell is empty, so that a long text beside it can go over it.</summary>
    /// <param name="cell">The cell.</param>
    /// <returns>Whether nothing is in it. The base class asks for its text, so a source that knows it without one overrides this.</returns>
    public virtual bool IsEmpty(CellPosition cell) => GetText(cell).Length == 0;

    /// <summary>Gets the cells that are in use, or <see langword="null"/> for all. Ctrl+End goes to its last cell, and who copies a whole sheet copies only these.</summary>
    public virtual CellRange? UsedRange => null;

    /// <summary>Finds the cell to which Ctrl and an arrow go: the last one before a gap, or the first one after it.</summary>
    /// <param name="start">Where the keys are.</param>
    /// <param name="direction">The way.</param>
    /// <param name="toFilled">Whether to find the next cell with something in it, and otherwise the next empty one.</param>
    /// <returns>The cell, or <see langword="null"/> when there is none up to the end.</returns>
    /// <remarks>The base class goes from cell to cell and asks <see cref="IsEmpty"/>. A source with many rows that knows where its cells are overrides this.</remarks>
    public virtual CellPosition? FindEdge(CellPosition start, CellDirection direction, bool toFilled)
    {
        var isVertical = direction is CellDirection.Up or CellDirection.Down;
        var (step, count) = (direction is CellDirection.Down or CellDirection.End ? 1 : -1, (isVertical ? Rows : Columns).Count);
        for (var line = (isVertical ? start.Row : start.Column) + step; line >= 0 && line < count; line += step)
        {
            var cell = isVertical ? start with { Row = line } : start with { Column = line };
            if (IsEmpty(cell) != toFilled)
            {
                return cell;
            }
        }

        return null;
    }

    /// <summary>Gets whether a text can go over the empty cells beside it. When none does, nobody has to look for one that begins outside of the view.</summary>
    internal virtual bool HasLongTexts => true;

    /// <summary>The user has given rows or columns another size. It is called once, when the hand lets go.</summary>
    /// <param name="axis">Either <see cref="Rows"/> or <see cref="Columns"/>.</param>
    /// <param name="first">The first one.</param>
    /// <param name="count">The number of them.</param>
    /// <param name="size">The size.</param>
    /// <returns>Whether they have the size now. A sheet that is locked says no, and everything goes back.</returns>
    /// <remarks>The base class calls <see cref="CellAxis.SetSize"/>. A document that can undo it keeps the sizes from before.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="axis"/> is <see langword="null"/>.</exception>
    public virtual bool ResizeLines(CellAxis axis, int first, int count, double size)
    {
        ArgumentNullException.ThrowIfNull(axis);
        axis.SetSize(first, count, size);
        return true;
    }

    /// <summary>Says that cells have another content. What nobody sees costs next to nothing, so call it for each one that has changed.</summary>
    /// <param name="range">The cells.</param>
    /// <remarks>What <see cref="Show"/> reads from a <see cref="State{T}"/> or a bindable property needs no call: the grid hears of it by itself.</remarks>
    public void Invalidate(CellRange range)
    {
        _version.VerifyAccess();
        if (_changes.Count == KeptChanges)
        {
            _changes.RemoveRange(0, KeptChanges / 2);
        }

        _changes.Add(range);
        _version.Value++;
    }

    /// <summary>Says that one cell has another content.</summary>
    /// <param name="cell">The cell.</param>
    public void Invalidate(CellPosition cell) => Invalidate(new CellRange(cell));

    /// <summary>Says that all cells can have another content.</summary>
    public void Invalidate() => Invalidate(CellRange.All);

    /// <summary>Makes a source that shows the texts of a function.</summary>
    /// <param name="rows">The number of rows.</param>
    /// <param name="columns">The number of columns.</param>
    /// <param name="getText">Gets the text of a cell.</param>
    /// <returns>The source.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="getText"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A number is negative.</exception>
    /// <example>
    /// <code>
    /// var matrix = new double[10_000, 500];
    /// var source = CellSource.Create(10_000, 500, cell => matrix[cell.Row, cell.Column].ToString("0.00"));
    /// </code>
    /// </example>
    public static CellSource Create(int rows, int columns, Func<CellPosition, string> getText)
    {
        ArgumentNullException.ThrowIfNull(getText);
        return new TextSource(rows, columns, getText);
    }

    /// <summary>Lets the current run hear of each change.</summary>
    internal void Watch() => _ = _version.Value;

    /// <summary>Gets the cells that have changed since the last time.</summary>
    /// <param name="position">Where the caller has read up to, and -1 at first.</param>
    /// <param name="changes">The changes.</param>
    /// <returns>Whether they are known. Otherwise all cells can be other ones.</returns>
    internal bool TryGetChanges(ref long position, out ReadOnlySpan<CellRange> changes)
    {
        var (last, old) = (_version.Value, position);
        position = last;
        var count = last - old;
        if (old < 0 || count > _changes.Count)
        {
            changes = default;
            return false;
        }

        changes = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_changes)[(_changes.Count - (int)count)..];
        return true;
    }

    private sealed class TextSource(int rows, int columns, Func<CellPosition, string> getText) : CellSource(new CellAxis(rows, 24), new CellAxis(columns, 88))
    {
        internal override bool HasLongTexts => false;

        public override void Show(CellPosition cell, in CellWriter writer) => writer.Text(getText(cell));

        public override string GetText(CellPosition cell) => getText(cell) ?? "";
    }
}

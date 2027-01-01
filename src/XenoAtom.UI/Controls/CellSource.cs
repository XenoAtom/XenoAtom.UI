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
/// <para>Cells that come late, such as those of a server, say so with <see cref="IsLoaded"/>, and <see cref="LoadAsync"/> gets them. <see cref="CellPages{T}"/> keeps what has come.</para>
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

    // Who looks for cells in a range does not want the base class to go on behind it.
    private (CellDirection Direction, int End)? _wayEnd;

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

    /// <summary>
    /// Gets whether a cell is here. By default all are. While one is not, the grid shows a quiet bar in its place, asks <see cref="LoadAsync"/> for it when it comes near the view, and calls no other method for
    /// its content. Nobody can write into it, and it is not taken for an empty one.
    /// </summary>
    /// <param name="cell">The cell.</param>
    /// <returns>Whether its content is known.</returns>
    public virtual bool IsLoaded(CellPosition cell) => true;

    /// <summary>Gets cells that are not here yet. When the task has ended, the grid shows them.</summary>
    /// <param name="range">The cells. Some of them can be here already.</param>
    /// <param name="cancellationToken">Ends the request when nobody needs it any more, for example because the user has scrolled on.</param>
    /// <returns>A task that ends when the cells are here. When it fails, the cells have a sign for it, and <see cref="CellGrid.LoadError"/> tells why. A press on one of them asks again.</returns>
    /// <remarks>
    /// A grid has a few such requests at the same time, never one for each cell. When cells are still not here after it, nobody asks again until <see cref="Invalidate(CellRange)"/> names them. So a source that
    /// gets its cells by itself does not need this method: it calls <see cref="Invalidate(CellRange)"/> when some have come.
    /// </remarks>
    public virtual ValueTask LoadAsync(CellRange range, CancellationToken cancellationToken) => default;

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

    /// <summary>
    /// Gets the cells that are in use, an empty range when nothing is in the sheet, or <see langword="null"/> when nobody knows it. Ctrl+End goes to its last cell, and who copies or empties a whole sheet does
    /// it only with these. Without it, nobody can empty more than 20,000,000 cells at once.
    /// </summary>
    public virtual CellRange? UsedRange => null;

    /// <summary>Finds the cell to which Ctrl and an arrow go: the last one before a gap, or the first one after it.</summary>
    /// <param name="start">Where the keys are.</param>
    /// <param name="direction">The way.</param>
    /// <param name="toFilled">Whether to find the next cell with something in it, and otherwise the next empty one.</param>
    /// <returns>The cell, or <see langword="null"/> when there is none up to the end.</returns>
    /// <remarks>
    /// The base class goes from cell to cell and asks <see cref="IsEmpty"/>. A source with many rows that knows where its cells are overrides this. The way ends at a cell that is not loaded, because nobody knows
    /// what is in it.
    /// </remarks>
    public virtual CellPosition? FindEdge(CellPosition start, CellDirection direction, bool toFilled)
    {
        var isVertical = direction is CellDirection.Up or CellDirection.Down;
        var (step, count) = (direction is CellDirection.Down or CellDirection.End ? 1 : -1, (isVertical ? Rows : Columns).Count);
        count = _wayEnd is var (way, end) && way == direction ? Math.Min(count, end) : count;
        for (var line = (isVertical ? start.Row : start.Column) + step; line >= 0 && line < count; line += step)
        {
            var cell = isVertical ? start with { Row = line } : start with { Column = line };
            if (!IsLoaded(cell) || IsEmpty(cell) != toFilled)
            {
                return cell;
            }
        }

        return null;
    }

    /// <summary>Gets whether somebody can write into a cell. By default nobody can.</summary>
    /// <param name="cell">The cell.</param>
    /// <returns>Whether it can have another value.</returns>
    public virtual bool CanWrite(CellPosition cell) => false;

    /// <summary>Gets the text that somebody gets to write on with, such as a formula where <see cref="GetText"/> is its result.</summary>
    /// <param name="cell">The cell.</param>
    /// <returns>The text. By default it is the one of <see cref="GetText"/>.</returns>
    public virtual string GetEditText(CellPosition cell) => GetText(cell);

    /// <summary>Makes what somebody writes with in a cell. By default it is a <see cref="CellTextEditor"/>.</summary>
    /// <param name="cell">The cell.</param>
    /// <param name="start">How the edit begins.</param>
    /// <returns>The editor, or <see langword="null"/> when nobody can write now.</returns>
    public virtual CellEditor? CreateEditor(CellPosition cell, CellEditStart start) => new CellTextEditor(start.Text ?? GetEditText(cell) ?? "");

    /// <summary>Gives a cell another value. For a source whose cells are texts, this and <see cref="CanWrite"/> are all that editing, pasting, filling and clearing need.</summary>
    /// <param name="cell">The cell.</param>
    /// <param name="text">What somebody has written. It is empty for a cell that becomes empty.</param>
    /// <returns><see langword="null"/> when it is done, and otherwise what is wrong, for the user. Then the cell still has its value.</returns>
    /// <exception cref="NotSupportedException">The source says with <see cref="CanWrite"/> that somebody can write, and has neither this method nor <see cref="Write"/>.</exception>
    public virtual string? SetText(CellPosition cell, string text)
        => throw new NotSupportedException($"{GetType().Name} needs {nameof(SetText)} or {nameof(Write)}, because its {nameof(CanWrite)} says that somebody can write.");

    /// <summary>
    /// Writes all that somebody does at once: a value, the clipboard, a hundred cells that are filled. All of it is done, or nothing. The grid has asked <see cref="CanWrite"/> for each cell before.
    /// </summary>
    /// <param name="change">What somebody does.</param>
    /// <returns><see langword="null"/> when it is done, and otherwise what is wrong, for the user.</returns>
    /// <remarks>
    /// The base class calls <see cref="SetText"/> for each cell, and when one is refused it writes the former texts back. So <see cref="SetText"/> has to take each text that a cell has had. A document that has
    /// more than texts, or its own steps of undo, overrides this. The grid draws the cells again that the change names. For others that are different now, call <see cref="Invalidate(CellRange)"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="change"/> is <see langword="null"/>.</exception>
    public virtual string? Write(CellChange change)
    {
        ArgumentNullException.ThrowIfNull(change);

        // All is read before the first write, because a range can be moved over a part of itself. The origin becomes empty at the end: when a text is refused at its new place, it is still at the old one.
        var texts = new List<(CellSource Source, CellPosition Cell, string Text)>();
        foreach (var cell in change.Cells)
        {
            texts.Add((this, cell, change.GetText(cell)));
        }

        foreach (var cell in change.GetEmptied())
        {
            texts.Add((change.OriginSource!, cell, ""));
        }

        var before = new List<string>(texts.Count);
        for (var i = 0; i < texts.Count; i++)
        {
            var (source, cell, text) = texts[i];
            before.Add(source.GetEditText(cell) ?? "");
            if (before[i] == text || source.SetText(cell, text) is not { } error)
            {
                continue;
            }

            for (i--; i >= 0; i--)
            {
                (source, cell, text) = texts[i];
                if (before[i] != text)
                {
                    // The source can refuse a text that it has had from the start.
                    _ = source.SetText(cell, before[i]);
                    source.Invalidate(cell);
                }
            }

            return error;
        }

        return null;
    }

    /// <summary>Gets what else than a text this source can read from the clipboard, by the names of the formats. The first ones are asked first, and each that is there comes with <see cref="CellChange.Clipboard"/>.</summary>
    public virtual IReadOnlyList<string> PasteFormats => [];

    /// <summary>Somebody presses a cell with the main button, before the grid does anything with it. A source that draws a check box or a link answers here.</summary>
    /// <param name="cell">The cell, and for merged cells the first of them.</param>
    /// <param name="press">Where and how.</param>
    /// <returns>Whether it was for the cell. Then nothing is selected, and no edit begins.</returns>
    public virtual bool Press(CellPosition cell, in CellPress press) => false;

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

    /// <summary>The user opens or closes a group of rows or columns. A source that loads the lines of a group only then begins with it here.</summary>
    /// <param name="axis">Either <see cref="Rows"/> or <see cref="Columns"/>.</param>
    /// <param name="outline">The group as it is now.</param>
    /// <param name="isOpen">Whether it opens.</param>
    /// <remarks>The base class calls <see cref="CellOutlines.Open"/> or <see cref="CellOutlines.Close"/>. Without this the group stays as it is.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="axis"/> is <see langword="null"/>.</exception>
    public virtual void OpenOutline(CellAxis axis, CellOutline outline, bool isOpen)
    {
        ArgumentNullException.ThrowIfNull(axis);
        if (isOpen)
        {
            axis.Outlines.Open(outline.First, outline.Level);
        }
        else
        {
            axis.Outlines.Close(outline.First, outline.Level);
        }
    }

    /// <summary>The user opens all groups up to a level, and closes the others.</summary>
    /// <param name="axis">Either <see cref="Rows"/> or <see cref="Columns"/>.</param>
    /// <param name="count">How many levels are open.</param>
    /// <remarks>The base class calls <see cref="CellOutlines.ShowLevels"/>.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="axis"/> is <see langword="null"/>.</exception>
    public virtual void ShowOutlineLevels(CellAxis axis, int count)
    {
        ArgumentNullException.ThrowIfNull(axis);
        axis.Outlines.ShowLevels(count);
    }

    /// <summary>Gets whether somebody can move rows or columns to another place. By default nobody can. When somebody can, the titles of selected ones are held and dragged.</summary>
    /// <param name="axis">Either <see cref="Rows"/> or <see cref="Columns"/>.</param>
    /// <returns>Whether <see cref="MoveLines"/> can do it.</returns>
    public virtual bool CanMoveLines(CellAxis axis) => false;

    /// <summary>Somebody brings rows or columns to another place. The source moves what is in them, and calls <see cref="CellAxis.Move"/> in the same step.</summary>
    /// <param name="axis">Either <see cref="Rows"/> or <see cref="Columns"/>.</param>
    /// <param name="first">The first one.</param>
    /// <param name="count">The number of them.</param>
    /// <param name="newIndex">Where the first one of them is after that. It is never the same place, and never one that would tear merged cells.</param>
    /// <returns><see langword="null"/> when it is done, and otherwise what is wrong, for the user. Then everything is where it was.</returns>
    /// <exception cref="NotSupportedException">The source says with <see cref="CanMoveLines"/> that somebody can do it, and does not have this method.</exception>
    public virtual string? MoveLines(CellAxis axis, int first, int count, int newIndex)
        => throw new NotSupportedException($"{GetType().Name} needs {nameof(MoveLines)}, because its {nameof(CanMoveLines)} says that somebody can move lines.");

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

    /// <summary>Makes a source that shows the texts of a function, and in which somebody can write.</summary>
    /// <param name="rows">The number of rows.</param>
    /// <param name="columns">The number of columns.</param>
    /// <param name="getText">Gets the text of a cell.</param>
    /// <param name="setText">Gives a cell another value. It returns <see langword="null"/>, or what is wrong with the text, for the user.</param>
    /// <returns>The source.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A number is negative.</exception>
    /// <example>
    /// <code>
    /// var matrix = new double[10_000, 500];
    /// var source = CellSource.Create(
    ///     10_000,
    ///     500,
    ///     cell => matrix[cell.Row, cell.Column].ToString("0.00"),
    ///     (cell, text) =>
    ///     {
    ///         if (!double.TryParse(text.Length == 0 ? "0" : text, out var value))
    ///         {
    ///             return "Write a number.";
    ///         }
    ///
    ///         matrix[cell.Row, cell.Column] = value;
    ///         return null;
    ///     });
    /// </code>
    /// </example>
    public static CellSource Create(int rows, int columns, Func<CellPosition, string> getText, Func<CellPosition, string, string?> setText)
    {
        ArgumentNullException.ThrowIfNull(getText);
        ArgumentNullException.ThrowIfNull(setText);
        return new TextSource(rows, columns, getText) { Setter = setText };
    }

    /// <summary>Gets whether a cell is here, and nothing is in it.</summary>
    internal bool IsKnownEmpty(CellPosition cell) => IsLoaded(cell) && IsEmpty(cell);

    /// <summary>Finds the next cell with something in it, down or to the end of a row. Behind the last line of interest it can find one or not.</summary>
    internal CellPosition? FindFilled(CellPosition start, CellDirection direction, int end)
    {
        _wayEnd = (direction, end);
        try
        {
            return FindEdge(start, direction, toFilled: true);
        }
        finally
        {
            _wayEnd = null;
        }
    }

    /// <summary>Finds merged cells in a range whose first cell is not here. It is outside of the range when it is hidden, and has the content that the others show.</summary>
    internal void FindMissingContent(CellRange range, ref List<CellRange>? results)
    {
        if (Merges is not { Count: > 0 } merges)
        {
            return;
        }

        var found = new List<CellRange>();
        merges.FindIn(range, found);
        foreach (var merged in found)
        {
            if (!range.Contains(merged.Start) && range.Contains(merges.FindShown(merged)) && !IsLoaded(merged.Start))
            {
                (results ??= []).Add(new CellRange(merged.Start));
            }
        }
    }

    /// <summary>Finds the first cell of a range that is not here.</summary>
    internal CellPosition? FindMissing(CellRange range)
    {
        for (var row = range.Row; row < range.RowEnd; row++)
        {
            for (var column = range.Column; column < range.ColumnEnd; column++)
            {
                if (new CellPosition(row, column) is var cell && !IsLoaded(cell))
                {
                    return cell;
                }
            }
        }

        return null;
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
        public Func<CellPosition, string, string?>? Setter { get; init; }

        internal override bool HasLongTexts => false;

        public override bool CanWrite(CellPosition cell) => Setter is not null;

        public override string? SetText(CellPosition cell, string text) => Setter!(cell, text);

        public override void Show(CellPosition cell, in CellWriter writer) => writer.Text(getText(cell));

        public override string GetText(CellPosition cell) => getText(cell) ?? "";
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

public sealed partial class DataGrid<T, TKey>
{
    /// <summary>More cells than this do not go into the clipboard, and not out of it: their text alone would take the memory.</summary>
    private const long MostCopied = 5_000_000;

    // The range goes from the row where a selection with Shift begins to the current row, and from this column to the current one. Without one it begins at the current column.
    private DataGridColumn? _startColumn;

    // The column where the range ends. When the app has gone to another one since, nothing but its cell is selected.
    private DataGridColumn? _endColumn;

    // Whether the items have moved so that others are between the corners now.
    private bool _hasLostRange;

    // Where the corners have to be after the changes that the rows follow now: the start, and the current row.
    private (int Start, int Current)? _corners;

    private CellRangeDrag? _cellDrag;
    private CellHint? _hint;

    // The column under the pointer while a press opens a menu.
    private DataGridColumn? _menuColumn;

    /// <summary>
    /// Gets or sets whether somebody selects whole rows or a range of cells. With <see cref="DataGridSelectionUnit.Cells"/> the arrows with Shift, a press with Shift and a drag select cells as in a
    /// spreadsheet, and the clipboard goes both ways. Then <see cref="ItemsView.SelectionMode"/> does nothing, and no row is dragged.
    /// </summary>
    [Bindable]
    public partial DataGridSelectionUnit SelectionUnit { get; set; }

    /// <summary>
    /// Gets the selected cells, or <see langword="null"/> while <see cref="SelectionUnit"/> is <see cref="DataGridSelectionUnit.Rows"/>, and when a corner has no item that is here. The corners follow
    /// their items when others come or go. When another order or another filter puts other items between them, only the current cell stays selected.
    /// </summary>
    [Bindable]
    public partial DataGridRange<TKey>? SelectedCells { get; private set; }

    /// <summary>Gets a number that changes when other cells are selected.</summary>
    [Bindable]
    private partial int CellsVersion { get; set; }

    internal override bool SelectsCells => SelectionUnit == DataGridSelectionUnit.Cells;

    /// <summary>A drag selects cells, also in something that somebody can carry.</summary>
    internal override bool UsesDrag => SelectsCells || base.UsesDrag;

    /// <summary>Selects a range of cells, and scrolls to its end.</summary>
    /// <param name="range">The corners. The end gets the keyboard.</param>
    /// <returns>Whether both items are here. Otherwise nothing changes.</returns>
    /// <exception cref="ArgumentException">A column is not one of this grid, or cannot be seen.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or <see cref="SelectionUnit"/> is not <see cref="DataGridSelectionUnit.Cells"/>.</exception>
    public bool SelectCells(DataGridRange<TKey> range)
    {
        VerifyAccess();
        if (!SelectsCells)
        {
            throw new InvalidOperationException($"{this} selects rows. Set {nameof(SelectionUnit)} to {nameof(DataGridSelectionUnit)}.{nameof(DataGridSelectionUnit.Cells)} first.");
        }

        foreach (var column in (ReadOnlySpan<DataGridColumn>)[range.StartColumn, range.EndColumn])
        {
            if (column is null || _columns.IndexOf(column) < 0 || !column.IsVisible)
            {
                throw new ArgumentException($"{column?.ToString() ?? "null"} is not a visible column of {this}.", nameof(range));
            }
        }

        Sync();
        var (start, end) = (IndexOf(range.StartKey), IndexOf(range.EndKey));
        if (start < 0 || end < 0)
        {
            return false;
        }

        SetCells(start, range.StartColumn, end, range.EndColumn, ControlMotions.Scroll);
        _columns.Show(range.EndColumn);
        return true;
    }

    /// <summary>
    /// Copies the selected rows, or the selected cells, as lines with tabs between the cells, which each spreadsheet takes. Without a selected row it is the current one. Ctrl+C does the same, and ⌘+C on
    /// a Mac.
    /// </summary>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>
    /// Whether they are in the clipboard. They are not when there is nothing to copy, when it is more than 5,000,000 cells, when there is no clipboard, or when the items get another order or become fewer while it
    /// waits for some that are not here.
    /// </returns>
    /// <remarks>
    /// Items that are not here are loaded for it when they are in a range of cells, or after <see cref="ItemSelection{TKey}.SetAll"/>. Of single selected rows, those are left out. The task fails with what
    /// the function of the <see cref="PagedItems{T}"/> throws.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The task fails with it when the system refuses, for example because another program holds the clipboard.</exception>
    /// <exception cref="OperationCanceledException">The task ends with it when the wait has ended, or the application.</exception>
    public Task<bool> CopyAsync(CancellationToken cancellationToken = default) => CopyAsync(isByKey: false, cancellationToken);

    private async Task<bool> CopyAsync(bool isByKey, CancellationToken cancellationToken)
    {
        VerifyAccess();
        if (SystemWindow?.Application?.Clipboard is not { } clipboard || PlanCopy() is not { } copy)
        {
            return false;
        }

        while (AddLines(copy) is > 0 and var missing)
        {
            IReadOnlyList<T>? items;
            try
            {
                items = await LoadRowsAsync(copy.Row, missing, cancellationToken).ConfigureAwait(true);
            }
            catch (Exception exception) when (isByKey && exception is not OperationCanceledException)
            {
                // It says so as long as somebody sees the grid.
                return Refuse(UIStrings.Of(this).CellsNotLoaded, Bind.CurrentIndex.Peek(), PeekActiveColumn());
            }

            if (items is null || SystemWindow is null)
            {
                return false;
            }

            Sync();
            if (copy.Order != OrderVersion || copy.End > RowCount || items.Count < missing)
            {
                // What was copied before is no longer what is there. The server can tell it with fewer items before the grid has heard of it.
                return false;
            }

            AddLoaded(copy, items);
            copy.Row += missing;
        }

        if (copy.Lines == 0)
        {
            return false;
        }

        // A line break at the end ends the last row. When nothing is in this row, it needs one of its own.
        var text = copy.Text.Length > 0 && copy.Text[^1] == '\n' ? copy.Text.Append('\n') : copy.Text;
        await clipboard.SetAsync(new ClipboardData { Text = text.ToString() }, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Writes the lines of the clipboard into the cells: one value into all selected ones, and several from the first selected cell on. Lines that fit several times into the selected range are repeated.
    /// Ctrl+V does the same, and ⌘+V on a Mac.
    /// </summary>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>
    /// Whether it is done. It is not while the grid selects rows, when the clipboard has no text, when there is no room, or when a cell cannot take its value. Then the grid says why beside this cell, and
    /// nothing is written. It is not done completely either when a value is the key of an item, and the app puts the item and others into the list with it so that nobody can tell which one it is: then the
    /// values after the key are left out.
    /// </returns>
    /// <remarks>
    /// Each column reads its texts first, see <see cref="DataGridColumn{T}.ReadText"/>. When all can be read, each value goes to the app as if somebody had written it in the cell. The value is for the item
    /// with the same key, also when the app has put another object in its place, or when the items have another order after the values before it.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The task fails with it when the system refuses, for example because another program holds the clipboard.</exception>
    /// <exception cref="OperationCanceledException">The task ends with it when the wait has ended, or the application.</exception>
    public async Task<bool> PasteAsync(CancellationToken cancellationToken = default)
    {
        VerifyAccess();
        if (!SelectsCells || SystemWindow?.Application?.Clipboard is not { } clipboard || !EndEdit(keeps: true))
        {
            return false;
        }

        // Where it goes is known now. The clipboard can need a while.
        Sync();
        UpdateCells();
        var (selected, before) = (Bind.SelectedCells.Peek(), FindRange());
        var text = await clipboard.GetTextAsync(cancellationToken).ConfigureAwait(true);
        if (SystemWindow is null || string.IsNullOrEmpty(text) || _edit is not null)
        {
            return false;
        }

        Sync();
        UpdateCells();
        return FindRange() is { } range && before is { } old && range.HasSizeOf(old) && Bind.SelectedCells.Peek() == selected && Paste(range, TabText.Parse(text));
    }

    /// <summary>Gets the column to which the keys have gone. It is the first one before they have gone to any.</summary>
    private DataGridColumn? PeekActiveColumn() => _columns.PeekCurrent() ?? (_columns.Bind.Places.Peek() is { Items.Length: > 0 } places ? places.Items[0].Column : null);

    /// <summary>Selects the cells between two corners, and the second one is the current cell.</summary>
    private void SetCells(int startRow, DataGridColumn startColumn, int endRow, DataGridColumn endColumn, Motion? motion)
    {
        SetCurrent(endRow, motion, keepsCells: true);
        RangeStart = startRow;
        _columns.Current = endColumn;
        (_startColumn, _endColumn) = (startColumn, endColumn);
        UpdateCells();
    }

    /// <summary>Lets only the current cell be selected.</summary>
    private void Collapse()
    {
        RangeStart = Bind.CurrentIndex.Peek();
        (_startColumn, _endColumn) = (null, PeekActiveColumn());
    }

    /// <summary>Finds the selected cells as they are shown, or <see langword="null"/> when there are none.</summary>
    private CellBox? FindRange()
    {
        if (!SelectsCells || _columns.Bind.Places.Peek() is not { Items.Length: > 0 } places || Bind.CurrentIndex.Peek() is not (>= 0 and var row) || row >= RowCount)
        {
            return null;
        }

        var column = places.IndexOf(PeekActiveColumn());
        var from = _startColumn is null ? column : places.IndexOf(_startColumn) is >= 0 and var start ? start : column;
        var top = (uint)RangeStart < (uint)RowCount ? RangeStart : row;
        return new CellBox(Math.Min(top, row), Math.Max(top, row) + 1, Math.Min(from, column), Math.Max(from, column) + 1, row, column, top, from);
    }

    /// <summary>Tells the app and the rows which cells are selected now.</summary>
    private void UpdateCells()
    {
        _ = FindCells();
        CellsVersion = Bind.CellsVersion.Peek() + 1;
    }

    /// <summary>Finds the selected cells, and tells the app.</summary>
    private CellBox? FindCells()
    {
        using var untracked = Run.Untracked();
        if (SelectsCells && !ReferenceEquals(_endColumn, PeekActiveColumn()))
        {
            // The app has gone to another column.
            Collapse();
        }

        var found = FindRange();
        DataGridRange<TKey>? selected = null;
        if (found is { } range && GetKeyAt(FindItem(range.StartRow, range.Row)) is (true, { } start) && GetKeyAt(FindItem(range.Row, range.StartRow)) is (true, { } end))
        {
            var places = _columns.Places!;
            selected = new DataGridRange<TKey>(start, places.Items[range.StartColumn].Column, end, places.Items[range.Column].Column);
        }

        SelectedCells = selected;
        return found;

        // A corner can be the header of a group. Then the nearest item of the range counts.
        int FindItem(int row, int other)
        {
            while (row != other && GetKind(row) == RowKind.Header)
            {
                row += Math.Sign(other - row);
            }

            return row;
        }
    }

    /// <summary>Shows the rows in view which of their cells are selected.</summary>
    private void ShowCells()
    {
        _ = CellsVersion;
        _ = CurrentColumn;
        if (!SelectsCells && Bind.SelectedCells.Peek() is null)
        {
            return;
        }

        var found = FindCells();
        foreach (var row in Rows.Rows)
        {
            if (row is not DataGridRow cells)
            {
                continue;
            }

            var index = row.Index;
            cells.ShowSelected(found is { } range && index >= range.Top && index < range.Bottom
                ? new DataGridCells.RowCells(
                    range.First,
                    range.End,
                    index == range.Row ? range.Column : -1,
                    index == range.Top || GetKind(index - 1) == RowKind.Header,
                    index == range.Bottom - 1 || GetKind(index + 1) == RowKind.Header)
                : default);
        }
    }

    /// <inheritdoc/>
    private protected override void OnWentWithCells(bool extends)
    {
        _startColumn = extends ? _startColumn ?? PeekActiveColumn() : null;
        _endColumn = PeekActiveColumn();
        UpdateCells();
    }

    /// <inheritdoc/>
    private protected override void OnChanging(in ListChange change)
    {
        var (start, current) = _corners ?? (RangeStart, Bind.CurrentIndex.Peek());
        if (!SelectsCells || _hasLostRange || start < 0 || start == current)
        {
            return;
        }

        var (top, bottom) = (Math.Min(start, current), Math.Max(start, current) + 1);
        switch (change.Kind)
        {
            case ListChangeKind.Insert:
                _corners = (start + (change.Index <= start ? change.Count : 0), current + (change.Index <= current ? change.Count : 0));
                break;
            case ListChangeKind.Remove when Contains(change, start) || Contains(change, current):
            case ListChangeKind.Move when Math.Min(change.Index, change.OldIndex) < bottom && Math.Max(change.Index, change.OldIndex) + change.Count > top && !IsAcross(change, top, bottom):
                // A corner has gone, or another item is between them.
                _hasLostRange = true;
                break;
            case ListChangeKind.Remove:
                _corners = (start - (change.Index < start ? change.Count : 0), current - (change.Index < current ? change.Count : 0));
                break;
            case ListChangeKind.Move when IsAcross(change, top, bottom):
                var by = change.OldIndex < change.Index ? -change.Count : change.Count;
                _corners = (start + by, current + by);
                break;
            default:
                _corners = (start, current);
                break;
        }

        static bool Contains(in ListChange change, int row) => row >= change.Index && row < change.Index + change.Count;

        // From one side of the range to the other one.
        static bool IsAcross(in ListChange change, int top, int bottom)
            => change.OldIndex < change.Index ? change.OldIndex + change.Count <= top && change.Index + change.Count >= bottom : change.OldIndex >= bottom && change.Index <= top;
    }

    /// <inheritdoc/>
    private protected override void OnFoundAgain(bool isReset)
    {
        // An app can also sort its list by writing each item to another place. Then the corners are where no change has brought them.
        var hasLost = isReset || _hasLostRange || (_corners is { } corners && corners != (RangeStart, Bind.CurrentIndex.Peek()));
        FieldHelper.Clear(ref _corners);
        _hasLostRange = false;
        if (!SelectsCells)
        {
            return;
        }

        if (hasLost)
        {
            Collapse();
        }

        UpdateCells();
    }

    /// <summary>Does what the keys do with a range of cells.</summary>
    /// <returns>Whether nothing more is to do with the key.</returns>
    private bool OnCellsKey(ref KeyEvent e)
    {
        var extends = (e.Modifiers & KeyModifiers.Shift) != 0;
        var modifiers = e.Modifiers & ~KeyModifiers.Shift;
        if (_columns.Bind.Places.Peek() is not { Items.Length: > 0 and var count } places)
        {
            return false;
        }

        switch (e.Key)
        {
            case Key.Left or Key.Right when modifiers == KeyModifiers.None || modifiers == PrimaryKey:
                var step = (e.Key == Key.Right) != IsRightToLeft ? 1 : -1;
                var column = modifiers == KeyModifiers.None ? places.IndexOf(PeekActiveColumn()) + step : step > 0 ? count - 1 : 0;

                // At the edge the key is used too: with Shift nobody means anything else.
                e.IsHandled = GoToColumn(column, extends) || extends;
                break;
            case Key.Home or Key.End when modifiers == KeyModifiers.None:
                _ = GoToColumn(e.Key == Key.Home ? 0 : count - 1, extends);
                e.IsHandled = true;
                break;
            case Key.A when e.Modifiers == PrimaryKey:
                SelectAllCells(places);
                e.IsHandled = true;
                break;
            case Key.C when e.Modifiers == PrimaryKey:
                e.IsHandled = true;
                CopyByKey();
                break;
            case Key.V when e.Modifiers == PrimaryKey:
                e.IsHandled = true;
                PasteByKey();
                break;
        }

        return e.IsHandled;
    }

    private bool GoToColumn(int place, bool extends)
    {
        if (_columns.Bind.Places.Peek() is not { } places || (uint)place >= (uint)places.Items.Length)
        {
            return false;
        }

        UpdateCells();
        var (column, current) = (places.Items[place].Column, Bind.CurrentIndex.Peek());
        SetCells(extends && RangeStart >= 0 ? RangeStart : current, extends ? _startColumn ?? PeekActiveColumn()! : column, current, column, ControlMotions.Scroll);
        _columns.Show(column);
        return true;
    }

    private void SelectAllCells(ColumnPlaces places)
    {
        var (first, last) = (0, RowCount - 1);
        while (first <= last && GetKind(first) == RowKind.Header)
        {
            first++;
        }

        while (first <= last && GetKind(last) == RowKind.Header)
        {
            last--;
        }

        if (first <= last)
        {
            // The view stays where it is.
            SetCells(last, places.Items[^1].Column, first, places.Items[0].Column, motion: null);
        }
    }

    /// <summary>A press has made a cell the current one. A drag can go on from it.</summary>
    private void PressCell(DataGridColumn column, in PointerEvent e)
    {
        _endColumn = column;
        UpdateCells();
        if (e is { Button: PointerButton.Left, Kind: not PointerKind.Touch, ClickCount: 1 })
        {
            (_cellDrag ??= new CellRangeDrag(this, _columns, ExtendTo)).Press(column, e);
        }
    }

    private void ExtendTo(int row, DataGridColumn column)
    {
        Sync();
        if (!SelectsCells || row >= RowCount || GetKind(row) == RowKind.Header)
        {
            return;
        }

        ForgetClick();
        var start = RangeStart >= 0 ? RangeStart : Bind.CurrentIndex.Peek();
        if (row != Bind.CurrentIndex.Peek() || !ReferenceEquals(column, PeekActiveColumn()))
        {
            SetCells(start, _startColumn ?? PeekActiveColumn()!, row, column, motion: null);
        }
    }

    private void EndCellDrag(ref PointerEvent e)
    {
        if (_cellDrag is { IsPressed: true } drag && e.Button == PointerButton.Left)
        {
            drag.End();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (_cellDrag is not { IsPressed: true } drag)
        {
            base.OnPointerMoved(ref e);
            return;
        }

        e.IsHandled = true;
        if (e.IsDragging)
        {
            drag.MoveTo(e.PositionInWindow);
        }
    }

    private DataGridRow? FindCellsRow(object? source)
    {
        for (var visual = source as Visual; visual is not null && !ReferenceEquals(visual, this); visual = visual.Parent)
        {
            if (visual is DataGridRow row)
            {
                return row;
            }
        }

        return null;
    }

    /// <inheritdoc/>
    private protected override bool IsMenuForCells(int index)
    {
        // Without a column the menu was opened with a key, and it is about what is selected.
        if (_menuColumn is not { } column || _columns.Bind.Places.Peek() is not { } places)
        {
            return _menuColumn is null;
        }

        UpdateCells();
        var place = places.IndexOf(column);
        if (FindRange() is { } range && index >= range.Top && index < range.Bottom && place >= range.First && place < range.End)
        {
            return true;
        }

        // The base makes its row the current one.
        _columns.Current = column;
        (_startColumn, _endColumn, RangeStart) = (null, column, index);
        CellsVersion = Bind.CellsVersion.Peek() + 1;
        return false;
    }

    /// <summary>Like a handler of an event: nobody waits for the end.</summary>
    private async void CopyByKey()
    {
        try
        {
            _ = await CopyAsync(isByKey: true, CancellationToken.None);
        }
        catch (Exception exception) when (exception is InvalidOperationException or OperationCanceledException)
        {
            // The system does not take it, for example because another program holds the clipboard, or the application ends.
        }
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

    /// <summary>Finds what to copy, or <see langword="null"/> when there is nothing, or too much.</summary>
    private CellsToCopy? PlanCopy()
    {
        Sync();
        using var untracked = Run.Untracked();
        CellsToCopy copy;
        long rows;
        if (SelectsCells)
        {
            if (FindRange() is not { } range)
            {
                return null;
            }

            var columns = new DataGridColumn<T>[range.End - range.First];
            for (var i = 0; i < columns.Length; i++)
            {
                columns[i] = (DataGridColumn<T>)_columns.Places!.Items[range.First + i].Column;
            }

            copy = new CellsToCopy(columns, range.Top, range.Bottom, ofSelection: false, OrderVersion);
            rows = range.Bottom - range.Top;
        }
        else
        {
            var columns = Columns.Where(static column => column.IsVisible).ToArray();
            var current = Bind.CurrentIndex.Peek();
            if (HasSelectedRow())
            {
                copy = new CellsToCopy(columns, 0, RowCount, ofSelection: true, OrderVersion);
                rows = Selection.HasAll ? RowCount : Math.Min(RowCount, Selection.Keys.Count);
            }
            else if (TryGetCurrent(out _))
            {
                copy = new CellsToCopy(columns, current, current + 1, ofSelection: false, OrderVersion);
                rows = 1;
            }
            else
            {
                return null;
            }
        }

        if (rows * copy.Columns.Length > MostCopied)
        {
            Refuse(UIStrings.Of(this).TooManyCells, Bind.CurrentIndex.Peek(), PeekActiveColumn());
            return null;
        }

        return copy.Columns.Length == 0 ? null : copy;
    }

    private bool HasSelectedRow()
    {
        if (Selection.HasAll)
        {
            return RowCount > 0;
        }

        for (var i = 0; i < RowCount && !Selection.IsEmpty; i++)
        {
            if (GetKind(i) == RowKind.Item && IsItemSelected(i))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Adds the lines of the items that are here, up to one that is not.</summary>
    /// <returns>How many are not here from <see cref="CellsToCopy.Row"/> on, or 0 at the end.</returns>
    private int AddLines(CellsToCopy copy)
    {
        using var untracked = Run.Untracked();
        for (; copy.Row < copy.End; copy.Row++)
        {
            if (HasNoItem(copy.Row))
            {
                continue;
            }

            var kind = GetKind(copy.Row);
            if (kind == RowKind.Item)
            {
                if (!copy.OfSelection || IsItemSelected(copy.Row))
                {
                    AddLine(copy, GetItem(copy.Row));
                }
            }
            else if (kind == RowKind.Waiting && (!copy.OfSelection || Selection.HasAll))
            {
                var end = copy.Row + 1;
                while (end < copy.End && GetKind(end) == RowKind.Waiting && !HasNoItem(end))
                {
                    end++;
                }

                return end - copy.Row;
            }
        }

        return 0;
    }

    private void AddLoaded(CellsToCopy copy, IReadOnlyList<T> items)
    {
        using var untracked = Run.Untracked();
        foreach (var item in items)
        {
            if (!copy.OfSelection || Selection.Contains(GetKey(item)))
            {
                AddLine(copy, item);
            }
        }
    }

    private void AddLine(CellsToCopy copy, T item)
    {
        var text = copy.Text;
        text.Append(copy.Lines++ > 0 ? "\n" : "");
        for (var i = 0; i < copy.Columns.Length; i++)
        {
            text.Append(i > 0 ? "\t" : "");
            TabText.Append(text, copy.Columns[i].GetText(item) ?? "");
        }
    }

    private bool Paste(in CellBox range, List<List<string>> lines)
    {
        using var untracked = Run.Untracked();
        var (words, places) = (UIStrings.Of(this), _columns.Places!);
        var (height, width) = (lines.Count, lines.Max(static line => line.Count));

        // The rows in the range. The headers of groups are between them.
        var rows = new List<int>();
        for (var i = range.Top; i < range.Bottom; i++)
        {
            AddRow(i);
        }

        if (rows.Count == 0)
        {
            // It is the header of a group.
            return false;
        }

        var columns = range.End - range.First;
        var repeats = rows.Count % height == 0 && columns % width == 0;
        if (!repeats)
        {
            // It goes beyond the range, or ends in it.
            columns = width;
            for (var i = range.Bottom; i < RowCount && rows.Count < height; i++)
            {
                AddRow(i);
            }

            if (rows.Count < height || range.First + width > places.Items.Length)
            {
                return Refuse(words.NoRoomForCells(height, width), range.Top, places.Items[range.First].Column);
            }

            rows.RemoveRange(height, rows.Count - height);
        }

        if ((long)rows.Count * columns > MostCopied)
        {
            return Refuse(words.TooManyCells, range.Top, places.Items[range.First].Column);
        }

        // First each text is read, and only then something changes.
        var writes = new Action<T>[rows.Count * columns];
        var targets = new WrittenItems(this);
        for (var i = 0; i < rows.Count; i++)
        {
            var (row, line) = (rows[i], lines[i % height]);
            if (GetKind(row) != RowKind.Item)
            {
                return Refuse(words.CellsAreLoading, row, places.Items[range.First].Column);
            }

            var item = GetItem(row);
            targets.Add(row);
            for (var k = 0; k < columns; k++)
            {
                var column = (DataGridColumn<T>)places.Items[range.First + k].Column;
                if (column.ReadText(item, new PastedText(k % width is var at && at < line.Count ? line[at] : "", words), out var error) is not { } write)
                {
                    return Refuse(error ?? words.CellIsLocked(column.ShownTitle), row, column);
                }

                writes[(i * columns) + k] = write;
            }
        }

        var (order, isDone) = (OrderVersion, true);
        try
        {
            for (var i = 0; i < rows.Count; i++)
            {
                // Without an item the app has taken it out.
                for (var k = 0; k < columns && targets.TryGet(i, out var item); k++)
                {
                    writes[(i * columns) + k](item);

                    // The value can be the key of the item.
                    var column = (DataGridColumn<T>)places.Items[range.First + k].Column;
                    var (line, at) = (lines[i % height], k % width);
                    isDone &= targets.OnWritten(i, item, other => at < line.Count && string.Equals(column.GetText(other)?.Trim(), line[at].Trim(), StringComparison.OrdinalIgnoreCase));
                }

                // One after the other, because the next one can get the key that this one has had.
                KeepRenamed();
            }
        }
        finally
        {
            // After an error the cells before it have their values.
            _columns.Totals.OnWritten();
            Sync();
            KeepRenamed();
        }

        if (order == OrderVersion)
        {
            // What has come is selected. With another order its rows are no range any more.
            SetCells(rows[^1], places.Items[range.First + columns - 1].Column, rows[0], places.Items[range.First].Column, motion: null);
        }

        return isDone;

        void AddRow(int row)
        {
            if (GetKind(row) != RowKind.Header)
            {
                rows.Add(row);
            }
        }
    }

    /// <summary>Writes into the item of a row. Nobody knows whether its list says so.</summary>
    private void Write(int row, Action write)
    {
        var (list, index) = row >= 0 ? GetSourcePlace(row) : default;
        var position = MarkChanges(list);
        var isDone = false;
        try
        {
            write();
            isDone = true;
        }
        finally
        {
            if (isDone && list is not null && TryFollow(list, position, ref index))
            {
                _columns.Totals.OnWritten(index);
            }
            else
            {
                _columns.Totals.OnWritten();
            }

            KeepRenamed();
        }
    }

    // The function is made only here, and not with each key.
    private void Toggle(DataGridColumn<T> column, T item, int row) => Write(row, () => column.Toggle(item));

    /// <summary>A value can be the key of its item in a tree, which is still the same then.</summary>
    private void KeepRenamed()
    {
        if (_tree is not null)
        {
            Sync();
            _tree.KeepRenamed();
        }
    }

    /// <summary>Says beside a cell why something was not done.</summary>
    private bool Refuse(string message, int row, DataGridColumn? column)
    {
        if (SystemWindow is { } window)
        {
            (_hint ??= new CellHint(this)).Show(window, message, column is null ? null : FindCellPlace(row, column));
        }

        return false;
    }

    /// <summary>Gets where a cell is in the grid, or <see langword="null"/> when its row is not in view.</summary>
    private RectF64? FindCellPlace(int index, DataGridColumn column)
    {
        foreach (var row in Rows.Rows)
        {
            if (row is DataGridRow cells && row.Bind.Index.Peek() == index && cells.GetPart(column) is { } part)
            {
                var (corner, origin) = (part.GetPositionInWindow(), GetPositionInWindow());
                return part.FindPlace(column).Offset(new SizeF64(corner.X - origin.X, corner.Y - origin.Y));
            }
        }

        return null;
    }

    /// <summary>The selected cells as they are shown.</summary>
    /// <param name="Top">The first row.</param>
    /// <param name="Bottom">The row after the last one.</param>
    /// <param name="First">The place of the first column.</param>
    /// <param name="End">The place after the last one.</param>
    /// <param name="Row">The current row, which is one of the corners.</param>
    /// <param name="Column">The place of the current column.</param>
    /// <param name="StartRow">The row of the other corner.</param>
    /// <param name="StartColumn">The place of its column.</param>
    private readonly record struct CellBox(int Top, int Bottom, int First, int End, int Row, int Column, int StartRow, int StartColumn)
    {
        public bool HasSizeOf(in CellBox other) => (Bottom - Top, End - First) == (other.Bottom - other.Top, other.End - other.First);
    }

    /// <summary>What goes into the clipboard, and how far it is read.</summary>
    private sealed class CellsToCopy(DataGridColumn<T>[] columns, int first, int end, bool ofSelection, int order)
    {
        public DataGridColumn<T>[] Columns => columns;

        /// <summary>Gets or sets the next row.</summary>
        public int Row { get; set; } = first;

        public int End => end;

        /// <summary>Gets whether only the selected rows are meant.</summary>
        public bool OfSelection => ofSelection;

        public int Order => order;

        public StringBuilder Text { get; } = new();

        public int Lines { get; set; }
    }
}

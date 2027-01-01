// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Layout;
using DefaultValueAttribute = System.ComponentModel.DefaultValueAttribute;

namespace XenoAtom.UI.Controls;

public partial class CellGrid : IEditBarOwner
{

    private CellEditHost? _host;
    private TextArea? _editBar;
    private EventHandler<RoutedEventArgs>? _onEditorFinished;
    private List<Visual>? _editParts;

    // Where somebody points while a formula takes cells: from a cell to another one, and the text that the formula got for it. After another letter it begins again.
    private (CellSource Source, CellPosition From, CellPosition To, int Version)? _point;

    // What somebody was writing when the grid has left its window. After hot reload the new one goes on with it.
    private (CellPosition Cell, string Text, CellEditMode Mode, bool HasKeyboard)? _left;

    // The column where a row of Tab has begun. Enter goes below it.
    private (CellPosition At, int Column)? _tabbed;

    private CellHint? _hint;

    /// <summary>Somebody wants something that is not possible, such as a value that the source refuses. Without a handler that sets <see cref="RoutedEventArgs.IsHandled"/>, a hint at the cell says why.</summary>
    [RoutedEvent]
    public partial event EventHandler<CellRefusedEventArgs>? Refused;

    /// <summary>Nobody writes in a cell any more. With Enter and Tab, this comes before the selection goes on to the next cell.</summary>
    /// <remarks>A formula can point to cells of another sheet, so the cell can be in another one than the one that is shown. An app with several sheets shows that one again here.</remarks>
    [RoutedEvent]
    public partial event EventHandler<CellEditEndedEventArgs>? EditEnded;

    /// <summary>Gets whether somebody writes in a cell.</summary>
    [Bindable]
    public partial bool IsEditing { get; private set; }

    /// <summary>Gets the cell in which somebody writes, or <see langword="null"/>. It can be one of another sheet than the one that is shown: a formula can point to cells there.</summary>
    public CellAddress? EditedCell => Edit is { } edit && edit.Place.Range is { IsEmpty: false } range ? new CellAddress(edit.Place.Source, range.Start) : null;

    /// <summary>Gets what somebody writes with, or <see langword="null"/>.</summary>
    public CellEditor? Editor => Edit?.Editor;

    /// <summary>
    /// Gets or sets a field that shows the text of the active cell and in which somebody can write it, such as the bar above a sheet. It can be anywhere in the window. The grid gives it its text, and
    /// keeps an edit open while the keyboard goes from one to the other.
    /// </summary>
    /// <remarks>It works with each <see cref="CellTextEditor"/>. For another editor it only shows the text.</remarks>
    /// <example>
    /// <code>
    /// var bar = new TextArea { MinRows = 1, MaxRows = 4 };
    /// var grid = new CellGrid(source) { EditBar = bar };
    /// var page = new VStack(bar, grid);
    /// </code>
    /// </example>
    public TextArea? EditBar
    {
        get => _editBar;
        set
        {
            VerifyAccess();
            if (ReferenceEquals(value, _editBar))
            {
                return;
            }

            _ = EndEdit(keeps: false);
            _editBar?.SetCell(null, null);
            _editBar = value;
            _editBar?.SetCell(this, null);
        }
    }

    /// <summary>
    /// Gets other parts of the window to which the keyboard can go while an edit goes on, such as the tabs of the sheets. Everywhere else, the edit ends and its value is written. The
    /// <see cref="EditBar"/> belongs to them by itself.
    /// </summary>
    public IList<Visual> EditParts => _editParts ??= [];

    /// <summary>
    /// Gets or sets whether Tab goes to the next cell where somebody can write, as in a spreadsheet. By default <see langword="true"/>. Somebody who has only a keyboard leaves the cells with Esc and then Tab.
    /// When it is <see langword="false"/>, Tab goes to the next control, as in a form.
    /// </summary>
    [Bindable, DefaultValue(true)]
    public partial bool AcceptsTab { get; set; } = true;

    [Bindable]
    private partial CellEdit? Edit { get; set; }

    /// <summary>Opens the active cell, so that somebody can write in it.</summary>
    /// <returns>Whether it is open. It is not when the source says that nobody can write there.</returns>
    public bool BeginEdit() => BeginEdit(new CellEditStart(CellEditMode.Edit));

    /// <summary>Opens the active cell, so that somebody can write in it.</summary>
    /// <param name="start">How it begins.</param>
    /// <returns>Whether it is open. It is not when the source says that nobody can write there.</returns>
    public bool BeginEdit(CellEditStart start)
    {
        VerifyAccess();
        return Begin(start, handsOver: false);
    }

    /// <summary>Ends the edit of a cell.</summary>
    /// <param name="keeps">Whether the value is written. Otherwise the cell stays as it was.</param>
    /// <returns>Whether no cell is open any more. One whose value has an error, or is refused, stays open.</returns>
    public bool EndEdit(bool keeps)
    {
        VerifyAccess();
        return End(keeps, toAll: false, takesKeyboard: HasEditKeyboard);
    }

    bool IEditBarOwner.CanWrite => Edit is null && CanEditActive();

    string IEditBarOwner.GetText()
    {
        var source = Source;
        source.Watch();
        return Selection.Active is { } active && source.IsLoaded(active) ? source.GetEditText(active) ?? "" : "";
    }

    void IEditBarOwner.OnBarFocused()
    {
        if (Edit is null)
        {
            using var untracked = Run.Untracked();
            if (!Begin(new CellEditStart(CellEditMode.Edit), handsOver: false) && CanEditActive())
            {
                // The source has no editor for it now.
                _ = Focus();
            }
        }
        else
        {
            Edit.Mode = CellEditMode.Edit;
        }
    }

    bool IEditBarOwner.SetText(string text)
    {
        using var untracked = Run.Untracked();
        return WriteActive(text);
    }

    void IEditBarOwner.OnBarKey(ref KeyEvent e)
    {
        if (Edit is { } edit)
        {
            OnEditKey(ref e, edit);
        }
    }

    /// <inheritdoc/>
    internal override void OnPreviewKey(ref KeyEvent e)
    {
        CloseRefusal();
        if (Edit is { } edit && !HasCommand(e))
        {
            using var untracked = Run.Untracked();
            OnEditKey(ref e, edit);
        }
    }

    /// <inheritdoc/>
    protected internal override bool IsTextTarget
    {
        get
        {
            using var untracked = Run.Untracked();
            return Edit is not null || CanEditActive();
        }
    }

    /// <inheritdoc/>
    internal override bool IsLeftWithEscape => false;

    /// <inheritdoc/>
    protected internal override TextInputRequest? GetTextInput()
    {
        using var untracked = Run.Untracked();
        if (!CanEditActive())
        {
            return null;
        }

        // The list of an input method opens below the cell, before there is a field in it.
        var range = Selection.Active is { } active ? new CellRange(active) : default;
        var place = GetBounds(Source.Merges?.Find(range.Start) ?? range) ?? default;
        var origin = GetPositionInWindow();
        return new TextInputRequest { Area = place.Offset(new SizeF64(origin.X, origin.Y)), IsMultiline = true };
    }

    /// <inheritdoc/>
    protected internal override void OnTextInput(in TextInputEvent e)
    {
        using var untracked = Run.Untracked();
        if (e.Kind is not (TextInputEventKind.Commit or TextInputEventKind.Composition) || e.Text.Length == 0)
        {
            return;
        }

        CloseRefusal();
        if (Edit is null && !Begin(new CellEditStart(CellEditMode.Enter, ""), handsOver: true))
        {
            return;
        }

        // The keyboard can have stayed at the grid after somebody has pointed to a cell.
        if (IsFocused && Edit is { } edit)
        {
            SystemWindow!.HandTextOver(edit.Editor.Visual);
        }

        if (!IsFocused && Edit is { Editor: var editor } && SystemWindow!.FocusedVisual is { IsTextTarget: true } target)
        {
            if (editor is CellTextEditor text)
            {
                text.IsComposed |= e.Kind == TextInputEventKind.Composition;
            }

            target.OnTextInput(e);
        }
    }

    /// <summary>Gets whether the keyboard is in the grid or in the bar.</summary>
    private bool HasEditKeyboard => SystemWindow?.FocusedVisual is { } focused && (IsSelfOrAround(focused) || _editBar?.IsSelfOrAround(focused) == true);

    private bool HasCommand(in KeyEvent e)
        => Input?.Commands is { } commands && KeyGesture.Find(e) is { } gesture && commands.Has(gesture, SystemWindow!.Application!.KeyboardStyle);

    /// <summary>Gets whether the keys are in a cell in which somebody can write.</summary>
    private bool CanEditActive() => CanWriteActive() && IsSeen(Source, Selection.Active!.Value);

    /// <summary>Gets whether the keys that write into all selected cells do something. The active cell can be hidden then, and others not.</summary>
    private bool CanWriteActive()
        => Bind.SelectionMode.Peek() != CellSelectionMode.None && Selection.Active is { } active && Source.IsLoaded(active) && Source.CanWrite(active);

    private bool Begin(CellEditStart start, bool handsOver)
    {
        using var untracked = Run.Untracked();
        if (Edit is not null)
        {
            return true;
        }

        if (SystemWindow is not { } window || !IsEffectivelyEnabled || !CanEditActive())
        {
            return false;
        }

        var (source, cell) = (Source, Selection.Active!.Value);
        EndPress();
        if (source.CreateEditor(cell, start) is not { } editor)
        {
            return false;
        }

        if (editor.Visual.Name is null)
        {
            editor.Visual.Name = GetCellName(cell);
        }

        CloseRefusal();
        Reveal(cell);
        var inBar = _editBar?.IsFocused == true;
        var edit = new CellEdit(new CellPlace(source, new CellRange(cell)), Selection.Ranges is [{ IsOneCell: true }] ? null : new CellPlaces(source, Selection.Ranges), editor, start.Text is null ? editor.Value : source.GetEditText(cell) ?? "", window)
        {
            Mode = editor is CellTextEditor ? start.Mode : CellEditMode.Edit,
        };
        _host ??= _surface.AddHost();
        _host.SetEditor(editor.Visual);
        editor.Visual.AddHandler(CellEditing.FinishedEvent, _onEditorFinished ??= OnEditorFinished);
        (Edit, IsEditing) = (edit, true);
        FieldHelper.Clear(ref _point);
        _host.Update();
        if (editor is CellTextEditor { Field: var field } text && _editBar is { } bar)
        {
            text.Bar = bar;
            bar.SetCell(this, field.Document);
        }

        window.KeyboardMoved += OnKeyboardMoved;
        if (!inBar || editor is not CellTextEditor)
        {
            _ = handsOver ? window.HandTextOver(editor.Visual) : editor.Visual.FocusFirst();
        }

        return true;
    }

    /// <summary>Ends an edit.</summary>
    /// <param name="keeps">Whether the value is written.</param>
    /// <param name="toAll">Whether it goes into all selected cells.</param>
    /// <param name="takesKeyboard">Whether the grid has the keyboard then.</param>
    private bool End(bool keeps, bool toAll, bool takesKeyboard)
    {
        using var untracked = Run.Untracked();
        if (Edit is not { } edit)
        {
            return true;
        }

        if (edit.IsEnding)
        {
            // The app ends it while it gets the value.
            return false;
        }

        var range = edit.Place.Range;
        keeps &= !range.IsEmpty && !edit.IsCanceled;
        if (keeps)
        {
            edit.IsEnding = true;
            try
            {
                if (edit.Editor.Error is { } error)
                {
                    Refuse(new CellAddress(edit.Place.Source, range.Start), error);
                    return false;
                }

                var value = edit.Editor.Value;
                var isChanged = toAll || !Equals(value, edit.Before);
                if (isChanged && CellHistory.IsCovered(edit.Place.Source, range.Start))
                {
                    // It was merged with others in the meantime, and nobody would see the value there.
                    Refuse(new CellAddress(edit.Place.Source, range.Start), UIStrings.Of(this).MergedCellsInTheWay);
                    return false;
                }

                if (isChanged && !WriteValue(edit.Place.Source, range.Start, toAll ? edit.GetSelected() : [new CellRange(range.Start)], value))
                {
                    return false;
                }
            }
            finally
            {
                edit.IsEnding = false;
            }
        }

        var cell = EditedCell;
        Close(edit, takesKeyboard);
        Raise(EditEndedEvent, new CellEditEndedEventArgs(cell, keeps));
        return true;
    }

    private void Close(CellEdit edit, bool takesKeyboard)
    {
        edit.Window.KeyboardMoved -= OnKeyboardMoved;
        edit.Editor.Visual.RemoveHandler(CellEditing.FinishedEvent, _onEditorFinished!);
        (Edit, IsEditing) = (null, false);
        FieldHelper.Clear(ref _point);
        CloseRefusal();
        if (takesKeyboard && SystemWindow is not null)
        {
            Focus();
        }

        _host?.SetEditor(null);
        if (edit.Editor is CellTextEditor { Bar: { } bar } text)
        {
            text.Bar = null;
            if (ReferenceEquals(bar, _editBar))
            {
                bar.SetCell(this, null);
            }
        }
    }

    /// <summary>The keyboard has gone to another place while a cell is open.</summary>
    private void OnKeyboardMoved(Visual old, Visual? next)
    {
        if (Edit is not { IsEnding: false } || !(IsPart(old) || (next is null && IsPart(old.PlaceParent))))
        {
            return;
        }

        // A list that belongs to the editor can have it now, or the menu of a field. When it closes, nobody has the keyboard until the editor has it again.
        if (next is not null ? IsPart(next) : Window.GetLayer(old) is { } layer && Edit.Editor.Visual.IsSelfOrAround(layer))
        {
            return;
        }

        _ = End(keeps: true, toAll: false, takesKeyboard: false);

        bool IsPart(Visual? visual)
        {
            if (IsSelfOrAround(visual) || _editBar?.IsSelfOrAround(visual) == true)
            {
                return true;
            }

            foreach (var part in _editParts ?? [])
            {
                if (part.IsSelfOrAround(visual))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        CloseRefusal();
        using (Run.Untracked())
        {
            if (Edit is { } edit)
            {
                var hasKeyboard = edit.Window.FocusedVisual is { } focused && IsSelfOrAround(focused);
                _left = edit.Editor is CellTextEditor { Text: var text } && edit.Place.Range is { IsEmpty: false } range ? (range.Start, text, edit.Mode, hasKeyboard) : null;
                Close(edit, takesKeyboard: false);
            }
        }

        base.OnDetached();
    }

    /// <summary>Opens the cell again in which somebody has written before hot reload.</summary>
    private void GoOnWith(CellGrid old)
    {
        if (old._left is not var (cell, text, mode, hasKeyboard) || cell.Row >= Source.Rows.Count || cell.Column >= Source.Columns.Count)
        {
            return;
        }

        // The bar has the keyboard already, and has begun an edit with the text of the source.
        var inBar = _editBar?.IsFocused == true;
        _ = EndEdit(keeps: false);
        if (inBar)
        {
            _editBar!.Focus();
        }

        if (BeginEdit(new CellEditStart(mode, text)) && Edit is { Editor: CellTextEditor editor })
        {
            editor.Text = text;
            if (!hasKeyboard && !inBar)
            {
                _ = Focus();
            }
        }
    }

    private void OnEditorFinished(object? sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(e.Source, sender))
        {
            e.IsHandled = true;
            _ = EndEdit(keeps: true);
        }
    }

    /// <summary>Gets whether a list of the editor is open, such as the one of a <see cref="Select{T}"/>. A tooltip is none.</summary>
    private bool HasOpenList(CellEdit edit)
    {
        foreach (var layer in SystemWindow!.Layers)
        {
            if (!layer.IsPassive && edit.Editor.Visual.IsSelfOrAround(layer))
            {
                return true;
            }
        }

        return false;
    }

    private void OnEditKey(ref KeyEvent e, CellEdit edit)
    {
        if (edit.Editor is CellTextEditor { ActiveField.Completions.IsOpen: true } || HasOpenList(edit))
        {
            // Enter takes what is offered, the arrows go through the list, and Escape closes it.
            return;
        }

        var primary = ItemsView.GetPrimaryKey(this);
        var (modifiers, isText) = (e.Modifiers, edit.Editor is CellTextEditor);
        switch (e.Key)
        {
            case Key.Escape when modifiers == KeyModifiers.None:
                e.IsHandled = true;
                _ = EndEdit(keeps: false);
                break;
            case Key.Enter when modifiers is KeyModifiers.None or KeyModifiers.Shift:
                e.IsHandled = true;
                if (!e.IsRepeat && EndEdit(keeps: true))
                {
                    GoOn(isTab: false, modifiers == KeyModifiers.Shift);
                }

                break;
            case Key.Enter when modifiers == primary:
                e.IsHandled = true;
                _ = End(keeps: true, toAll: true, takesKeyboard: true);
                break;
            case Key.Enter when modifiers == KeyModifiers.Alt && isText:
                e.IsHandled = ((CellTextEditor)edit.Editor).ActiveField.Write("\n");
                break;
            case Key.Tab when modifiers is KeyModifiers.None or KeyModifiers.Shift:
                // Without AcceptsTab, or at the end of a row, the keyboard leaves the grid.
                e.IsHandled = !EndEdit(keeps: true) || (Bind.AcceptsTab.Peek() && GoOn(isTab: true, modifiers == KeyModifiers.Shift));

                break;
            case Key.F2 when modifiers == KeyModifiers.None && isText:
                e.IsHandled = true;
                edit.Mode = edit.Mode == CellEditMode.Edit ? CellEditMode.Enter : CellEditMode.Edit;
                FieldHelper.Clear(ref _point);
                break;
            case Key.Up or Key.Down or Key.Left or Key.Right or Key.PageUp or Key.PageDown when edit.Mode == CellEditMode.Enter && (modifiers & KeyModifiers.Alt) == 0:
                e.IsHandled = true;
                if (edit.Editor.TakesCells)
                {
                    PointWithKey(e, edit);
                }
                else if (EndEdit(keeps: true))
                {
                    e.IsHandled = false;
                    OnKeyDown(ref e);
                    e.IsHandled = true;
                }

                break;
            default:
                if (e.Key != Key.None)
                {
                    FieldHelper.Clear(ref _point);
                }

                break;
        }
    }

    /// <summary>Goes to the next cell after Enter or Tab. In a range it stays in it, and after some cells with Tab, Enter goes below the first of them.</summary>
    /// <returns>Whether there is one.</returns>
    private bool GoOn(bool isTab, bool isBack)
    {
        var source = Source;
        if (Selection.Active is not { } active || (EditedCell is { } edited && !ReferenceEquals(edited.Source, source)))
        {
            return false;
        }

        if (Selection.GoInRange(isTab, isBack))
        {
            Reveal(Selection.Active!.Value);
            return true;
        }

        var lane = Selection.Lane;
        if (!isTab)
        {
            var column = _tabbed is var (at, first) && at == active && !isBack ? first : lane.Column;
            var merged = source.Merges?.Find(lane);
            var row = GetNext(source.Rows, merged is not { } range ? lane.Row : isBack ? range.Row : range.RowEnd - 1, isBack ? -1 : 1);
            _ = Go(new CellPosition(row, column), extends: false);
            return row != lane.Row;
        }

        var start = _tabbed is var (last, begun) && last == active ? begun : active.Column;
        var span = source.Merges?.Find(lane);
        var next = GetNext(source.Columns, span is not { } cells ? lane.Column : isBack ? cells.Column : cells.ColumnEnd - 1, isBack ? -1 : 1);
        if (next == lane.Column || span?.Contains(lane with { Column = next }) == true)
        {
            return false;
        }

        _ = Go(lane with { Column = next }, extends: false);
        _tabbed = (Selection.Active!.Value, Math.Min(start, next));
        return true;
    }

    private void PointWithKey(in KeyEvent e, CellEdit edit)
    {
        var source = Source;
        var (rows, columns) = (source.Rows, source.Columns);
        if (rows.VisibleCount == 0 || columns.VisibleCount == 0)
        {
            return;
        }

        // At first from the cell itself, and then from where the last arrow went.
        var known = FindPoint(edit);
        var to = known?.To ?? (EditedCell is { } edited && ReferenceEquals(edited.Source, source) ? edited.Cell : Selection.Active ?? default);
        var step = e.Key is Key.Down or Key.Right or Key.PageDown ? 1 : -1;
        step = e.Key is Key.Left or Key.Right && IsRightToLeft ? -step : step;
        var isVertical = e.Key is not (Key.Left or Key.Right);
        var count = e.Key is Key.PageUp or Key.PageDown ? Math.Max(1, (int)(_surface.Rows.ScrolledView / Math.Max(1, _surface.Rows.GetUnits(rows.DefaultSize)))) : 1;
        var merged = source.Merges?.Find(to) ?? new CellRange(to);
        var next = isVertical
            ? to with { Row = GetNext(rows, step > 0 ? merged.RowEnd - 1 : merged.Row, step * count) }
            : to with { Column = GetNext(columns, step > 0 ? merged.ColumnEnd - 1 : merged.Column, step) };
        if ((e.Modifiers & (KeyModifiers.Control | ItemsView.GetPrimaryKey(this))) != 0 && count == 1)
        {
            var direction = isVertical ? step > 0 ? CellDirection.Down : CellDirection.Up : step > 0 ? CellDirection.End : CellDirection.Start;
            next = FindFar(to, next, direction, isVertical ? rows : columns);
        }

        var extends = (e.Modifiers & KeyModifiers.Shift) != 0 && known is not null;
        PointTo(extends ? known!.Value.From : next, next, isNew: known is null, edit);
        ScrollTo(new CellRange(next));
    }

    /// <summary>Gets where somebody points, or <see langword="null"/> when the next cells are others than those that the editor has got last.</summary>
    private (CellSource Source, CellPosition From, CellPosition To, int Version)? FindPoint(CellEdit edit)
        => _point is { } point && ReferenceEquals(point.Source, Source) && point.Version == GetVersion(edit) ? point : null;

    private static int GetVersion(CellEdit edit) => edit.Editor is CellTextEditor { Field.Document: var document } ? document.Version : 0;

    /// <summary>Gives the editor the cells to which somebody points.</summary>
    private void PointTo(CellPosition from, CellPosition to, bool isNew, CellEdit edit) => PointTo(CellRange.Between(from, to), from, to, isNew, edit);

    private void PointTo(CellRange range, CellPosition from, CellPosition to, bool isNew, CellEdit edit)
    {
        var source = Source;
        range = source.Merges?.Close(range) ?? range;
        edit.Editor.PointAt(source, range, isNew);
        _point = (source, from, to, GetVersion(edit));
        if (!HasEditKeyboard || IsFocused)
        {
            // The keys go on with the text.
            _ = edit.Editor is CellTextEditor { ActiveField: var field } ? field.Focus() : edit.Editor.Visual.FocusFirst();
        }
    }

    /// <summary>Says why something is not done.</summary>
    private void Refuse(CellAddress cell, string message)
    {
        CloseRefusal();
        var refused = new CellRefusedEventArgs(cell, message);
        Raise(RefusedEvent, refused);
        if (refused.IsHandled || SystemWindow is not { } window)
        {
            return;
        }

        var place = ReferenceEquals(cell.Source, Source) ? GetBounds(Source.Merges?.Find(cell.Cell) ?? new CellRange(cell.Cell)) : null;
        _hint ??= new CellHint(this);
        _hint.Show(window, message, place);
    }

    private void CloseRefusal() => _hint?.Close();

    /// <summary>A cell in which somebody writes.</summary>
    private sealed class CellEdit(CellPlace place, CellPlaces? selected, CellEditor editor, object? before, Window window)
    {
        public CellPlace Place => place;

        /// <summary>Gets what was selected when it began. The user can be in another sheet now, to point to its cells.</summary>
        public CellRange[] GetSelected()
            => selected?.Ranges is { Count: > 0 } ranges ? [.. ranges] : [new CellRange(place.Range.Start)];

        public CellEditor Editor => editor;

        /// <summary>Gets what was there.</summary>
        public object? Before => before;

        public Window Window => window;

        public CellEditMode Mode { get; set; }

        /// <summary>Gets or sets whether the value goes to the source now.</summary>
        public bool IsEnding { get; set; }

        /// <summary>Gets whether an input method has begun it and has given no text. Nobody wants to lose the value then.</summary>
        public bool IsCanceled => editor is CellTextEditor { IsComposed: true, Text.Length: 0, HasNoStep: true };
    }
}

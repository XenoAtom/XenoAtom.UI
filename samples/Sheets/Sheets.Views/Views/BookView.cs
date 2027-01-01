// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Sheets.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Sheets.Views;

/// <summary>What all parts of a window share: the document, the grid that shows one of its sheets, and what somebody does to the selected cells.</summary>
internal sealed partial class BookView
{
    private const long MostCells = 200_000;

    private readonly Dictionary<Sheet, SheetSource> _sources = [];
    private readonly Dictionary<Sheet, CellViewState> _views = [];
    private readonly State<Sheet> _sheet;
    private readonly State<long> _version = new(0);
    private readonly Computed<CellLook> _look;
    private readonly Computed<SelectionFacts> _facts;
    private readonly Computed<SelectionChart?> _chart;

    public BookView(Workbook book, TextArea bar)
    {
        Book = book;
        _sheet = new State<Sheet>(book.Sheets[0]);
        Bar = bar;
        bar.Colorizer = FormulaColorizer.Default;
        bar.Completer = FormulaCompleter.Default;
        Grid = new CellGrid(GetSource(book.Sheets[0])) { Name = "Cells", EditBar = bar };
        Grid.Frozen(() => Sheet.Frozen);
        Grid.Copying += OnCopying;
        _look = new Computed<CellLook>(() =>
        {
            _ = _version.Value;
            return Sheet.GetLook(Grid.Selection.Active ?? default);
        });
        _facts = new Computed<SelectionFacts>(() =>
        {
            _ = _version.Value;
            return SelectionFacts.Read(Sheet, Grid.Selection.Ranges);
        });

        _chart = new Computed<SelectionChart?>(() => Facts.FindChart());

        Grid.EditEnded += (_, e) =>
        {
            // Who took cells of another sheet goes back to where the formula is.
            if (e.Cell?.Source is SheetSource source && Book.Sheets.Contains(source.Sheet))
            {
                Show(source.Sheet);
            }
        };

        Grid.Watch(() => Sheet.Charts.Select(static chart => (chart, chart.Place)).ToArray(), UpdateCharts);

        // The cells that a formula reads have a frame, in the color that they have in its text.
        Grid.Watch(() => Grid.Editor is CellTextEditor editor ? (editor.Text, true) : (Facts.Ranges is [var range] && (range.IsOneCell || IsMerged) ? Active.EditText : "", false), UpdateMarks);
    }

    /// <summary>Gets the document.</summary>
    public Workbook Book { get; }

    /// <summary>Gets the grid.</summary>
    public CellGrid Grid { get; }

    /// <summary>Gets the field above the grid.</summary>
    public TextArea Bar { get; }

    /// <summary>Gets the sheet that is shown.</summary>
    public Sheet Sheet => _sheet.Value;

    /// <summary>Gets the look of the active cell.</summary>
    public CellLook Look => _look.Value;

    /// <summary>Gets what the selected cells are together.</summary>
    public SelectionFacts Facts => _facts.Value;

    /// <summary>Gets or sets what says something at the edge of the window.</summary>
    public Action<string> Say { get; set; } = static _ => { };

    /// <summary>Gets the name of the selected cells.</summary>
    public string SelectionName
    {
        get
        {
            var ranges = Grid.Selection.Ranges;
            return ranges.Count == 0 ? "" : ranges[^1] is var last && Sheet.Merges.Find(last.Start) == last ? CellName.Of(last.Start) : CellName.Of(last);
        }
    }

    /// <summary>Gets the texts of the active cell, for what shows them beside the grid.</summary>
    public (string Text, string EditText, Formula? Formula) Active
    {
        get
        {
            _ = _version.Value;
            var cell = Grid.Selection.Active ?? default;
            return (Sheet.GetText(cell), Sheet.GetEditText(cell), Sheet.GetFormula(cell));
        }
    }

    public SheetSource GetSource(Sheet sheet)
    {
        if (!_sources.TryGetValue(sheet, out var source))
        {
            _sources.Add(sheet, source = new SheetSource(sheet));
            sheet.Changed += _ => _version.Value = _version.Peek() + 1;
        }

        return source;
    }

    /// <summary>Shows a sheet as somebody has left it. An edit goes on: a formula can take cells of it.</summary>
    public void Show(Sheet sheet)
    {
        var old = _sheet.Peek();
        if (ReferenceEquals(old, sheet))
        {
            return;
        }

        _views[old] = Grid.GetView();
        _sheet.Value = sheet;
        Grid.Source = GetSource(sheet);
        if (_views.TryGetValue(sheet, out var view))
        {
            Grid.SetView(view);
        }
        else
        {
            Grid.SetView(new CellViewState(default, [new CellRange(0, 0, 1, 1)], default(CellPosition)));
        }
    }

    /// <summary>Goes to cells, such as where a step has happened that was taken back.</summary>
    public void GoTo(Sheet sheet, CellRange range)
    {
        Show(sheet);
        Grid.Selection.Set(range);
        Grid.ScrollTo(range);
        _ = Grid.Focus();
    }

    /// <summary>Goes to what somebody has written into the field for names: B7, A1:C9 or Budget!B7.</summary>
    /// <returns>Whether there is such a place.</returns>
    public bool GoTo(string name)
    {
        name = name.Trim();
        if (!FormulaReference.TryRead(name, 0, out var reference) || reference!.Length != name.Length || Book.FindSheet(reference.Sheet, Sheet) is not { } sheet
            || reference.Range is var range && (range.Row >= Sheet.RowCount || range.Column >= Sheet.ColumnCount))
        {
            return false;
        }

        GoTo(sheet, reference.Range);
        return true;
    }

    public void Undo() => GoToStep(Book.History.Undo());

    public void Redo() => GoToStep(Book.History.Redo());

    /// <summary>Changes how the selected cells look, as one step.</summary>
    public void ChangeLook(string name, Func<CellPosition, CellRange, CellLook, CellLook> change)
    {
        var ranges = Grid.Selection.Ranges;
        if (ranges.Sum(static range => range.IsWholeColumns || range.IsWholeRows ? 0 : (long)range.RowCount * range.ColumnCount) > MostCells)
        {
            Say($"These are more than {MostCells:N0} cells. Select whole rows or columns to change all of them.");
            return;
        }

        using var edit = Book.Edit(name);
        foreach (var range in ranges)
        {
            edit.Place ??= (Sheet, range);
            edit.ChangeLook(Sheet, range, (cell, look) => change(cell, range, look));
        }

        edit.Commit();
    }

    public void ChangeLook(string name, Func<CellLook, CellLook> change) => ChangeLook(name, (_, _, look) => change(look));

    /// <summary>Merges the selected cells, or makes single ones of them again.</summary>
    public void ToggleMerged()
    {
        if (Grid.Selection.Ranges is not [var range])
        {
            return;
        }

        using var edit = Book.Edit(IsMerged ? "Split cells" : "Merge cells");
        edit.Place = (Sheet, range);
        if (IsMerged)
        {
            edit.SetMerged(Sheet, range, isMerged: false);
        }
        else
        {
            // Only the first cell is seen then, so the others lose what they have.
            foreach (var (cell, _) in Sheet.Cells.GetCells(range).ToArray())
            {
                if (cell != range.Start)
                {
                    edit.Set(Sheet, cell, default(CellValue));
                }
            }

            var inside = new List<CellRange>();
            Sheet.Merges.FindIn(range, inside);
            foreach (var old in inside)
            {
                edit.SetMerged(Sheet, old, isMerged: false);
            }

            edit.SetMerged(Sheet, range, isMerged: true);
        }

        edit.Commit();
    }

    /// <summary>Gets whether the selection is one merged cell.</summary>
    public bool IsMerged => Facts.Ranges is [var range] && !range.IsOneCell && Sheet.Merges.Find(range.Start) == range;

    /// <summary>Gets whether the selection can become one cell.</summary>
    public bool CanMerge => Facts.Ranges is [{ IsOneCell: false, IsWholeColumns: false, IsWholeRows: false }];

    /// <summary>Lets the rows above the active cell and the columns before it stay, or lets all scroll again.</summary>
    public void ToggleFrozen()
    {
        var cell = Grid.Selection.Active ?? default;
        var frozen = Sheet.Frozen != default ? default : new CellPanes(Rows: Math.Min(cell.Row, 20), Columns: Math.Min(cell.Column, 8));
        if (frozen == Sheet.Frozen)
        {
            Say("Go to a cell. The rows above it and the columns before it will stay.");
            return;
        }

        using var edit = Book.Edit(frozen == default ? "Let all scroll" : "Keep titles in view");
        edit.Place = (Sheet, new CellRange(cell));
        edit.Freeze(Sheet, frozen);
        edit.Commit();
    }

    /// <summary>Writes the sum of the selected cells behind them, or of the numbers above the active cell into it.</summary>
    public void WriteSum()
    {
        if (Grid.Selection.Ranges is not [var range] || Grid.Selection.Active is not { } active)
        {
            return;
        }

        if (range.IsOneCell)
        {
            var end = active.Row;
            while (end > 0 && Sheet.GetValue(new CellPosition(end - 1, active.Column)).Kind == CellValueKind.Number)
            {
                end--;
            }

            _ = Grid.BeginEdit(new CellEditStart(CellEditMode.Enter, end < active.Row ? $"=SUM({CellName.Of(new CellRange(end, active.Column, active.Row - end, 1))})" : "=SUM("));
            return;
        }

        if (range.Intersect(Sheet.UsedRange ?? default) is { } used)
        {
            range = used;
        }
        else if (range.IsWholeRows || range.IsWholeColumns)
        {
            Say("There is nothing to add in these cells.");
            return;
        }

        using var edit = Book.Edit("Sum");
        edit.Place = (Sheet, range);
        var isRow = range.RowCount == 1;
        for (var i = 0; i < (isRow ? 1 : range.ColumnCount); i++)
        {
            var read = isRow ? range : new CellRange(range.Row, range.Column + i, range.RowCount, 1);
            var cell = isRow ? new CellPosition(range.Row, range.ColumnEnd) : new CellPosition(range.RowEnd, range.Column + i);
            if (cell.Row < Sheet.RowCount && cell.Column < Sheet.ColumnCount && Sheet.GetContent(cell).IsEmpty && Formula.TryParse($"SUM({CellName.Of(read)})", out var formula, out _))
            {
                edit.Set(Sheet, cell, new CellContent(default, formula, Sheet.GetLook(read.Start)));
            }
        }

        edit.Commit();
    }

    /// <summary>Adds an empty sheet behind the one that is shown.</summary>
    public void AddSheet()
    {
        var number = Book.Sheets.Count + 1;
        while (Book.CheckName($"Sheet {number}", null) is not null)
        {
            number++;
        }

        using var edit = Book.Edit("New sheet");
        var sheet = edit.AddSheet($"Sheet {number}", SheetColor.Grey, Book.Sheets.Count);
        edit.Commit();
        Show(sheet);
    }

    private void GoToStep(BookEdit? step)
    {
        if (step?.Place is { } place && Book.Sheets.Contains(place.Sheet))
        {
            GoTo(place.Sheet, place.Range);
        }
        else if (!Book.Sheets.Contains(Sheet))
        {
            Show(Book.Sheets[0]);
        }
    }

    private void UpdateMarks((string Text, bool IsEdited) formula)
    {
        Grid.Marks.Clear();
        var own = Grid.EditedCell?.Source is SheetSource source ? source.Sheet : Sheet;
        foreach (var one in ColoredReference.Find(formula.Text).DistinctBy(static one => (one.Reference.Sheet, one.Reference.Range)))
        {
            if (Book.FindSheet(one.Reference.Sheet, own) is { } sheet)
            {
                Grid.Marks.Add(new CellMark(GetSource(sheet), one.Reference.Range, one.Color) { HasGround = formula.IsEdited });
            }
        }
    }

    private void OnCopying(object? sender, CellCopyingEventArgs e)
    {
        // Several ranges have no place beside each other that fits for their formulas, so they go as a text.
        if (e.Ranges is [var range])
        {
            e.Data = new ClipboardData { Text = e.Data.Text, IsCut = e.Data.IsCut, [ClipboardCells.Format] = ClipboardCells.Take(Sheet, range).Write() };
        }
    }
}

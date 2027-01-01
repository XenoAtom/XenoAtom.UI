---
title: Cell selection and editing
---

# Cell selection and editing

In a [cell grid](cell-grids.md), the user selects and writes as in a spreadsheet. Your source says which cells can change, and takes what the user writes.

<!-- given:
double[,] rain = { { 255, 190, 200, 140, 105, 135 }, { 63, 49, 54, 51, 60, 57 }, { 100, 85, 53, 68, 54, 16 }, { 69, 45, 39, 69, 45, 34 }, { 38, 40, 51, 45, 69, 70 } };
CellSource source = CellSource.Create(40, 12, static cell => $"{cell.Row}, {cell.Column}");
CellSource other = CellSource.Create(10, 10, static cell => "");
CellGrid grid = new(CellSource.Create(40, 12, static cell => $"{cell.Row}, {cell.Column}"));
-->

## Let the user write

Say with `CanWrite` which cells can change. Take the text in `SetText`. It returns `null`, or what is wrong, which the grid shows at the cell:

```csharp
var budget = new CellGrid(new Costs(rain)) { Name = "Costs", History = new CellHistory() };

sealed class Costs(double[,] costs) : CellSource(
    new CellAxis(costs.GetLength(0), 26), new CellAxis(costs.GetLength(1), 90))
{
    public override void Show(CellPosition cell, in CellWriter writer)
        => writer.Text(GetText(cell), new CellTextStyle { Align = TextAlign.End });

    public override string GetText(CellPosition cell)
        => costs[cell.Row, cell.Column].ToString("N2");

    public override bool CanWrite(CellPosition cell) => cell.Column > 0;

    public override string? SetText(CellPosition cell, string text)
    {
        if (!double.TryParse(text.Length == 0 ? "0" : text, out var value))
        {
            return "Write a number, such as 12.5.";
        }

        costs[cell.Row, cell.Column] = value;
        return null;
    }
}
```

![A sheet of costs. The user writes 72.5 into a cell](../img/shots/cell-editing-light.webp)

That is all for what the users of a spreadsheet know:

- **Write:** a letter begins a new value, and <kbd>F2</kbd> or a double-click goes on with the old one. <kbd>Enter</kbd> and <kbd>Tab</kbd> write it and go on.
- **Empty:** <kbd>Del</kbd> empties the selected cells.
- **Fill:** the handle at the corner of the selection repeats its cells, or counts on from numbers.
- **Move:** the frame of the selection carries its cells, and copies them with <kbd>Ctrl</kbd>.
- **Cut and paste:** also from and to other programs.
- **Undo:** with a `CellHistory`, <kbd>Ctrl</kbd>+<kbd>Z</kbd> takes back each of these as one step.

<kbd>Tab</kbd> goes to the next cell, so somebody without a mouse leaves the grid with <kbd>Esc</kbd> and then <kbd>Tab</kbd>. Set `AcceptsTab` to `false` in a form.

`GetEditText` gives the text to write on with when it is not the one that is shown, such as a formula.

For a document with more than texts, override `Write` in the place of `SetText`. It gets everything that the user does at once as one `CellChange`, and does all of it or nothing.

## Add a bar above the sheet

`EditBar` is a text area that shows the text of the active cell. The user can write in the bar or in the cell, and both show the same text:

```csharp
var bar = new TextArea { Name = "Cell", MinRows = 1, MaxRows = 4 };
grid.EditBar = bar;
```

## Select cells

The user selects cells, ranges, whole rows and whole columns with the keys and the mouse of a spreadsheet, and copies them with <kbd>Ctrl</kbd>+<kbd>C</kbd> (<kbd>⌘</kbd>+<kbd>C</kbd> on a Mac) as a table that other programs can paste. `Selection` tells your app what it is:

```csharp
var status = new TextBlock(() => grid.Selection.Active is { } cell
    ? $"Row {cell.Row + 1}, {grid.Selection.CountCells():N0} cells are selected"
    : "Nothing is selected");

grid.Selection.Set(CellRange.Columns(first: 2, count: 1));
grid.Selection.Add(new CellRange(row: 4, column: 0, rowCount: 3, columnCount: 2));
grid.GoTo(new CellPosition(20, 3));
```

`Ranges` has the selected ranges. Whole rows and columns go to the end, so call `Clamp` before a loop over their cells:

```csharp
var sum = 0d;
foreach (var selected in grid.Selection.Ranges)
{
    var range = selected.Clamp(source.Rows, source.Columns);
    for (var row = range.Row; row < range.RowEnd; row++)
    {
        for (var column = range.Column; column < range.ColumnEnd; column++)
        {
            sum += rain[row, column];
        }
    }
}
```

`SelectionMode` allows less: one cell, one range, whole rows or nothing. `Activated` tells that the user has double-clicked a cell or pressed <kbd>Enter</kbd> on it, when nobody can write in this cell. In the others, both are for writing.

For a large sheet with few filled cells, override `UsedRange` and `FindEdge` of your source. Then <kbd>Ctrl</kbd> with an arrow jumps to the next filled cell without asking each one, and copying or clearing a whole column leaves out its empty end. For a sheet with nothing in it, `UsedRange` is an empty range, and not `null`: this means that the source does not know it.

To add another format to the clipboard, or to refuse, handle `Copying`:

```csharp
grid.Copying += (_, e) => e.IsHandled = e.Ranges.Count > 1;
```

## Mark cells

`Marks` are colored frames above the cells. They stay with their cells when rows are inserted:

```csharp
var months = new CellRange(row: 0, column: 1, rowCount: 5, columnCount: 3);
grid.Marks.Add(new CellMark(grid.Source, months, ThemeColor.Ok) { HasGround = true });
```

## Put a control on the cells

A `CellPin` holds any control above a range, such as a chart. It scrolls with its cells, and follows when rows are inserted before it:

```csharp
var chart = new LineChart { Name = "Rain" };
var place = new CellRange(row: 6, column: 1, rowCount: 8, columnCount: 4);
grid.Pins.Add(new CellPin(grid.Source, place, chart));
```

## Switch between sheets

One grid can show one sheet after another. `GetView` tells what is selected and how far it is scrolled, and `SetView` brings it back:

```csharp
var place = grid.GetView();
grid.Source = other;

grid.Source = source;
grid.SetView(place);
```

## Next step

Draw [your own cells](own-cells.md), or edit with another control.

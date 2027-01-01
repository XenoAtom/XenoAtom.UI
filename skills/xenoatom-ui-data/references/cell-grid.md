# Cell grid

Cells by row and column number: a sheet, a matrix, a timetable. When each row is an item, use a [data-grid](data-grid.md).

```csharp
new CellGrid(CellSource.Create(1_000_000, 1_000, static cell => $"{cell.Row + 1} / {cell.Column + 1}")) { Name = "Sheet" };
```

It asks only for the cells in view and keeps none. For a look, derive a source:

```csharp
sealed class RainSheet(double[,] rain) : CellSource(
    new CellAxis(rain.GetLength(0), 26), new CellAxis(rain.GetLength(1), 70))     // count, size of a row, of a column
{
    public override void Show(CellPosition cell, in CellWriter writer)
    {
        if (rain[cell.Row, cell.Column] >= 100)
        {
            writer.Fill(ThemeColor.AccentSoft);
        }

        writer.Text(GetText(cell), new CellTextStyle { Align = TextAlign.End, Long = LongText.Hashes });
    }

    public override string GetText(CellPosition cell) => rain[cell.Row, cell.Column].ToString("0");     // copy, search, screen readers
}
```

- A `CellWriter` has `Text`, `Number`, `Fill`, `Border`, `Icon`, `Lamp`, `Check`, `Drawing`. Create no objects in `Show`.
- `Long`: `Cut` (default, `…`), `Wrap`, `OverEmpty`, `Hashes` (`###`, for numbers).
- After a change: `source.Invalidate(cell)`, or a range, or nothing for all. A cell that reads a `State<T>` in `Show` follows it by itself.

## Rows, columns, titles

```csharp
source.Columns.SetSize(first: 0, count: 1, size: 160);
source.Rows.Hide(first: 10, count: 5);
source.Rows.Insert(index: 3, count: 2);             // your data moves too: change it as well
grid.Frozen = new CellPanes(Rows: 1, Columns: 2);
grid.ShowsRowTitles = false;
grid.ColumnTitles = new MonthTitles(source.Columns);
```

```csharp
sealed class MonthTitles(CellAxis columns) : CellSource(new CellAxis(1, 26), columns)      // the axis of the sheet
{
    public override void Show(CellPosition cell, in CellWriter writer) => writer.Text(GetText(cell));

    public override string GetText(CellPosition cell) => $"Month {cell.Column + 1}";
}
```

Without code the titles are `A`, `B` and `1`, `2`. To keep the sizes as they are, override `ResizeLines` and return `false`. Merged cells: override `Merges` with a `CellMerges(Rows, Columns)`, and `Add(new CellRange(row, column, rowCount, columnCount))`. The first cell has the content. The user drags titles of rows or columns to another place when you override `CanMoveLines`, and change your data and the axis in `MoveLines`.

Groups that close, with the sum in the row after them, up to 8 in each other:

```csharp
var groups = source.Rows.Outlines;              // or Columns
groups.Group(first: 0, count: 3);               // row 3 has the sum. IsSummaryFirst when it is before
groups.Group(first: 4, count: 2);               // without a row between them they are one group
groups.Close(index: 4, level: 1);
```

## Selection and places

```csharp
new TextBlock(() => grid.Selection.Active is { } cell ? $"Row {cell.Row + 1}" : "Nothing");
grid.Selection.Set(CellRange.Columns(first: 2, count: 1));
grid.GoTo(new CellPosition(20, 3));
foreach (var selected in grid.Selection.Ranges)
{
    var range = selected.Clamp(source.Rows, source.Columns);       // whole rows and columns have no end
    for (var row = range.Row; row < range.RowEnd; row++)
    {
        Use(row, range.Column, range.ColumnEnd);
    }
}
```

- `SelectionMode` of type `CellSelectionMode` allows less. `.OnActivated(e => …)` has the cell of a double-click.
- `ScrollTo(range)`, `VisibleRanges`, `GetBounds(range)`, `HitTest(point)`. `GetView()` and `SetView(view)` keep the place when `Source` changes to another sheet.
- `Marks.Add(new CellMark(source, range, ThemeColor.Ok))` draws a frame that stays with its cells.
- `grid.Pins.Add(new CellPin(source, range, chart))` puts a control above the cells. It scrolls with them.
- A large sheet with few cells: override `UsedRange` and `FindEdge`.
- Cells on a server or in a large file: keep them in a `CellPages<T>`, and override `IsLoaded` and `LoadAsync` with its methods of the same name. Its function gets a `CellRange` and returns the values, row after row.

To write: [cell-editing](cell-editing.md). More: <https://xenoatom.github.io/ui/docs/cell-grids.md>

Whole code, in the folder of this skill: `samples/CellGridSample.cs`.

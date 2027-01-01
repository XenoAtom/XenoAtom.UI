---
title: Cell grids
---

# Cell grids

A `CellGrid` shows cells by the number of their row and column, as a spreadsheet does. If each of your rows is an item, such as a file or a person, use a [data grid](grids.md), which can also sort, filter and open rows.

| Your data | Control |
| :--- | :--- |
| A list of items, each with the same values | [`DataGrid`](grids.md) |
| Items with others inside: folders, a budget, processes | [`DataGrid`](grids.md#rows-that-open-and-close), as a tree data grid |
| A sheet, a matrix, a timetable, a large table of measurements | `CellGrid` |

<!-- given:
double[,] rain = { { 255, 190, 200, 140, 105, 135 }, { 63, 49, 54, 51, 60, 57 }, { 100, 85, 53, 68, 54, 16 }, { 69, 45, 39, 69, 45, 34 }, { 38, 40, 51, 45, 69, 70 } };
CellSource source = CellSource.Create(40, 12, static cell => $"{cell.Row}, {cell.Column}");
CellSource other = CellSource.Create(10, 10, static cell => "");
CellGrid grid = new(CellSource.Create(40, 12, static cell => $"{cell.Row}, {cell.Column}"));
sealed class Meters { public Task<IReadOnlyList<double>> GetAsync(CellRange range, CancellationToken cancel) => Task.FromResult<IReadOnlyList<double>>(new double[range.RowCount * range.ColumnCount]); }
Meters server = new();
-->

For cells that only show a text, a function is enough:

```csharp
var products = new CellGrid(CellSource.Create(1_000_000, 1_000,
    static cell => ((cell.Row + 1L) * (cell.Column + 1)).ToString("N0")))
{
    Name = "Products",
};
```

The grid asks only for cells near the view and keeps none of the others. So a sheet with a million rows opens as fast as a small one, and an empty cell costs nothing.

## Give cells a look

Derive from `CellSource` when cells have colors, lines or texts of different kinds. `Show` writes what is in a cell, and `GetText` is for everything that needs its text alone:

```csharp
var sheet = new CellGrid(new RainSheet(rain)) { Name = "Rain", Height = 220 };

sealed class RainSheet(double[,] rain) : CellSource(
    new CellAxis(rain.GetLength(0), 26), new CellAxis(rain.GetLength(1), 70))
{
    public override void Show(CellPosition cell, in CellWriter writer)
    {
        if (rain[cell.Row, cell.Column] >= 100)
        {
            writer.Fill(ThemeColor.AccentSoft);
        }

        writer.Text(GetText(cell), new CellTextStyle { Align = TextAlign.End });
    }

    public override string GetText(CellPosition cell)
        => rain[cell.Row, cell.Column].ToString("0");
}
```

![A sheet with the rain of five cities in six months. The cells with 100 and more have a blue ground](../img/shots/cell-grids-light.webp)

A `CellWriter` has `Text`, `Fill`, `Border`, `Icon`, `Lamp` and `Check`. Use colors of the theme, so that the sheet looks right in the light and in the dark.

`Long` in the `CellTextStyle` says what happens to a text that is wider than its cell:

- **`Cut`** ends it with an ellipsis. This is the default.
- **`Wrap`** uses more lines, as far as the row is high enough.
- **`OverEmpty`** goes on over the empty cells beside it.
- **`Hashes`** shows `###`. Use it for numbers: a number that is cut looks like another number.

## Rows and columns

`Rows` and `Columns` of a source are a `CellAxis`. It has their number and sizes:

```csharp
source.Columns.SetSize(first: 0, count: 1, size: 160);
source.Rows.Hide(first: 10, count: 5);
source.Rows.Insert(index: 3, count: 2);
source.Rows.Insert(index: source.Rows.Count, count: 1_000);
```

The user drags the end of a title to change a size. A double-click there makes it fit the content, as `grid.Fit` does. To keep a sheet locked, override `ResizeLines` and return `false`.

`Frozen` keeps rows and columns at the edges while the others scroll:

```csharp
grid.Frozen = new CellPanes(Rows: 1, Columns: 2, RowsAtEnd: 1);
```

The user can also drag the titles of selected rows or columns to another place. For that, say in `CanMoveLines` that it is allowed, and change your data and the axis in `MoveLines`.

## Group rows and columns

A group hides its rows when the user closes it, and the row with the sum stays:

```csharp
(string Place, int Visitors)[] visits =
[
    ("Bergen", 48), ("Oslo", 330), ("Trondheim", 41), ("Norway", 419),
    ("Kyoto", 260), ("Tokyo", 890), ("Japan", 1150), ("Both", 1569),
];
var museums = new CellGrid(CellSource.Create(visits.Length, 2, cell => cell.Column == 0
    ? visits[cell.Row].Place
    : visits[cell.Row].Visitors.ToString("N0"))) { Name = "Visitors" };

var groups = museums.Source.Rows.Outlines;
groups.Group(first: 0, count: 3);
groups.Group(first: 4, count: 2);
groups.Close(index: 4, level: 1);
```

![Visitors of museums. A line beside the titles goes from Bergen to the sum of Norway, and the cities of Japan are closed](../img/shots/cell-grids-groups-light.webp)

The buttons are beside the titles, and the numbers above them show all groups up to a level, as `ShowLevels` does. Columns have `Outlines` too.

- **Groups in groups:** call `Group` for a range around others. Each line can be in up to 8.
- **Two groups side by side** need a row between them. Without one, they are one group.
- **A sum before its group:** set `IsSummaryFirst`.

Groups follow when you insert or remove rows. Without a mouse, <kbd>Alt</kbd>+<kbd>Shift</kbd>+<kbd>↑</kbd> closes the group of the active cell, and <kbd>Alt</kbd>+<kbd>Shift</kbd>+<kbd>↓</kbd> opens it.

## Titles

Without any code, the titles are `A`, `B`, `C` and `1`, `2`, `3`. They are a source too, so they can have several lines, colors and merged cells. Give yours the axis of the sheet:

```csharp
grid.ColumnTitles = new MonthTitles(grid.Source.Columns);
grid.ShowsRowTitles = false;

sealed class MonthTitles(CellAxis columns) : CellSource(new CellAxis(1, 26), columns)
{
    public override void Show(CellPosition cell, in CellWriter writer)
        => writer.Text(GetText(cell), new CellTextStyle { Align = TextAlign.Center });

    public override string GetText(CellPosition cell) => $"Month {cell.Column + 1}";
}
```

## Merge cells

Return a `CellMerges` from `Merges`. The first cell of a range has the content, and the others are not asked:

```csharp
sealed class Plan : CellSource
{
    private readonly CellMerges _merges;

    public Plan() : base(new CellAxis(20, 26), new CellAxis(5, 120))
    {
        _merges = new CellMerges(Rows, Columns);
        _merges.Add(new CellRange(row: 0, column: 0, rowCount: 1, columnCount: 5));
    }

    public override CellMerges Merges => _merges;

    public override void Show(CellPosition cell, in CellWriter writer)
        => writer.Text(GetText(cell));

    public override string GetText(CellPosition cell) => cell == default ? "Monday" : "";
}
```

The ranges follow when rows and columns are inserted or removed.

## Change cells

Tell the source which cells have changed. The grid draws only those that are in view:

```csharp
source.Invalidate(new CellPosition(4, 2));
source.Invalidate(new CellRange(row: 0, column: 3, rowCount: 100, columnCount: 1));
```

A cell that reads a [`State`](values.md) in `Show` needs no call. The grid hears of the change by itself.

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

`SelectionMode` allows less: one cell, one range, whole rows or nothing. `Activated` tells that the user has double-clicked a cell or pressed <kbd>Enter</kbd>.

For a large sheet with few filled cells, override `UsedRange` and `FindEdge` of your source. Then <kbd>Ctrl</kbd> with an arrow jumps to the next filled cell without asking each one, and copying a whole column leaves out its empty end.

To add another format to the clipboard, or to refuse, handle `Copying`:

```csharp
grid.Copying += (_, e) => e.IsHandled = e.Ranges.Count > 1;
```

## Let the user write

Say with `CanWrite` which cells can change, and take the text in `SetText`. It returns `null`, or what is wrong, which the grid shows at the cell:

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

### A bar above the sheet

`EditBar` is a text area that shows the text of the active cell. The user can write in the bar or in the cell, and both show the same text:

```csharp
var bar = new TextArea { Name = "Cell", MinRows = 1, MaxRows = 4 };
grid.EditBar = bar;
```

### Your own editor

`CreateEditor` makes what the user writes with. Derive from `CellTextEditor` for a text with rules, or from `CellEditor` for another control. An editor with `TakesCells` gets the cells that the user clicks, as a formula does. A choice in a `Select`, a `ComboBox` or a date or time picker ends the edit. A control of your own does the same with `Raise(CellEditing.FinishedEvent)`.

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

## Load cells when they are needed

If the cells are on a server or in a large file, keep them in `CellPages`. It asks for a block of cells when the user looks at it, and forgets the blocks that nobody has seen for a long time:

```csharp
var usage = new CellGrid(new Usage(server)) { Name = "Electricity" };

sealed class Usage : CellSource
{
    private readonly CellPages<double> _pages;

    public Usage(Meters server) : base(new CellAxis(1_000_000, 24), new CellAxis(1_000, 72))
        => _pages = new CellPages<double>(Rows, Columns, server.GetAsync);

    public override bool IsLoaded(CellPosition cell) => _pages.IsLoaded(cell);

    public override ValueTask LoadAsync(CellRange range, CancellationToken cancel)
        => _pages.LoadAsync(range, cancel);

    public override string GetText(CellPosition cell)
        => _pages.TryGet(cell, out var value) ? value.ToString("0.0") : "";

    public override void Show(CellPosition cell, in CellWriter writer)
        => writer.Text(GetText(cell), new CellTextStyle { Align = TextAlign.End });
}
```

Your function gets a `CellRange` and returns its values, row after row. With a store of your own, override `IsLoaded` and `LoadAsync` without `CellPages`.

- **Until the cells arrive**, the grid shows a gray bar in each of them, and `IsLoading` is `true`.
- **If a request fails**, the cells show a warning sign, and `LoadError` has the reason. A click on such a cell asks again.
- **Nobody can write** in a cell that is not loaded. It is not empty: its value is only not known yet.
- **Copying loads** what is missing in the selection first.

## Find a place

- **`ScrollTo`** brings a range into view.
- **`VisibleRanges`** has the cells that the user sees, one range for each part with frozen cells.
- **`GetBounds`** and **`HitTest`** go from a cell to its place, and back.

## Next step

For rows that are items, go on with [data grids](grids.md).

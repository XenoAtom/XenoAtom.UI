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

Let the user [select and edit the cells](cell-editing.md).

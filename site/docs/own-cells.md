---
title: Custom columns and cells
---

# Custom columns and cells

When no column of a [data grid](grids.md) shows your value as you want, write your own. A [cell grid](cell-grids.md) has the same tools.

<!-- given:
sealed record Song(int Id, string Name, int Rating);
BindableList<Song> songs = [new(1, "Northern line", 4), new(2, "Two rivers", 2), new(3, "Paper boats", 5), new(4, "Nine to nine", 0)];
string[,] shifts = { { "Aiko", "Early", "Early", "Late", "Late", "Free" }, { "Ines", "Late", "Late", "Free", "Early", "Early" }, { "Marek", "Free", "Early", "Early", "Early", "Late" }, { "Lena", "Early", "Free", "Late", "Late", "Late" } };
CellGrid grid = new(CellSource.Create(40, 12, static cell => $"{cell.Row}, {cell.Column}"));
-->

| You want | Use |
| :--- | :--- |
| A number, a date, a check box or a lamp | The [columns of the library](grids.md#columns) |
| Another column in some rows | [`MixedColumn`](grids.md#another-control-in-each-row) |
| Something drawn, in thousands of rows | A `DataGridColumn<T>` of your own |
| A button or a chart in each row | `VisualColumn`. It costs more than a cell that is drawn |
| Another control to edit with | `Editor` of a column, or a `CellEditor` |
| Another frame, selection or check box | A `CellRenderer` |

## Draw a column

This column shows a rating as five dots:

```csharp
sealed class RatingColumn() : DataGridColumn<Song>("Rating")
{
    protected override void Show(Song song, in CellWriter cell)
        => cell.Drawing(new SizeF64(68, 12), song.Rating, static (context, place, rating) =>
        {
            for (var i = 0; i < 5; i++)
            {
                var dot = RectF64.FromSize(place.Left + (i * 14), place.Top, 12, 12);
                context.Fill(dot, 6, i < rating ? ThemeColor.Accent : ThemeColor.Well);
            }
        });

    protected override string GetText(Song song) => $"{song.Rating} of 5";
}
```

```csharp
var album = new DataGrid<Song, int>(songs, static s => s.Id)
{
    Name = "Songs",
    Columns =
    {
        new TextColumn<Song>("Name", static s => s.Name) { Width = Track.Share(1) },
        new RatingColumn { Order = static (a, b) => a.Rating.CompareTo(b.Rating) },
    },
};
```

![Four songs, each with five dots for its rating](../img/shots/own-cells-light.webp)

- **`Show`** says what is in the cell. The grid calls it for each row that comes into view, so do not read files there.
- **`GetText`** is the same cell as a text. Screen readers, the filter, the clipboard and tests use it.
- **`Order`** lets the user sort by the column. Without it, a click on the title does nothing.

`CellWriter` also has `Text`, `Number`, `Icon`, `Lamp` and `Check`. Several calls stand side by side.

## Let the user change it

Override what your column can do. Each method gets the item, so one row can allow what another does not:

```csharp
sealed class LikeColumn(BindableList<Song> songs) : DataGridColumn<Song>("Like")
{
    protected override void Show(Song song, in CellWriter cell)
        => cell.Check(song.Rating > 0, canChange: true);

    protected override string GetText(Song song) => song.Rating > 0 ? "Yes" : "No";

    protected override bool CanToggle(Song song) => true;

    protected override void Toggle(Song song)
        => songs[songs.IndexOf(song)] = song with { Rating = song.Rating > 0 ? 0 : 5 };
}
```

| The user | Override |
| :--- | :--- |
| Presses the cell, or <kbd>Space</kbd> | `CanToggle` and `Toggle` |
| Opens the cell with <kbd>Enter</kbd> | `CanEdit` and `CreateEditor` |
| [Pastes into it](grids.md#select-cells-copy-and-paste) | `ReadText` |

`CreateEditor` returns a `DataGridCellEditor<T>`. It has the control, and writes the value when the edit ends.

## Edit a cell grid with another control

In a cell grid, the source makes the editor. Here a cell takes one of three values:

```csharp
var plan = new CellGrid(new Shifts(shifts)) { Name = "Shifts", ShowsRowTitles = false };

sealed class Shifts(string[,] shifts) : CellSource(new CellAxis(4, 30), new CellAxis(6, 84))
{
    public override void Show(CellPosition cell, in CellWriter writer)
    {
        var text = GetText(cell);
        if (text == "Free")
        {
            writer.Fill(ThemeColor.OkSoft);
        }

        writer.Text(text);
    }

    public override string GetText(CellPosition cell) => shifts[cell.Row, cell.Column];

    public override bool CanWrite(CellPosition cell) => cell.Column > 0;

    public override CellEditor CreateEditor(CellPosition cell, CellEditStart start)
        => new ShiftEditor(new Select<string>(GetText(cell), "Early", "Late", "Free"));

    public override string? SetText(CellPosition cell, string text)
    {
        if (text is not ("Early" or "Late" or "Free"))
        {
            return "Use Early, Late or Free.";
        }

        shifts[cell.Row, cell.Column] = text;
        return null;
    }
}

sealed class ShiftEditor(Select<string> list) : CellEditor(list)
{
    public override object? Value => list.Value;
}
```

![The shifts of four people. The free days are green, and one cell has a list to choose from](../img/shots/own-cells-editor-light.webp)

`SetText` still checks the text, because the user can also paste one.

For a text with rules, derive from `CellTextEditor`. An editor with `TakesCells` gets the cells that the user clicks, as a formula does. The sample [Sheets](../samples/sheets.md) has such an editor.

A choice in a `Select`, a `ComboBox`, a `DatePicker` or a `TimePicker` ends the edit. A control of your own does the same with `Raise(CellEditing.FinishedEvent)`.

## Change how all cells look

One renderer draws the parts that all cells share: the fill, the lines, the check boxes, the selection. Derive from `TimbreCells` and replace one of them:

```csharp
sealed class RoundCells : TimbreCells
{
    protected override void DrawSelectionFrame(
        CellStrip control, DrawContext context, RectF64 place, bool isActive)
        => context.Outline(place, 5, 2, ThemeColor.Accent);
}
```

```csharp
grid.Use(new RoundCells());
```

It works in a data grid too. For the whole app, return it from `GetCells` of a [skin](themes.md).

## Next step

[Tests](testing.md) read a cell by its text, also one that nobody sees.

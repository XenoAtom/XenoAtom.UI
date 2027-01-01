---
title: Data grids
---

# Data grids

A `DataGrid` is a [list](lists.md) with columns. The user can sort, resize and move them. If your items have others inside, it is also a tree data grid: [the rows open and close](#rows-that-open-and-close). For a spreadsheet, whose cells have only a place, use a [cell grid](cell-grids.md).

<!-- given:
sealed record Cost(int Id, string Name, decimal Price, BindableList<Cost>? Parts);
BindableList<Cost> budget = [new(1, "Stage", 60_350, [new(2, "Sound", 27_700, null), new(3, "Light", 10_650, null), new(4, "Roof", 22_000, null)]), new(5, "Artists", 83_700, [new(6, "Travel", 11_500, null)]), new(7, "Insurance", 5_900, null)];
BindableList<Cost> costs =
[
    new(1, "Hall", 4_200, null), new(2, "Band", 6_500, null),
    new(3, "Light and sound", 3_150, null), new(4, "Posters", 480, null), new(5, "Food", 1_240, null),
];
sealed record Month(string Name, decimal Rent, decimal Food, decimal Sum);
BindableList<Month> months = [new("January", 1_180, 486.35m, 1_666.35m), new("February", 1_180, 852.1m, 2_032.1m), new("March", 1_180, 511.75m, 1_691.75m)];
sealed class Option(string name, object value) { public string Name => name; public object Value { get; set; } = value; }
sealed record Service(string Name, LampState Lamp, string State, double Memory, int Priority);
BindableList<Service> services = [new("audio.engine", LampState.Ok, "Running", 212.4, 1), new("audio.mixer", LampState.Ok, "Running", 96.1, 2), new("network", LampState.Caution, "Slow", 48, 0), new("storage", LampState.Off, "Stopped", 0, 5)];
DataGrid<Service, string> grid = new(new BindableList<Service>(), static s => s.Name);
-->

```csharp
var grid = new DataGrid<Service, string>(services, static s => s.Name)
{
    Name = "Services",
    Columns =
    {
        new TextColumn<Service>("Name", static s => s.Name)
        {
            Width = Track.Share(1).Min(140),
        },
        new LampColumn<Service>("State", static s => s.Lamp, static s => s.State),
        new NumberColumn<Service, double>("Memory", static s => s.Memory)
        {
            Format = "0.0",
            Unit = "MiB",
        },
    },
};
```

![A grid with the columns Name, State and Memory, sorted by memory](../img/shots/grids-light.webp)

A click on a title sorts by this column, and another click turns the order around. With <kbd>Shift</kbd>, the user adds a second column. <kbd>Ctrl</kbd>+<kbd>C</kbd>, or <kbd>⌘C</kbd> on a Mac, copies the selected rows, so that a spreadsheet can read them. To copy and paste single cells, see [below](#select-cells-copy-and-paste).

## Columns

| Column | Shows |
| :--- | :--- |
| `TextColumn` | A text, with an icon or a second line if you want |
| `NumberColumn` | A number, aligned at the right |
| `CheckColumn` | A check box. Sorted upwards, the checked ones come first |
| `LampColumn` | A lamp and a word |
| `MixedColumn` | In each row what another column shows, see [below](#another-control-in-each-row) |
| `VisualColumn` | Any visual, such as a button |

Use a `VisualColumn` only if no other column can do it. The grid draws the others itself, without a visual for each cell.

- **`Width`** is a [track](panels.md#grid), as in a `Grid`. Without it, a column is as wide as its title and the first cells need. It gets wider when a value in view changes or a new item comes, but never because the user scrolls. A double-click on the edge of its title, or `grid.Fit(column)`, makes it fit what is in view.
- **`Priority`** says which columns disappear first when there is not enough space. Those with 0 always stay.
- **`FrozenColumns`** on the grid keeps the first columns visible while the others scroll sideways. `FrozenColumnsAtEnd` does the same for the last ones.

## Let the user edit

A column with `Write` can be edited. The grid gives you the item and the new value, and you change your list:

```csharp
new NumberColumn<Service, int>("Priority", static s => s.Priority)
{
    Write = (service, value) =>
        services[services.IndexOf(service)] = service with { Priority = value },
    Validate = static value => value is >= 0 and <= 9 ? null : "Use 0 to 9.",
}
```

![A cell with a number field in it](../img/shots/grids-edit-light.webp)

<kbd>Enter</kbd>, <kbd>F2</kbd> or a double-click opens the cell. <kbd>Enter</kbd> keeps the value, <kbd>Esc</kbd> does not, and <kbd>Tab</kbd> goes to the next cell that can be edited.

If <kbd>Enter</kbd> should open the item instead, set `EditsWithEnter = false`.

Use `Editor` to edit with another control, such as a list of choices:

```csharp
new TextColumn<Service>("State", static s => s.State)
{
    Write = (service, text) =>
        services[services.IndexOf(service)] = service with { State = text },
    Editor = static value => new Select<string>(value, "Running", "Stopped"),
}
```

A choice in a `Select`, a `ComboBox`, a `DatePicker` or a `TimePicker` ends the edit. A control of your own does the same with `Raise(CellEditing.FinishedEvent)`.

When your own code changes a plain property of an item, put the item into the list again, as above. The grid does not see such a change by itself.

### Another control in each row

A list of options has a text in one row and a number in the next. A `MixedColumn` asks you for each item which column draws and edits it:

```csharp
var text = new TextColumn<Option>("Text", static o => (string)o.Value)
    { Write = static (o, value) => o.Value = value };
var number = new NumberColumn<Option, int>("Number", static o => (int)o.Value)
    { Write = static (o, value) => o.Value = value };
var check = new CheckColumn<Option>("Check", static o => (bool)o.Value)
    { Write = static (o, value) => o.Value = value };

var value = new MixedColumn<Option>("Value", o => o.Value switch
{
    string => text,
    int => number,
    bool => check,
    _ => null, // an empty cell
});
```

If only some items can be edited, give a column `CanWrite`. For the settings of one object, a [`PropertyGrid`](forms.md) does all of this by itself.

## Totals, and titles above several columns

```csharp
var costs = new DataGrid<Month, string>(months, static m => m.Name)
{
    ShowsFooter = true,
    RowFill = static m => m.Sum > 2_000 ? ThemeColor.CautionSoft : null,
    Columns =
    {
        new TextColumn<Month>("Month", static m => m.Name)
        {
            Width = Track.Share(1),
            Footer = static () => "Together",
        },
        CreateMoney("Rent", "Costs", static m => m.Rent),
        CreateMoney("Food", "Costs", static m => m.Food),
        CreateMoney("Sum", null, static m => m.Sum),
    },
};

static NumberColumn<Month, decimal> CreateMoney(
    string name, string? group, Func<Month, decimal> get)
    => new(name, get) { Group = group, Format = "N2", Summary = NumberSummary.Sum };
```

![Costs of three months, with the title Costs above Rent and Food, and a total below each column](../img/shots/grids-totals-light.webp)

- **`Summary`** counts what the filters leave: the sum, the average, the smallest or the largest number. In a tree, it counts the items that match, and not the parents that are only there to show them. You can change `Summary`, `Format`, `Unit` and `Footer` while the grid is shown, for example when the user wants the average or another currency.
- **`Footer`** is for a text of your own.
- **`Group`** is a title above the columns beside each other that have the same one.
- **`RowFill`** gives a row a color. Say the reason in a cell too, for people who do not see it.

## Filters

```csharp
grid.ShowsFilters = true;
```

This puts a field below the titles. In a number column, the user can also type `> 100`. A `VisualColumn` has no filter, because the grid does not know what is in it.

[`Filter`, `Order` and `GroupBy`](filter-and-group.md) of the list work here too, for a search field of your own.

## Rows that open and close

Tell the grid what is inside an item, and it is a tree with columns. This is for folders with their sizes, a budget, or the processes of a computer:

```csharp
var costs = new DataGrid<Cost, int>(budget, static c => c.Id, static c => c.Parts)
{
    Name = "Budget",
    Columns =
    {
        new TextColumn<Cost>("Part", static c => c.Name) { Width = Track.Share(1) },
        new NumberColumn<Cost, decimal>("Price", static c => c.Price) { Format = "N0" },
    },
};
```

![A budget with the part Stage open, and Sound, Light and Roof with their prices in it](../img/shots/grids-tree-light.webp)

The third argument is the same as in a [tree](trees.md). It can also return `LazyItems`, which are read when the user opens the item, or `PagedItems`, for millions of them. `Expanded`, `ExpandTo` and `RevealAsync` work as there too.

- **The first column has the arrows.** For another one, set `TreeColumn`.
- **Sorting** keeps children below their parent. Each level has its own order.
- **The filter of a column** keeps the parents of what it finds, and opens them. Without the filter, the same rows are open as before. It looks only at items that are loaded.
- **<kbd>→</kbd> and <kbd>←</kbd>** open and close an item in the column with the arrows. In the other columns they go to the next cell.
- **`CanMoveItems()`** lets the user drag the rows to another place, also into another item, as in a [tree](trees.md#let-the-user-move-items).
- **Groups** are not possible.

Use an ID as the key, and not a path. With a path, a new name for a folder would change the key of everything inside.

## Select cells, copy and paste

Some tables are filled by hand, or with numbers from a spreadsheet. Let the user select cells there, and not rows:

```csharp
var budget = new DataGrid<Cost, int>(costs, static c => c.Id)
{
    Name = "Budget",
    SelectionUnit = DataGridSelectionUnit.Cells,
    Columns =
    {
        new TextColumn<Cost>("Part", static c => c.Name) { Width = Track.Share(1) },
        new NumberColumn<Cost, decimal>("Price", static c => c.Price)
        {
            Write = (cost, price) =>
                costs[costs.IndexOf(cost)] = cost with { Price = price },
            Validate = static price => price < 0 ? "Use 0 or more." : null,
        },
    },
};
```

![A budget in which the prices of three rows are selected](../img/shots/grids-cells-light.webp)

A drag selects several cells, and so do the arrows with <kbd>Shift</kbd>. <kbd>Ctrl</kbd>+<kbd>C</kbd> copies them, and <kbd>Ctrl</kbd>+<kbd>V</kbd> pastes. On a Mac it is <kbd>⌘</kbd>.

A paste starts at the first selected cell. One copied value fills all selected cells.

**A paste is done completely or not at all.** The grid first reads all texts and asks `Validate`. If one cell cannot take its value, nothing changes, and the grid says why next to this cell. Otherwise it calls `Write` for each cell, with the item as it is at that moment.

The grid follows each item while your `Write` methods change the list, also when an item gets another key and another place. Only one case is open: a value is the key, and your app puts two new items into the list that both have it. The grid cannot tell which one is meant, so it leaves out the cells after the key, and `PasteAsync` returns `false`.

- **`SelectedCells`** has the two corners: the keys of their items, and their columns. `SelectCells` selects others.
- **`CopyAsync` and `PasteAsync`** do the same as the keys, for your own buttons and menus.
- **A column of your own** can be pasted into when it overrides `ReadText`.

If a cell has only a row number and a column number, and there is no item for a row, use a [cell grid](cell-grids.md).

## Save what the user has changed

`Width` and the order of `Columns` change when the user drags a title. `Sorts` has the columns that sort the grid. Read them when the app closes, and set them again at the next start. In a tree, `Expanded` has the keys of the open items.

## Next step

Some lists are too long to load. See [very many items](many-items.md).

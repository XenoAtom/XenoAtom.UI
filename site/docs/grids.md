---
title: Data grids
---

# Data grids

A `DataGrid` is a [list](lists.md) with columns. The user can sort, resize and move them. If your items have others inside, it is also a tree data grid: [the rows open and close](#rows-that-open-and-close). For a spreadsheet, whose cells have only a place, use a [cell grid](cell-grids.md).

<!-- given:
sealed record Cost(int Id, string Name, decimal Price, BindableList<Cost>? Parts);
BindableList<Cost> budget = [new(1, "Stage", 60_350, [new(2, "Sound", 27_700, null), new(3, "Light", 10_650, null), new(4, "Roof", 22_000, null)]), new(5, "Artists", 83_700, [new(6, "Travel", 11_500, null)]), new(7, "Insurance", 5_900, null)];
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

A click on a title sorts by this column, and another click turns the order around. With <kbd>Shift</kbd>, the user adds a second column. <kbd>Ctrl</kbd>+<kbd>C</kbd>, or <kbd>⌘C</kbd> on a Mac, copies the selected rows, so that a spreadsheet can read them.

## Columns

| Column | Shows |
| :--- | :--- |
| `TextColumn` | A text, with an icon or a second line if you want |
| `NumberColumn` | A number, aligned at the right |
| `CheckColumn` | A check box. Sorted upwards, the checked ones come first |
| `LampColumn` | A lamp and a word |
| `VisualColumn` | Any visual, such as a button |

Use a `VisualColumn` only if no other column can do it. The grid draws the others itself, without a visual for each cell.

- **`Width`** is a [track](panels.md#grid), as in a `Grid`. Without it, a column is as wide as its title and the first cells need. It gets wider when a value in view changes or a new item comes, but never because the user scrolls. A double-click on the edge of its title, or `grid.Fit(column)`, makes it fit what is in view.
- **`Priority`** says which columns disappear first when there is not enough space. Those with 0 always stay.
- **`FrozenColumns`** on the grid keeps the first columns visible while the others scroll sideways.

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
- **Groups** are not possible.

Use an ID as the key, and not a path. With a path, a new name for a folder would change the key of everything inside.

## Save what the user has changed

`Width` and the order of `Columns` change when the user drags a title. `Sorts` has the columns that sort the grid. Read them when the app closes, and set them again at the next start. In a tree, `Expanded` has the keys of the open items.

## Next step

Some lists are too long to load. See [very many items](many-items.md).

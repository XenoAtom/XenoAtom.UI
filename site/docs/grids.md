---
title: Data grids
---

# Data grids

A `DataGrid` is a [list](lists.md) with columns. The user can sort, resize and move them.

<!-- given:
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

- **`Width`** is a [track](panels.md#grid), as in a `Grid`. Without it, a column is as wide as its title and the widest cell seen so far.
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

## Save what the user has changed

`Width` and the order of `Columns` change when the user drags a title. `Sorts` has the columns that sort the grid. Read them when the app closes, and set them again at the next start.

## Next step

Some lists are too long to load. See [very many items](many-items.md).

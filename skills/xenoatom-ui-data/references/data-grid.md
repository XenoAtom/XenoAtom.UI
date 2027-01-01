# Data grid

```csharp
var grid = new DataGrid<Service, string>(services, static s => s.Name)
{
    Name = "Services",
    Columns =
    {
        new TextColumn<Service>("Name", static s => s.Name) { Width = Track.Share(1).Min(140), Icon = static _ => Icons.Services },
        new LampColumn<Service>("State", static s => s.Lamp, static s => s.StateText),
        new NumberColumn<Service, double>("Memory", static s => s.Memory) { Format = "0.0", Unit = "MiB" },
        new CheckColumn<Service>("Restarts", static s => s.Restarts) { Write = static (s, value) => s.Restarts = value },
    },
}.OnActivated(e => Open(e.Value));
```

It has all of a [list](lists.md): selection, `ItemActions`, `ItemMenu`, `Filter`, `GroupBy`, `EmptyContent`, `RowHeight`. A click on a title sorts, Shift adds a second column, Ctrl+C copies the rows as a table.

| Column | Shows |
| :--- | :--- |
| `TextColumn<T>` | Text, with `Icon`, `Detail` (second line), `Color`, `Lamp` |
| `NumberColumn<T, TValue>` | A number at the end, with `Format` and `Unit`. `HasValue` leaves a cell empty |
| `CheckColumn<T>` | A check box |
| `LampColumn<T>` | A lamp and a word |
| `VisualColumn<T>` | Any visual, `(name, item => visual, item => text)`. Slower: only if no other does it |

- A date is a `TextColumn` with a text. It then sorts as a text, so give it `Order = static (a, b) => a.Date.CompareTo(b.Date)`.
- `Width` is a `Track`. Without it the column fits its title and its first cells. Give one column `Track.Share(1)`.
- `Priority` above 0: this column goes first when there is too little room. `FrozenColumns = 1` keeps the first while others scroll. `IsVisible`, `CanSort`, `CanMove`, `CanResize`, `CanFilter` of a column.
- `grid.ShowsFilters = true` puts a filter field below each title. In numbers, `> 100` works.
- Sort from code: `grid.Sorts.Add(new DataGridSort(grid.Columns[2], IsDescending: true))`.
- To save for the next start: `Width` and order of `Columns`, `Sorts`, `Expanded`.

## Edit

`Write` makes a column editable. With records, replace the item:

```csharp
new NumberColumn<Setting, int>("Value", static s => s.Value)
{
    Write = (setting, value) => settings[settings.IndexOf(setting)] = setting with { Value = value },
    Validate = static value => value is >= 0 and <= 9 ? null : "Use 0 to 9.",
};
```

Enter, F2 or a double-click opens the cell, Tab goes to the next editable one. `EditsWithEnter = false` when Enter should activate. `Editor = value => new ComboBox(value, "A", "B")` gives the cell another control.

## Rows that open

```csharp
new DataGrid<Cost, int>(budget, static c => c.Id, static c => c.Parts)
{
    Name = "Budget",
    Columns =
    {
        new TextColumn<Cost>("Part", static c => c.Name) { Width = Track.Share(1) },
        new NumberColumn<Cost, decimal>("Price", static c => c.Price) { Format = "N0" },
    },
};
```

The third function is that of a [tree](trees.md). `Expanded`, `ExpandTo`, `RevealAsync`, `FilterMode` work too. `TreeColumn` chooses the column with the arrows. No groups here.

Values that change often: items with `[Bindable]` properties, and the grid draws only the cells that changed. More: <https://xenoatom.github.io/ui/docs/grids.md>

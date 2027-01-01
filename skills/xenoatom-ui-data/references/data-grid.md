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
| `MixedColumn<T>` | For each item what another column shows and edits: `("Value", item => item.Value is bool ? check : text)`, `null` for an empty cell. Create these columns once, outside. The options of one object are a `PropertyGrid` |

- A date is a `TextColumn` with a text. It then sorts as a text, so give it `Order = static (a, b) => a.Date.CompareTo(b.Date)`.
- `Width` is a `Track`. Without it the column fits its title and its first cells. Give one column `Track.Share(1)`.
- `Priority` above 0: this column goes first when there is too little room. `FrozenColumns = 1` keeps the first while others scroll, `FrozenColumnsAtEnd` the last. `IsVisible`, `CanSort`, `CanMove`, `CanResize`, `CanFilter` of a column.
- `grid.ShowsFilters = true` puts a filter field below each title. In numbers, `> 100` works.
- Sort from code: `grid.Sorts.Add(new DataGridSort(grid.Columns[2], IsDescending: true))`.
- `SelectionUnit = DataGridSelectionUnit.Cells`: the user selects cells in place of rows, see `SelectedCells`. `CopyAsync()` and `PasteAsync()` do from code what Ctrl+C and Ctrl+V do.
- More than 10,000 items are sorted and filtered in parts, and the window stays responsive. `IsArranging` is `true` in the meantime.
- To save for the next start: `Width` and order of `Columns`, `Sorts`, `Expanded`, the `Keys` of `ClosedGroups`.

## Totals, titles above columns, colors of rows

```csharp
new DataGrid<Cost, int>(budget, static c => c.Id)
{
    Name = "Budget",
    ShowsFooter = true,
    RowFill = static c => c.Price > 1_000 ? ThemeColor.CautionSoft : null,       // say why in a cell too
    Columns =
    {
        new TextColumn<Cost>("Part", static c => c.Name) { Width = Track.Share(1), Footer = static () => "Together" },
        new NumberColumn<Cost, decimal>("Price", static c => c.Price) { Group = "Money", Format = "N2", Summary = NumberSummary.Sum },
        new NumberColumn<Cost, decimal>("Tax", static c => c.Price * .2m) { Group = "Money", Format = "N2", Summary = NumberSummary.Sum },
    },
};
```

`Summary` counts what the filters leave: `Sum`, `Average`, `Minimum`, `Maximum`. Columns beside each other with the same `Group` have one title above them.

## Edit

`Write` makes a column editable. With records, replace the item:

```csharp
new NumberColumn<Setting, int>("Value", static s => s.Value)
{
    Write = (setting, value) => settings[settings.IndexOf(setting)] = setting with { Value = value },
    Validate = static value => value is >= 0 and <= 9 ? null : "Use 0 to 9.",
};
```

F2 opens the cell of the current column, or else of the first that can be edited. Enter and a double-click open it only in a column that can be edited, and not with `EditsWithEnter = false`: then they activate the row. Tab goes to the next one that can be edited. A `CheckColumn` with `Write` is not opened: a click or Space changes it. `CanWrite = static s => !s.IsLocked` allows it only for some items.

`Editor` of a `TextColumn` gives the cell another control. With a `Select`, open its list, which needs it in the window. The choice of the user ends the edit:

```csharp
var grid = new DataGrid<Order, int>(orders, static o => o.Id)
{
    Name = "Orders",
    Columns =
    {
        new TextColumn<Order>("Status", static o => o.Status)
        {
            Write = (order, status) => orders[orders.IndexOf(order)] = order with { Status = status },
            Editor = value =>
            {
                var select = new Select<string>(value, "Open", "Sent", "Paid");
                Dispatcher.Current.Post(select.Open);            // a moment later it is in the window
                return select;
            },
        },
    },
};
```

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

Values that change often: items with `[Bindable]` properties, and the grid draws only the rows that changed. So a function of a column runs also when another cell of its row has changed: keep it cheap. More: <https://xenoatom.github.io/ui/docs/grids.md>

Whole code, in the folder of this skill: `samples/DataGridSample.cs`, `samples/TreeGridSample.cs`.

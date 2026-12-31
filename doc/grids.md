# Data grids

<!-- given:
sealed record Service(string Name, LampState Lamp, string State, double Memory, bool IsAutomatic, int Priority);
Service[] all = [];
BindableList<Service> services = null!;
TestApplication app = null!;
-->

```csharp
var services = new BindableList<Service>(all);

new DataGrid<Service, string>(services, static s => s.Name)
{
    Name = "Services",
    SelectionMode = SelectionMode.Several,
    FrozenColumns = 1,                          // The name stays while the others are scrolled to the side
    Columns =
    {
        new TextColumn<Service>("Name", static s => s.Name) { Width = Track.Share(1).Min(140) },
        new LampColumn<Service>("State", static s => s.Lamp, static s => s.State),
        new NumberColumn<Service, double>("Memory", static s => s.Memory) { Format = "0.0", Unit = "MiB" },
        new CheckColumn<Service>("Starts alone", static s => s.IsAutomatic)
        {
            Write = (service, isOn) => services[services.IndexOf(service)] = service with { IsAutomatic = isOn },
        },
    },
};
```

A `DataGrid` is a [list](lists.md) with columns. The keys, the selection, `Filter`, `Order`, `GroupBy`, `PagedItems<T>` and `EmptyContent` are the same, so read about them there. This page is about what is new.

## Columns

| Column | A cell shows |
| :--- | :--- |
| `TextColumn<T>` | A text in one line. `Color`, `Icon` and `Lamp` go by the item. `Detail` is a quiet second line below it, for a grid whose `RowHeight` has room for both. `Shown` writes the text in another way for reading, such as [a name from somebody else](safety.md#names-from-outside) |
| `NumberColumn<T, TValue>` | A number at the right side, with `Format` and `Unit`. One for which `HasValue` says no is a dash |
| `CheckColumn<T>` | A check box. A press on it writes at once |
| `LampColumn<T>` | A lamp and a word |
| `VisualColumn<T>` | Any visual, such as a button or a progress bar |

- **The grid draws the cells itself.** Only a cell of a `VisualColumn` has a visual, and the one in which somebody writes. So take a `VisualColumn` only for what the others cannot do. For another look, make a class from `DataGridColumn<T>` and draw with the `DataGridCell` that its `Show` gets: texts, icons, and with `Drawing` anything else, such as a small picture. A size from `cell.Sizes` grows with the texts. Its `GetText` says what the cell is for a screen reader, the clipboard and the filter.
- **The functions of a column run for each picture and each comparison.** Give them a text that is there already. One that is put together each time costs memory with each scroll, and makes a sort three times slower.
- **A value that never rests** can be a `State<T>` in the item: `static s => s.Load.Value`. When it changes, the grid draws only this row again.

### Width

`Width` is a `Track`, as in a `Grid`: `Track.Auto` for the content, which is the default, `Track.Fixed(120)`, or `Track.Share(1)` for a part of the room that is left. `Min` and `Max` set limits.

- **By content** it gets as wide as the widest cell that somebody has seen, up to 480. It does not get narrower by itself, so nothing jumps while somebody scrolls.
- **`Priority`** says which columns go when there is no room. The one with the largest number goes first. Those with 0, the default, stay, and then the grid is scrolled to the side.
- **`FrozenColumns`** stay at the start. When they leave no room for the others, all are scrolled.
- **Hundreds of columns** are no problem: there are cells and titles only near what can be seen.

The user changes the width at the end of a title, and a double click there fits it to the content. They drag a title to another place. The app sees this in `Width` and in the order of `Columns`, and can save it. A width that follows a function stays as the function says. `CanResize`, `CanMove`, `CanSort` and `CanFilter` turn these things off for a column, and `IsVisible` hides it.

## Sort and filter

- **A click on a title** sorts by this column, and the next one turns the order around. With Shift the others stay, and it is one more. The third click with Shift takes it out.
- **`Sorts`** has these columns, the most important one first. The app reads it and changes it.
- **Texts are compared in the language of the app**, and numbers as numbers. Items without a number are last in both directions. `Order` of a column compares in another way.
- **A changed item goes to its new place** when the app writes it into the list. A `State<T>` in an item does not move its row: call `Refresh()` for this.
- **`ShowsFilters`** puts a field below each title. A text finds what contains it. A `CheckColumn` and a `VisualColumn` have no field. A number column also knows `> 10`, `>=`, `<`, `<=` and `= 10`. The app reads and writes the text in `Filter` of the column, and it counts also while the fields are hidden.
- **The app can sort:** with `SortsItems = false` the grid leaves the items as they are. The app reads `Sorts` and changes the order in its list, for example on another thread because there are very many. The sample [`Files`](../samples/Files) does it.
- **With `PagedItems<T>`** the grid has only some items, so it does not sort and filter them. The function that loads a page reads `Sorts` and `Filter`, and asks the server. When the user changes them it runs again.

## Writing in a cell

A column with `Write` can be edited. The grid changes no item: it gives the item and the new value to the app, which puts a changed item into its list or sends it to a server.

```csharp
new NumberColumn<Service, int>("Priority", static s => s.Priority)
{
    Write = (service, value) => services[services.IndexOf(service)] = service with { Priority = value },
    Validate = static value => value is >= 0 and <= 9 ? null : "Use 0 to 9.",
}
```

- **Enter, F2 or a double click** opens the cell. The usual control is a `TextBox` or a `NumberBox`, and `Editor` of the column makes another one, for example a `Select`.
- **When Enter opens the item,** as with files, set `EditsWithEnter = false`. Then Enter and a double click raise `Activated`, and only F2 opens the cell. `GetSelected` of a `TextColumn` selects a part of the text, such as a name without its ending.
- **Enter** takes the value, **Escape** gives it up, and **Tab** takes it and goes to the next cell of the row that can be written. Up and Down take it and go to another row.
- **A value that `Validate` refuses** does not leave the cell with a key. A click somewhere else gives it up, while a valid value is kept.
- **When the item changes meanwhile**, `Write` gets the newest one. When it goes, the edit goes too. An unchanged value is not written.
- **A shortcut of the app such as Ctrl+S** does not end the edit. Call `EndEdit(keeps: true)` before you save.
- `BeginEdit()`, `EndEdit(keeps)`, `IsEditing` and `CurrentColumn` do the same from code. `BeginEdit()` in the cell that is open changes nothing. In another one it takes the value first, and gives `false` when `Validate` refuses it.

## What the user does

These come in addition to the keys of a [list](lists.md#what-the-user-does):

| With | It does |
| :--- | :--- |
| Left, Right | Go to a cell of the row |
| Space | Turns a check box on or off when its cell is the current one, otherwise it selects the row |
| A drag from a row that can be dragged | Drags it from the text or the control of a cell. From its free part, beside a text or behind the last column, it draws [a rectangle](lists.md#with-a-rectangle) that selects. A row that is selected is dragged from everywhere |
| Ctrl+C, ⌘C | Copies the selected rows, or the current one. A spreadsheet reads them, with the columns that are visible in their order |
| Shift+Tab | Goes from the rows to the filters and the titles |
| Left, Right in the titles | Go to a title |
| Space, Enter in the titles | Sort, with Shift by one more |
| Ctrl or ⌘ with Left, Right in the titles | Make the column narrower or wider |
| The same with Shift | Moves the column |
| Down in the titles and the filters | Goes to the rows |

## For screen readers, tests and agents

The grid has the role `Grid`, each row is a `Row` with all its cells in its name, and each title a `ColumnHeader` whose value says how it is sorted. The value of the current row is its current cell, so Left and Right say each one.

```csharp
app.Find(Role.ColumnHeader, "Memory").Click();
app.Find(Role.TextBox, "Filter Name").Fill("audio");
app.Find(Role.Row, row => row.Name!.StartsWith("Audio,")).Select();     // before DragTo: the middle of a row is often free, and there only a selected one is dragged
```

## What it costs

- **A scroll** up, down or to the side allocates nothing. To the side only the strip of cells moves, and no cell is drawn again until other columns come near. Only a `State<T>` in an item can need 64 bytes once, when a column without a fixed width shows it: the grid measures and draws the cell, and the value then has two readers.
- **A sort of 100,000 items** takes about 25 ms by a number and 100 ms by a text on an Apple M-series computer, and a filter for a text about 30 ms at first and 5 ms after that.

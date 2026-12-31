# Lists

<!-- given:
sealed class Service { public string Name => ""; public string Machine => ""; public LampState State => default; public int Memory => 0; public bool IsOn => true; }
Service[] all = [];
BindableList<Service> services = null!;
void Open(Service service) { }
void Toggle(Service service) { }
Visual CreateRow(State<Service> service) => new TextBlock();
Visual CreateRow(State<Customer> customer) => new TextBlock();
sealed record Folder(string Name, string Path);
BindableList<Folder> folders = null!;
sealed record Customer(int Id);
sealed class Server { public Task<Page<Customer>> FindAsync(string term, int start, int count, CancellationToken token) => Task.FromResult(new Page<Customer>([], 0)); }
Server server = null!;
SearchBox search = null!;
sealed record Photo(string Name, string Path, Bitmap Thumbnail, int Width, int Height);
BindableList<Photo> photos = null!;
TestApplication app = null!;
-->

```csharp
var services = new BindableList<Service>(all);
var selected = new ItemSelection<string>();

new ListView<Service, string>(services, static s => s.Name, static s => new HStack(
    new Lamp().State(() => s.Value.State),
    new TextBlock(() => s.Value.Name).Grow(1),
    new TextBlock(() => $"{s.Value.Memory} MiB")) { Spacing = 12 })
{
    Name = "Services",
    ItemText = static s => s.Name,              // For somebody who types the first letters
    SelectionMode = SelectionMode.Several,
    Selection = selected,
}.OnActivated(e => Open(e.Value));              // A double click or Enter
```

A list has rows only for what can be seen, and for half of its height above and below. So a million items cost no more than a few hundred, and a scroll makes nothing new.

- **The key** says which item is which: a name or a number that no other item has. The selection and the current row belong to it, so they stay with the item when the list is sorted or gets all items again. With the same key twice both rows are there and are selected together, and what somebody has written into one of them can go to the other after a change.
- **The app changes the `BindableList`**, and the list follows. The first row in view keeps its place when something changes above it. Only at the very start new items push the others down, so that they can be seen.
- **Items that come, go or move** are at their place at once. With `RowMotion = Motion.Eighth` the rows glide there. After more than eight changes at once nobody could follow, so they are just there.
- **`EmptyContent`** is what the list shows without items: say what is missing, and what to do about it.
- **The list has no background.** Put it on a `Plate` when it needs one.

For the output of a program, use a [`LogView`](logs.md). It is such a list too, and it takes its lines from any thread.

## Only some items, in another order

```csharp
var search = new SearchBox { Name = "Search" };
var list = new ListView<Service, string>(services, static s => s.Name, CreateRow)
    .Filter(() =>
    {
        var term = search.Term;
        return s => s.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase);
    })
    .Order(static (a, b) => b.Memory.CompareTo(a.Memory));

search.ResultCount(() => list.ItemCount).TotalCount(() => services.Count).Results = list;
```

- **Read what somebody searches for outside of the filter**, as above. The function runs again when the term changes, and the list looks at all items with the new filter.
- **What the filter and the order read of an item is no dependency.** A list of 100,000 items would have as many. Write the item again (`services[i] = changed`), and the list looks at this one only. When something in many items has changed, such as the memory of all services, call `Refresh()`.
- **The selection and the current row stay with their items**, also with those that the filter takes out.
- `ItemCount` and all indices of the list are about what it shows.

A `SearchBox` is a `TextBox` with a few things more:

- **`Term`** is the text a sixteenth (125 ms) after the last key, so that the list does not look at all items for each letter. `Delay` changes this. After Enter, and when the field is empty, it is there at once.
- **`ResultCount` and `TotalCount`** show "2 of 48" in the field. A screen reader says it.
- **`Results`** gets the keyboard with Down, and with Escape when the field is empty. The first Escape empties it.

## Check boxes

```csharp
var chosen = new ItemSelection<string>();
new SelectionList<Folder, string>(folders, static f => f.Path)
{
    Name = "Folders to copy",
    ItemText = static f => f.Name,
    Checked = chosen,
    ShowsAll = true,
};
```

A `SelectionList` has a check box for each item. A press on a row or Space turns it on and off, and `CheckedChanged` tells of it. It is for a choice that stays there while somebody makes it, and that no other click takes away.

- **`Checked`** has the keys, as `Selection` has in each list. So a check stays while a filter hides its item.
- **`ShowsAll`** adds a line above the items. Its box checks all, or none when all are checked already, and it has a line in it when some are. It says how many: "3 of 12".
- **With a filter** this line is only about the items that the list shows, and leaves the hidden ones as they are. Items that come later are not checked by themselves.
- **Another visual** for an item is the third argument, as with a `ListView`. The check box stays before it.

Not every list can do all of this:

| | `Filter` | `Order` | `GroupBy` |
| :--- | :---: | :---: | :---: |
| `ListView`, `TileView`, `DataGrid`, `SelectionList`, `NavigationList` | ✓ | ✓ | ✓ |
| `TreeView`, in each level | ✓ | ✓ | |
| `LogView`, `DocumentFlow` | ✓ | | |

The methods are only where they work. `ItemOrder` and `ItemGroup` are properties of all lists, and one that cannot use them throws an `InvalidOperationException` when it shows its items.

For a few choices that are always the same, some `CheckBox` in a `VStack` are simpler.

## Groups

```csharp
new ListView<Service, string>(services, static s => s.Name, CreateRow)
    .GroupBy(static s => s.Machine)
```

Items with the same name of a group come together under a header. The header of the first group in view stays at the top, until the next one pushes it away. One that is more than half as high as the list scrolls with its rows instead, so that it never hides them.

- **The groups are in the order of their names**, in the language of the app. `GroupOrder` puts them in another one. `Order` counts within a group.
- **An item that changes goes to its new group** when the app writes it again, as with the filter.
- **`GroupHeader`** makes another header than the name and the number of the items. It gets a `ListGroup` that changes, as a row gets its item: read it in functions. A button in a header can be used.
- **A header is a row, and no item.** The keys go past it, and it cannot be selected. `CurrentIndex`, `IndexOf`, `GoTo` and `ScrollTo` count it. `RowCount` is the number of rows, and `ItemCount` the one of the items.
- **`GroupHeaderKind`** says what a header looks like. By default it is a band that stays at the top. `Plain` is only the text, which scrolls with its items and is quieter between pictures. `Line` is a line, for a list with no room for names.
- With `RowHeight` the headers have the same height as the rows, but not in a [`TileView`](#tiles). `GroupHeaderHeight` gives them their own, such as for rows with a picture. With both the length of the list is known before anybody has seen its end.

## Items that are not here

```csharp
var customers = new PagedItems<Customer>(() =>
{
    var term = search.Term;                     // Runs again when it changes
    return (request, token) => server.FindAsync(term, request.Start, request.Count, token);
});

new ListView<Customer, int>(customers, static c => c.Id, CreateRow);
```

`PagedItems<T>` is for very many items of a server or a database. The function gets a `PageRequest` and gives back a `Page<T>`: the items, and how many there are at all. The list asks for a page when somebody looks at it, and shows an empty row for each item until then.

- **The function filters and sorts**, because the list does not have all items. So `Filter`, `Order` and `GroupBy` cannot be used with it. When something that it reads has changed, it is another question.
- **After another question** the list shows the former items until the new ones for the same place are there. What still comes for the former question is thrown away. `Reload()` asks the same question again.
- **`Count`, `IsLoading` and `Error`** tell the app what goes on. A list without items shows by itself that it waits, or what went wrong with "Try again". What has failed is asked for again after `Retry()`, `Reload()` or another question, and not by itself.
- **At most three requests** run at once, and one that nobody needs any more is canceled. `PageSize` is 100, and `KeptPages` says how many pages stay after somebody has looked at them, 50 by default.
- **The current row and the selection** belong to the keys, as in each list. When the current item is not among those that are here after another question, there is no current one until its page comes.
- **A range** over items that are not here asks for all of them with one request, to know their keys. After ⌘A no key is needed, see `HasAll` below.
- **Letters and `IndexOf`** find only what is here.

## The row goes to another item

When a row is scrolled away, its visual gets the next item. This is what makes a scroll cheap, and it has one rule: **read the item in functions, and keep nothing about it in the visual.**

```csharp
// Right: the item knows it
new ListView<Service, string>(services, static s => s.Name, static s =>
    new CheckBox(new TextBlock(() => s.Value.Name)).IsOn(() => s.Value.IsOn).OnToggled(_ => Toggle(s.Value)));

// Wrong: the row has the name of its first item for ever
new ListView<Service, string>(services, static s => s.Name, static s => new CheckBox(s.Value.Name));
```

A row that somebody has used is an exception: with a field in which somebody writes, a button that is held or an open menu it stays with its item, also while it is scrolled away, and no other item gets it later. So nobody writes into the wrong row.

When the parts of a row depend on the item, such as a picture that only some have, use an `If` or a `ComputedVisual` in it.

## Heights

A row is as high as its content, and at least as high as the rows of all lists. The list measures only the rows that it shows, and takes the middle height for the others. So the thumb of the bar can move a little while somebody scrolls through a part that is new.

With `RowHeight` all rows have the same height. Then the bar is exact, and a content that is higher is cut off.

## Tiles

```csharp
new TileView<Photo, string>(photos, static p => p.Path, static p => new VStack(
    new Image { Height = 110, Fit = ImageFit.Cover }.Source(() => p.Value.Thumbnail),
    new TextBlock(() => p.Value.Name)))
{
    Name = "Photos",
    TileWidth = 160,
}
```

A `TileView` shows the items beside each other. All that this page says of a list is true for it too: the state of an item, the selection, filters, groups, items that are not here, and drags.

- **`TileWidth`** is the least width. As many tiles as there is room for stand in a line, and they grow until they fill it. `Spacing` is the room between them, and `TilePadding` the one inside of each.
- **All tiles have one height.** It is that of the highest one that the list has shown, or `RowHeight`. A header has the height that it wants, also with `RowHeight`, or `GroupHeaderHeight`.
- **Another width** keeps the first item in view where it is.

With `ItemShape` the tiles form a wall. Each picture keeps its own shape, and each line takes the height that fills the available width. On the Tiles page of Gallery, switch on **As a wall** to see how this works with [photos of different shapes](../samples/Pictures/readme.md).

```csharp
new TileView<Photo, string>(photos, static p => p.Path, static p => new Image { Fit = ImageFit.Cover }.Source(() => p.Value.Thumbnail))
{
    Name = "Photos",
    ItemShape = static p => (double)p.Width / p.Height,
    RowHeight = 160,             // About as high as this
    TilePadding = default,       // The picture goes to the edges
    Spacing = 3,
}
```

The function is asked for all items after each change, so it only gives a number that the item knows. When the size of a picture is read later, write the item again. What is much longer than high, or higher than long, counts as 4 or 0.4.

## What the user does

| With | It does |
| :--- | :--- |
| Up, Down, Page Up, Page Down, Home, End | Go to a row. With `SelectionMode.One` this selects it |
| Left, Right | In a `TileView`, go to the tile before or after this one, also in another line. Up and Down go to the line above or below |
| Letters | Go to the next item whose `ItemText` begins with them |
| Space | Selects the row, and with Ctrl or ⌘ also takes it out again |
| Shift with a way or a click | Selects all from the last one to there |
| Ctrl or ⌘ with a click | Selects one more, or one less |
| Ctrl+A, ⌘A | Selects all, with `SelectionMode.Several` |
| A drag from an empty place | [Selects what the rectangle touches](#with-a-rectangle), with `SelectionMode.Several` |
| A click on an empty place | Selects nothing any more, with `SelectionMode.Several` |
| Enter, double click | Raises `Activated` |
| Ctrl+Enter, middle button | Raises `ActivatedApart`, for an app that opens the item in a new tab. The selection stays. With `SelectionMode.One` also Ctrl and a click |
| Alt with Up or Down, in a `TileView` with Left or Right | Moves the row, or the selected ones, with [`CanMoveItems`](drag-and-drop.md#the-rows-of-a-list). The pointer does it too |
| Tab | Goes to the controls in the current row, and then out of the list |
| The right button | Selects the row when it was not selected, so a `ContextMenu` is about the selection |

`ItemSelection` is a value of its own. The app reads it in functions and changes it, and two lists can share one. After ⌘A it has no list of keys, but `HasAll`, and `Keys` are those that are taken out again. So ask it with `Contains`. Its comparer says which keys are the same, also for the list: `new ItemSelection<string>(StringComparer.OrdinalIgnoreCase)`. An item that has left the list stays selected, because it can come back: an app that deletes something removes its key.

`GoTo(index)` moves the current row, and `ScrollTo(index, motion)` only shows an item.

### With a rectangle

With `SelectionMode.Several` the user draws a rectangle with the left button, and each item that it touches is selected at once. An app does nothing for it.

- **It begins at an empty place:** between two tiles, below the last row, on the header of a group. Where the rows [cannot be dragged](drag-and-drop.md#the-rows-of-a-list) it also begins on a row, because a list without room beside its rows has no other place. In a [`DataGrid`](grids.md#what-the-user-does) whose rows can be dragged, it begins where a cell shows nothing and the row is not selected yet.
- **Ctrl, ⌘ or Shift** keep what was selected before. When the rectangle begins on a row, what the press alone would have selected with Shift does not count any more.
- **Escape** goes back to what was selected before the press.
- **Near the upper and the lower edge the list scrolls,** and the wheel works too. The first corner stays with its item, also when others come and go.
- **Afterwards** the item at the pointer is the current one, and Shift goes on from the opposite corner.
- **[Items that are not here](#items-that-are-not-here)** are selected when they come. What is still missing when the button goes up is asked for with one request.
- **A finger scrolls** and draws nothing.

## For screen readers, tests and agents

The list says how many items it has, and each row which one it is: "3 of 100,000". An item without a row is reached with the action `GoToItem`, in a test:

```csharp
app.Find(Role.List, "Services").GoToItem(5000);
app.Find(Role.ListItem, "Service 5000").Select();
```

## What it costs

- **A scroll** allocates nothing, makes no row and shapes only the texts that are new. The rows come from the UI thread, and the scroll from the window thread. Somebody who drags the scroll bar can be faster than the app. The list then shows the last rows that it has until the next ones are there, and never an empty place. The thumb stays at the hand. `FramesWithoutRows` in the [statistics](diagnostics.md) counts these frames.
- **A change of one item** costs the same in each list. Only what looks at all items grows with their number: a list that gets all items again finds its rows by their keys, and letters that no item has are compared with each `ItemText`.

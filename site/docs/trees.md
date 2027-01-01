---
title: Trees
---

# Trees

A `TreeView` is a [list](lists.md) whose items can contain other items.

<!-- given:
void Open(Folder folder) { }
sealed class Entry(string name) { public string Name => name; public void MoveTo(string name) { } }
TreeView<Entry, string> files = new(new BindableList<Entry>(), static e => e.Name, static _ => TreeItems<Entry>.None);
sealed class Archive { public Task<Page<Box>> FindAsync(int parent, int start, int count, CancellationToken cancel) => Task.FromResult(new Page<Box>([.. Enumerable.Range(start, count).Select(static i => new Box(i, $"Box {i}", null))], 1_000_000)); }
Archive server = new();
TreeView<Box, int> archive = new(new BindableList<Box>(), static b => b.Id, static b => b.Content);
-->

```csharp
sealed class Folder(string name, params Folder[] children)
{
    public string Name => name;
    public BindableList<Folder> Children { get; } = [.. children];
}
```

```csharp
var folders = new BindableList<Folder>
{
    new("Projects", new Folder("Drawing"), new Folder("Engine")),
    new("Music"),
};
var tree = new TreeView<Folder, string>(folders, static f => f.Name, static f => f.Children)
{
    Name = "Folders",
    ItemText = static f => f.Name,
    ItemIcon = static _ => Icons.Folder,
}.OnActivated(e => Open(e.Value));
```

![A tree with Projects, which is open and has Drawing and Engine in it, and Music](../img/shots/trees-light.webp)

The third argument returns the children of an item, and the same list each time. If it returns `null`, the item cannot be opened. A function without children at all returns `TreeItems<T>.None`.

- **The key** must be different in the whole tree, not only among the children of one item. An ID is a good key. A path works while nobody renames or moves an item: a new name for a folder changes the path of everything inside.
- **The row** has an arrow, an icon and a text. It can show [much more](#what-a-row-shows).
- **Selection, filter and order** work as in a list. Filter and order apply to each level: an item that the filter hides goes with everything inside.

For a search field, set `FilterMode = TreeFilterMode.WithParents`. The tree then shows what the filter finds together with its parents, and opens them. When the filter is gone, the same items are open as before. It looks only at items that are loaded. `MarkedText` marks the letters that the user has typed in the names.

If your items have several values, such as a size and a date, use a [data grid whose rows open and close](grids.md#rows-that-open-and-close).

An open item costs memory only for its children, and nothing for their rows. So an item can have a million of them, and still opens at once.

## What a row shows

A side bar needs more than a name: a time, a number, a few buttons. Each of them is a property:

<!-- given:
static class Work { public static void Delete(IReadOnlyList<Job> jobs) { } }
BindableList<Job> jobs =
[
    new("Low Tide", Icons.Folder) { IsProject = true, Jobs = { new("Draw the curve", Icons.Edit) { Place = "Mara, tide-month", Time = "now" }, new("Harbors near me", Icons.Search) { Time = "2 h" }, new("Warn before a storm", Icons.Warning) { Place = "Jon, storm", Time = "3 days" } } },
    new("Chart Room", Icons.Folder) { IsProject = true },
];
TreeView<Job, string> sideBar = new(new BindableList<Job>(), static j => j.Name, static j => j.Jobs);
void Create(Job parent) { }
TreeView<Folder, string> picture = new(new BindableList<Folder>(), static f => f.Name, static f => f.Children);
-->

```csharp
sealed partial class Job(string name, IconData icon)
{
    public string Name => name;
    public IconData Icon => icon;
    public string? Place { get; init; }
    public string? Time { get; init; }
    public bool IsProject { get; init; }
    public BindableList<Job> Jobs { get; } = [];

    [Bindable]
    public partial bool IsStarred { get; set; }
}
```

```csharp
var sideBar = new TreeView<Job, string>(jobs, static j => j.Name, static j => j.Jobs)
{
    ItemText = static j => j.Name,
    ItemIcon = static j => j.Icon,
    ItemIconColor = static j => j.IsProject ? ThemeColor.Chart1 : ThemeColor.Inherited,
    ItemDetail = static j => j.Place,
    ItemEnd = static j => j.Time,
    ItemActions =
    [
        new("Star", Icons.Star, static j => j.IsStarred ^= true)
        {
            CheckedWhen = static j => j.IsStarred,
        },
        new("New job", Icons.Plus, Create) { ShownWhen = static j => j.IsProject },
    ],
    ItemMenu = new(items => new Menu(
        new MenuItem(items.Count == 1 ? "Delete" : $"Delete {items.Count} jobs",
            () => Work.Delete(items)))),
};
```

![Low Tide is open and has three jobs with a time at the edge. The pointer is over the first one, which has buttons for a star and a menu in the place of its time](../img/shots/trees-parts-light.webp)

- **`ItemDetail`** is a second line in smaller text. An item without one has a lower row.
- **`ItemEnd`** is at the edge of the row, in line on all levels. A long name is cut before it.
- **`ItemColor`** and **`ItemIconColor`** color the name and the icon. `ThemeColor.Inherited` is the usual color.
- **`ShowsLines`** draws a line along what is in each open item.
- **`ActivatesOnClick`** calls `Activated` with one click, as people expect from a side bar. Without it, they need a double click or <kbd>Enter</kbd>.

### Buttons and a menu

`ItemActions` are buttons that appear at the end of the row while the pointer is over it, or when the keys have gone to it. <kbd>Tab</kbd> goes to them. `CheckedWhen` turns a button into a switch, `ShownWhen` says which items have it, and a function that returns a `Task` turns it off while it runs.

`ItemMenu` adds a button with three dots. The same menu opens with the right mouse button, with the menu key, and with a finger that stays on the row. The actions are at its top, so you write them only once. They also open as a menu when you have no `ItemMenu`, and when a narrow row has no room for all buttons.

The function of `ItemMenu` gets all selected items when the row is one of them, and otherwise the item of the row. So one menu can offer "Rename" for one file, and "Delete 3 files" for several. An action is for one item, and is not in a menu for several. An action whose function returns a `Task` is off for its item until the task has ended.

The menu closes when one of its items goes.

Lists, tiles and selection lists have `ItemActions` and `ItemMenu` too.

### Your own visual for a part

When a text is not enough, create the visual for one part of the row. The other parts stay as they are:

| Property | Where the visual stands |
| :--- | :--- |
| `IconContent` | In the place of the icon |
| `ItemContent` | In the place of the name |
| `BadgeContent` | Behind the name. If there is no room for it, it is left out |
| `EndContent` | At the edge, in the place of `ItemEnd` |

Each function gets the item and its row. The row knows `IsHovered`, `IsSelected`, `IsCurrent`, `IsExpanded` and `Level`, and a function that reads them runs again when they change:

```csharp
sideBar.BadgeContent = static (job, row) => new Icon(Icons.Star)
    .Color(() => row.IsSelected ? ThemeColor.Inherited : ThemeColor.CautionInk)
    .IsVisible(() => job.Value.IsStarred);
```

Read `job.Value` only inside of such functions. When the user scrolls, the tree uses the same visual for another item, and the functions run again. A screen reader says the `ItemDetail` and the `ItemEnd` with the name. For a visual of your own, set its `Name`.

To change how all rows look, and not what is in them, [write a renderer](own-renderer.md) for `TreeRow`.

## Check boxes

With `Checks`, each item has a check box. Your items keep what is checked, so you decide what a check of a folder means. Mostly it counts for all that is in it:

```csharp
sealed partial class Feature(string name, params Feature[] parts)
{
    public string Name => name;
    public BindableList<Feature> Parts { get; } = [.. parts];

    [Bindable]
    public partial bool IsOn { get; set; }

    // null means that only some of them are on
    public bool? IsChosen => Parts.Count == 0 ? IsOn
        : Parts.All(static p => p.IsChosen == true) ? true
        : Parts.All(static p => p.IsChosen == false) ? false : null;

    public void Choose(bool isOn)
    {
        IsOn = isOn;
        foreach (var part in Parts)
        {
            part.Choose(isOn);
        }
    }
}
```

```csharp
var features = new BindableList<Feature>
{
    new("Editor", new("Spelling") { IsOn = true }, new("Snippets")),
    new("Terminal"),
};
var setup = new TreeView<Feature, string>(features, static f => f.Name, static f => f.Parts)
{
    Name = "Features",
    ItemText = static f => f.Name,
    Checks = new(static f => f.IsChosen, static (f, isOn) => f.Choose(isOn)),
};
```

![Editor has a line in its box, because only Spelling in it is checked. Snippets and Terminal are not](../img/shots/trees-checks-light.webp)

A press on the box checks the item and does not select it. <kbd>Space</kbd> checks the current item, or all selected ones, and <kbd>Ctrl+Space</kbd> selects. A press on a box with a line checks all. To leave out the box of some items, set `ShownWhen` of the `TreeChecks`.

## Let the user move items

```csharp
var layers = new BindableList<Folder>
{
    new("Boat", new Folder("Sail"), new Folder("Hull")),
    new("Water", new Folder("Front wave"), new Folder("Back wave")),
    new("Sky"),
};
var picture = new TreeView<Folder, string>(
    layers, static f => f.Name, static f => f.Children)
{
    Name = "Layers",
    ItemText = static f => f.Name,
    ShowsLines = true,
}.CanMoveItems();
```

![Somebody drags the boat. A line shows that it goes between the front wave and the back wave](../img/shots/trees-move-light.webp)

An item goes between two others or into one of them, with everything inside. A line shows the place and the level. If the user rests on a closed item, it opens. The same works with Cut and Paste, and <kbd>Alt</kbd> with an arrow key moves an item among the ones beside it.

The tree changes your `BindableList`, so the items have to be in one, and not in the order of an `ItemOrder`. To forbid some places, pass a function:

```csharp
picture.CanMoveItems(static (layer, place) => layer.Name != "Sky");
```

`DropInTree` takes other things at a place in the tree, such as files. You get the same `TreePlace`: the `Parent`, and the `Index` in its list.

## Load children when they are needed

A disk has too many folders to read them all at the start. A `LazyItems` reads the children when the user opens the item:

```csharp
sealed class DiskFolder(string path)
{
    public string Path => path;

    public LazyItems<DiskFolder> Children { get; } = new(cancel => Task.Run(
        () => (IReadOnlyList<DiskFolder>)
            [.. Directory.EnumerateDirectories(path).Select(static p => new DiskFolder(p))],
        cancel));
}
```

While it runs, the row shows a spinner, and the user can go on. If it fails, a row below shows the error with a button to try again. Your code has to do nothing for this.

## Load millions of children page by page

`LazyItems` reads all children of an item. When there are very many, or when they are on a server, return a `PagedItems` instead. The tree then loads only the pages that the user looks at, and forgets them later:

```csharp
sealed record Box(int Id, string Name, PagedItems<Box>? Content);
```

```csharp
var boxes = new BindableList<Box>
{
    new(1, "Archive", new PagedItems<Box>((request, cancel) =>
        server.FindAsync(parent: 1, request.Start, request.Count, cancel))),
};
var archive = new TreeView<Box, int>(boxes, static b => b.Id, static b => b.Content)
{
    Name = "Archive",
    ItemText = static b => b.Name,
    RowHeight = 28,
};
```

![Archive is open. Its boxes up to Box 3 are there, and gray bars stand for those that are still on their way](../img/shots/tree-pages-light.webp)

Set a `RowHeight`. The tree then knows how long it is without the rows that are not loaded.

Each item can use another kind: a list for some folders, pages for a large one. The items of the first level can come in pages too.

| Where the children are | Use |
| :--- | :--- |
| In memory, up to some 100,000 in an item | `BindableList<T>` |
| On a disk or a server, up to some 10,000 in an item | `LazyItems<T>` |
| More than that, or when a server sorts and filters | `PagedItems<T>` |

Not all items are here then, and this changes a few things:

- **The server sorts and filters.** `ItemFilter` and `ItemOrder` leave children that come in pages as they are. See [large lists](many-items.md#the-server-sorts-and-filters).
- **Select all** means all items of the tree, also those that nobody has seen. `Selection.HasAll` is true, and the server has to know what that means.
- **Typing a name** finds only what is loaded.
- **If the items change on the server**, call `Reload` of the `PagedItems`. What is open stays open.

## Open items from code

`Expanded` holds the keys of the open items. Save them, and the tree looks the same at the next start:

```csharp
var tree = new TreeView<Folder, string>(
    new BindableList<Folder> { new("Projects", new Folder("Drawing")) },
    static f => f.Name,
    static f => f.Children);
tree.Expanded.Add("Projects");
```

`ExpandTo(2)` opens the first two levels, as far as they are loaded. `Expanded.SetAll()` opens everything, also what comes later.

`RevealAsync` opens one item after the other until the one you want is visible. It also waits for items that have to be loaded. For children that come in pages, the tree cannot know on which page an item is. Pass its place to `RevealAtAsync`:

```csharp
await archive.RevealAtAsync(
[
    new TreeStep<int>(Key: 1, Place: null),
    new TreeStep<int>(Key: 812_345, Place: 812_344),
]);
```

Both take a `CancellationToken`, for a user who no longer wants to wait.

## Rename

```csharp
files.Rename = new TreeRename<Entry>(
    static entry => entry.Name,
    static (entry, name) => entry.MoveTo(name))
{
    Validate = static (_, name) => name.Contains('/') ? "A name has no /." : null,
};
```

<kbd>F2</kbd> now shows a field in the row. <kbd>Enter</kbd> keeps the new name, and <kbd>Esc</kbd> does not.

## Next step

For items with several values, use a [data grid](grids.md).

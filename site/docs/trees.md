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

- **The key** must be different in the whole tree, not only among the children of one item. A path is a good key.
- **The row** has an arrow, an icon and a text. For something else, pass a function that creates the visual, as in a list.
- **Selection, filter and order** work as in a list. Filter and order apply to each level: an item that the filter hides goes with everything inside.

For a search field, set `FilterMode = TreeFilterMode.WithParents`. The tree then shows what the filter finds together with its parents, and opens them. When the filter is gone, the same items are open as before. It looks only at items that are loaded.

If your items have several values, such as a size and a date, use a [data grid whose rows open and close](grids.md#rows-that-open-and-close).

An open item costs memory only for its children, and nothing for their rows. So an item can have a million of them, and still opens at once.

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

![Rows of a tree from Box 95 to Box 99, and gray bars for the boxes that are still on their way](../img/shots/tree-pages-light.webp)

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
await archive.RevealAtAsync([new(1), new(812_345, 812_345)]);
```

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

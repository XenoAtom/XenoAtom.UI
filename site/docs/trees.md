---
title: Trees
---

# Trees

A `TreeView` is a [list](lists.md) whose items can contain other items.

<!-- given:
void Open(Folder folder) { }
sealed class Entry(string name) { public string Name => name; public void MoveTo(string name) { } }
TreeView<Entry, string> files = new(new BindableList<Entry>(), static e => e.Name, static _ => (BindableList<Entry>?)null);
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

The third argument returns the children of an item. If it returns `null`, the item cannot be opened.

- **The key** must be different in the whole tree, not only among the children of one item. A path is a good key.
- **The row** has an arrow, an icon and a text. For something else, pass a function that creates the visual, as in a list.
- **Selection, filter and order** work as in a list. Filter and order apply to each level.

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

## Open items from code

`Expanded` holds the keys of the open items. Save them, and the tree looks the same at the next start:

```csharp
var tree = new TreeView<Folder, string>(
    new BindableList<Folder> { new("Projects", new Folder("Drawing")) },
    static f => f.Name,
    static f => f.Children);
tree.Expanded.Add("Projects");
```

`RevealAsync` opens one item after the other until the one you want is visible. It also waits for items that have to be loaded.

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

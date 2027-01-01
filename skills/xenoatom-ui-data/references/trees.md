# Trees

A `TreeView` is a list with a third function, which returns the children: the same `BindableList<T>`, `LazyItems<T>` or `PagedItems<T>` at each call, or `null` for an item that cannot be opened.

```csharp
sealed class Folder(string path, params Folder[] children)
{
    public string Path => path;
    public string Name => System.IO.Path.GetFileName(path);
    public BindableList<Folder> Children { get; } = [.. children];
}
```

```csharp
var tree = new TreeView<Folder, string>(folders, static f => f.Path, static f => f.Children)
{
    Name = "Folders",
    ItemText = static f => f.Name,
    ItemIcon = static _ => Icons.Folder,
};
tree.OnActivated(e => Open(e.Value));
tree.ExpandTo(1);
```

- The key is unique in the whole tree.
- Selection, `ItemActions`, `ItemMenu`, `Filter`, `Order`, `EmptyContent` are as in a list. Filter and order work in each level.
- For a search set `FilterMode = TreeFilterMode.WithParents`: it shows what is found with its parents, and opens them. `MarkedText` marks the letters.

## Parts of a row

`ItemText`, `ItemIcon`, `ItemDetail` (second line), `ItemEnd` (text at the edge), `ItemColor`, `ItemIconColor`, `ShowsLines`. A visual of your own for one part: `IconContent`, `ItemContent`, `BadgeContent`, `EndContent`, each `(State<T> item, TreeRow row) => Visual`. The row has `Level`, `IsExpanded`, `IsSelected`, `IsHovered`. A side bar: `ActivatesOnClick = true`.

## Load children when an item opens

```csharp
sealed class DiskFolder(string path)
{
    public string Path => path;
    public LazyItems<DiskFolder> Children { get; } = new(cancel => Task.Run(
        () => (IReadOnlyList<DiskFolder>)[.. Directory.EnumerateDirectories(path).Select(static p => new DiskFolder(p))], cancel));
}
```

Spinner, error and "try again" are there. `ReloadAsync()` reads again. Up to some 10,000 children in an item. For more, or a server that sorts: a `PagedItems<T>` as children, and a `RowHeight`, see [paging](paging.md).

## Open, find, rename, check, move

```csharp
tree.Expanded.Add("/projects");                          // keys. Save them for the next start
await tree.RevealAsync(["/projects", "/projects/ui"]);   // opens, loads and goes to the last one
tree.Rename = new TreeRename<Folder>(static f => f.Name, static (f, name) => Rename(f, name))      // F2
{
    Validate = static (_, name) => name.Contains('/') ? "A name has no /." : null,
};
tree.CanMoveItems(static (folder, place) => place.Parent != folder);     // changes the BindableLists
```

Check boxes: your items keep the state, and decide what a check of a parent means.

```csharp
new TreeView<Feature, string>(features, static f => f.Name, static f => f.Parts)
{
    ItemText = static f => f.Name,
    Checks = new(static f => f.IsOn, static (f, isOn) => f.Choose(isOn)),      // null: only some of its parts
};
```

Something dropped on an item, such as a mail on a folder: `DropOnItems<Mail>(over, drop)`, see `xenoatom-ui`, drag and drop. Files dropped between items: `DropInTree<FileList>(over, drop)`, with a `TreePlace` that has the `Parent` and the `Index`.

Items with several values: a [data-grid](data-grid.md) whose rows open. More: <https://xenoatom.github.io/ui/docs/trees.md>

Whole code, in the folder of this skill: `samples/TreeSample.cs`, `samples/TreeChecksSample.cs`.

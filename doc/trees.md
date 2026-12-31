# Trees

<!-- given:
void Open(Folder folder) { }
sealed class Entry { public string Name => ""; public void MoveTo(string name) { } }
TreeView<Entry, string> tree = null!;
TestApplication app = null!;
-->

```csharp
var disk = new BindableList<Folder>(Folder.ReadDrives());

new TreeView<Folder, string>(disk, static f => f.Path, static f => f.Children)
{
    Name = "Folders",
    ItemText = static f => f.Name,              // The text of a row, and for somebody who types the first letters
    ItemIcon = static _ => Icons.Folder,
}.OnActivated(e => Open(e.Value));              // A double click or Enter
```

A `TreeView` is a [list](lists.md) whose items can have others in them. The keys, the selection, `ItemFilter`, `ItemOrder`, `RowHeight`, `EmptyContent` and the rule about rows that go to another item are the same, so read about them there. This page is about what is new.

- **What is in an item** is a `BindableList<T>`, or a `LazyItems<T>` that is read when somebody opens the item. The tree follows both. For `null` the item has no arrow and cannot be opened.
- **A key** belongs to one item of the whole tree, such as a path. So open items stay open, and selected ones selected, while the items change.
- **`Expanded`** has the keys of the open items. The app can read it, change it, and keep it for the next start. `Expanded.SetAll()` opens all, also those that come later.
- **A filter and an order** count for each level alone. An item that the filter takes out goes with all that is in it. A tree has no groups.
- **Another visual for each item** is the last parameter, as in a `ListView`: `static f => new TextBlock(() => f.Value.Name)`. The arrow and the icon stand before it.

## Items that are read later

```csharp
sealed class Folder(string path)
{
    public string Path => path;

    public string Name => System.IO.Path.GetFileName(path) is { Length: > 0 } name ? name : path;

    public LazyItems<Folder> Children { get; } = new(token => Task.Run(() => Read(path, token), token));

    public static Folder[] ReadDrives() => [.. Environment.GetLogicalDrives().Select(static drive => new Folder(drive))];

    private static IReadOnlyList<Folder> Read(string path, CancellationToken token)
    {
        var folders = new List<Folder>();
        foreach (var folder in Directory.EnumerateDirectories(path))
        {
            token.ThrowIfCancellationRequested();
            folders.Add(new Folder(folder));
        }

        return folders;
    }
}
```

- **The function begins on the UI thread.** What takes time belongs into a `Task.Run`. The items can come from any thread.
- **While it runs**, the arrow becomes a spinner after a moment, and the tree can be used. Somebody who closes the item cancels the token, unless another tree still shows the same items.
- **An error** gets a row of its own with its message and "Try again". Enter or Space on this row does it too, and so does opening the item once more.
- **`ReloadAsync()`** reads the items again. Those that are here stay until the new ones come. After that `Items` can be changed as any list, such as after a message that a file has gone.
- **`RevealAsync(path)`** opens one item after the other and goes to the last one. It waits for what has to be read, and gives back whether the item was found. It ends without a change when somebody goes to another item meanwhile, or when the tree leaves its window. This is the way from the path of a [breadcrumb](around.md#breadcrumb).

## Another name

```csharp
tree.Rename = new TreeRename<Entry>(static e => e.Name, (e, name) => e.MoveTo(name))
{
    Check = static (e, name) => name.Contains('/') ? "A name has no /." : null,
    GetSelected = static (_, name) => Path.GetFileNameWithoutExtension(name).Length,
};
```

F2 or `BeginRename()` puts a field into the row. When it is there already, `BeginRename()` changes nothing. Enter, Tab or a press outside keeps the name, and Escape does not. With a name that `Check` refuses, Enter stays in the field, and a press outside gives it up. When the item has another key after this, what was open or selected stays so.

## What the user does

These come in addition to the keys of a [list](lists.md#what-the-user-does). Where the text goes from right to left, Left and Right are the other way around.

| With | It does |
| :--- | :--- |
| A press on the arrow | Opens or closes the item, and selects nothing |
| Double click | Opens or closes the item, and raises `Activated` |
| Right | Opens the item, or goes to the first one in it |
| Left | Closes the item, or goes to the one around it |
| Alt with Right or Left | Opens or closes the item and all in it that is here |
| `+`, `-` and `*` of the number pad | Opens it, closes it, and opens all in it |
| F2 | Writes another name, with `Rename` |

An item that closes while the current one is in it becomes the current one. What is hidden is not selected any more, also when the app closes the item, so Delete never takes away what nobody sees. For the same reason Ctrl+A selects the rows that are there, and `HasAll` stays `false`.

`DragItems` and `DropOnItems` are for [drag and drop](drag-and-drop.md). A closed item opens when somebody rests above it with something.

## For screen readers and tests

Each row is a `TreeItem` with its level, its place among those beside it, and whether it is open: "Drawing, 2 of 2, level 2 (Collapsed)".

```csharp
app.Find(Role.TreeItem, "Projects").Expand();
app.Find(Role.TreeItem, "Drawing").Select();
```

## What it costs

A tree with 100,000 rows on 50 levels scrolls as fast as a list, and a change deep inside moves only the rows behind it, see [development](development.md#benchmarks). To open an item costs as much as the rows that come. In a deep tree the levels are nearer to each other, so that half of the width stays for the names.

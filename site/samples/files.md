---
title: "Files"
layout: sample
---
## What to try

- Open *Pictures*, and switch between tiles, the wall and the list.
- Select some files, give them another name, and take it back with <kbd>Ctrl</kbd>+<kbd>Z</kbd>.
- Drag files to another folder, or show two folders side by side.
- Leave `--practice` out to see the files of your computer.

`--practice` plays a disk in memory. Nothing that you do there reaches your files.

## A tree that loads when it opens

The tree at the side asks for the folders inside a folder when somebody opens it. The list `Children` reads the disk, and says how far it is:

<!-- file: samples/Files/Files.Views/Views/FolderTree.cs -->
```csharp
Tree = new TreeView<Folder, long>(
    session.Places, static folder => folder.Id, static folder => folder.Children)
{
    Name = "Folders",
    ItemText = static folder => VisibleText.Of(folder.Name),
    IconContent = (item, _) => Drawing.ForFolder(
        context, () => item.Value, 16, () => getPane().Current == item.Value),
    ItemActions = [new("Open in a new tab", Icons.Plus, folder => open(folder, true))],
```

`VisibleText.Of` shows the invisible characters of a name, so a file cannot hide its real ending.

## The window never waits for the disk

A disk in the network can take minutes to answer. Each call gets a thread of its own, and the result comes back to the thread of the window:

<!-- file: samples/Files/Files.Views/Model/DiskThread.cs -->
```csharp
public static Task<T> Run<T>(Func<T> read) => Task.Factory.StartNew(
    read,
    CancellationToken.None,
    TaskCreationOptions.LongRunning | TaskCreationOptions.DenyChildAttach,
    TaskScheduler.Default);
```

## One type for three lists

Tiles, wall and list show the same items, and all of them are an `ItemsView`. The rest of the app works with that type, and does not ask which one is there:

<!-- file: samples/Files/Files.Views/Views/FilesList.cs -->
```csharp
private ItemsView<FileEntry, long> Get(FilesView view) => view switch
{
    FilesView.Tiles => Tiles,
    FilesView.Wall => Wall,
    _ => Grid,
};
```

## Read more

- [Trees](../docs/trees.md) and [lists](../docs/lists.md)
- [Long work](../docs/long-work.md) without a window that stands still
- [Drag and drop](../docs/drag-and-drop.md)

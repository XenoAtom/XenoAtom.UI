---
title: Drag and drop
---

# Drag and drop

One visual says what can be dragged, and another says what it takes.

<!-- given:
sealed class Note(string name) { public string Name => name; public bool IsLocked => false; }
Note note = new("Buy milk");
BindableList<Note> notes = [new("Buy milk"), new("Call Ada")], done = [];
void Open(FileList files) { }
void Add(FileList files) { }
Window window = null!;
-->

```csharp
var card = new Plate(new TextBlock(note.Name))
    .Drag(() => new DragData(note) { Text = note.Name });

var basket = new Plate(new TextBlock(() => $"{done.Count} done"))
    .Drop((DropEvent e, Note note) => done.Add(note));
```

![A card in the hand of the user, and the plate below it with an edge around it](../img/shots/drag-and-drop-light.webp)

The type connects the two: the basket takes a `Note`, so only a `Note` can be dropped there. While the user drags, every visual that takes it gets a dashed edge.

`Text` is what the small card beside the pointer says. Without it, a type of your own only gets a small sign. A `Picture` shows a visual instead.

The framework moves nothing by itself. Your function decides what the drop means.

## Files from other apps

```csharp
window.Drop((DropEvent e, FileList files) => Open(files));
```

A `FileList` or a `string` can also come from another app, such as the Finder or the Explorer.

To make the place visible, use a `DropZone`. It also has a button that opens the file dialog, for everyone who does not drag:

```csharp
new DropZone("Drop pictures here") { Hint = "JPG or PNG", Icon = Icons.Image }
    .TakeFiles(files => Add(files), new FileDialogFilter("Pictures", ["jpg", "png"]))
```

![A dashed area with an icon, a title, and a button to choose files](../img/shots/drag-and-drop-zone-light.webp)

If your function returns a `Task`, the zone shows a progress bar until it ends.

## Say no

```csharp
var basket = new Plate(new TextBlock("Trash")).Drop(
    over: (DropEvent e, Note? note) =>
    {
        if (note is { IsLocked: true })
        {
            e.Refuse("This note is locked");
        }
    },
    drop: (DropEvent e, Note note) => notes.Remove(note));
```

`over` runs while the user moves over the visual, and the reason appears at the pointer. Something from another app can be `null` here, because some systems only say at the drop what it is.

## Reorder a list

```csharp
var list = new ListView<Note, string>(notes, static note => note.Name)
{
    ItemText = static note => note.Name,
}.CanMoveItems();
```

The rows make room while the user drags, and the list changes your `BindableList` at the drop. With the keyboard, <kbd>Alt</kbd> and an arrow key move the row.

A tree has `CanMoveItems` too. Its items also go [into each other](trees.md#let-the-user-move-items).

`DragItems` lets the user drag rows to somewhere else, and `DropBetweenItems` takes something at a place in the list.

## Cut, copy and paste come with it

The keyboard does the same: <kbd>Ctrl</kbd>+<kbd>C</kbd> takes what `Drag` returns, and <kbd>Ctrl</kbd>+<kbd>V</kbd> gives it to `Drop`. This works where the focus is, such as in a list or on a button. The plates of the first example cannot have the focus, so add a [command](commands.md) or a button there.

## Where it works

| From | To | Works on |
| :--- | :--- | :--- |
| Your window | The same window | Every system |
| Your window | Another window of your app | macOS, Windows, Linux with X11 |
| Another app | Your app | Every system, as a copy |
| Your app | Another app | macOS and Windows |

## Next step

Files also come from a dialog or from the clipboard: [Files and clipboard](files.md).

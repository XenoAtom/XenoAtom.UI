# Drag and drop, cut and paste

One visual says what can be dragged, another what it takes. The type connects them.

```csharp
var card = new Plate(new TextBlock(note.Name)).Drag(() => new DragData(note) { Text = note.Name });
var basket = new Plate(new TextBlock("Trash")).Drop((DropEvent e, Note dropped) => notes.Remove(dropped));
```

- The data is a class. `Text` is on the card at the pointer, and `Picture` is a visual for it.
- The framework moves nothing: your function does. `e.Effect` says whether it is a copy or a move, `e.Position` where.
- All visuals that take the data get a dashed edge during a drag.
- Say no while the pointer is over it:

```csharp
basket.Drop(
    over: (DropEvent e, Note? note) =>
    {
        if (note is { IsLocked: true })
        {
            e.Refuse("This note is locked");
        }
    },
    drop: (DropEvent e, Note note) => notes.Remove(note));
```

`note` can be `null` in `over` when it comes from another app.

## Files and text from other apps

```csharp
window.Drop((DropEvent e, FileList files) => Open(files));
new DropZone("Drop pictures here") { Hint = "JPG or PNG", Icon = Icons.Image }
    .TakeFiles(files => Add(files), new FileDialogFilter("Pictures", ["jpg", "png"]));
```

`FileList` and `string` come from outside. A `DropZone` also has a button for the file dialog. When its function returns a `Task`, it shows progress. To drag files out, put a `FileList` into the `DragData` (macOS, Windows).

## Lists

```csharp
new ListView<Note, string>(notes, static note => note.Name) { ItemText = static note => note.Name }.CanMoveItems();
```

`CanMoveItems` reorders the `BindableList`, with the pointer or Alt and an arrow. `TreeView` has it too. `DropBetweenItems` takes something at a place. From a list onto the items of another list or a tree:

```csharp
list.DragItems(static dragged => new DragData(new DraggedNotes(dragged)) { Text = $"{dragged.Count} notes" });
tree.DropOnItems<DraggedNotes>(
    over: static (e, folder, dragged) => { if (folder.IsLocked) { e.Refuse("This folder is locked"); } },
    drop: (e, folder, dragged) => Move(dragged.Notes, folder));

sealed record DraggedNotes(IReadOnlyList<Note> Notes);
```

## Keys

Ctrl+C takes what `Drag` gives, and Ctrl+V gives it to `Drop`, where the focus is. A plate has no focus: offer a command or button there as well. Everything that can be dragged needs a way with the keyboard.

Between two windows of the app: macOS, Windows, X11. More: <https://xenoatom.github.io/ui/docs/drag-and-drop.md>

Whole code, in the folder of this skill: `samples/DragDropSample.cs`, `samples/DropZoneSample.cs`.

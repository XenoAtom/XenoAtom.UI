# Drag and drop

The user takes something with the pointer and drops it on something else: a row on a list, a file of another app on a window.

```csharp
row.Drag(() => new DragData(task));
list.Drop((DropEvent e, Task task) => Move(task, list));
window.Drop((DropEvent e, FileList files) => Open(files));
```

The type in the function says what the visual takes. It is a type of the app, or a `FileList` or a `string`, which also come from other apps. A visual can take several types, with one `Drop` for each.

## What is dragged

The function of `Drag` runs when a drag begins. It returns `null` when there is nothing to drag now.

```csharp
row.Drag(() => new DragData(task, task.Name)         // two contents that say the same: a list takes the task, a field its name
{
    Allowed = DropEffect.Copy | DropEffect.Move,     // this is the default. What else a target asks for is not done
    Text = task.Name,                                // beside the pointer. Or a visual: Picture = …
    Ended = effect => …,                             // DropEffect.None when nobody has taken it
});
```

- **A drag begins** when the pointer has moved 4 units with the left button down. The visual gets no click then. A finger rests first, because otherwise it scrolls. When it goes up again without a move, it opens the context menu.
- **A visual in it that uses the pointer keeps it:** a slider, a field, or a text that can be selected.

## Where it drops

```csharp
list.Drop(
    over: (DropEvent e, Task? task) =>
    {
        e.Effect = task?.List == list ? DropEffect.None : e.Effect;
        e.Mark = GetLineBetweenRows(e.Position);
    },
    drop: (DropEvent e, Task task) => list.Insert(GetIndex(e.Position), task));
```

- **`over` runs for each move.** It should be quick, and changes nothing but the event.
- **`Effect`** is what the user wants: a move in the app, a copy from outside, or what the [keys](#keys) say. `None` refuses, and then the visual around this one is asked. The innermost visual that takes it gets the drop. A `drop` that has failed sets `None`, and `Ended` hears that.
- **`Mark`** is the part with a line around it, by default the whole visual. A part without a height is a single line, such as the one between two rows.
- **What comes from another app is `null` in `over`** while the system does not tell what it is. With SDL this is always so. `IsFromOutside` says where it comes from.
- **The framework moves nothing.** `drop` is the answer of the user, and the app does the rest.

While something is dragged, what is near the edge of a `ScrollViewer` or a list scrolls, the closer the faster. A tab opens after 0.7 seconds below the pointer, and so does what is closed.

## The rows of a list

```csharp
new ListView<Task, int>(tasks, …)
    .CanMoveItems()                                            // to another place in this list
    .DragItems(items => new DragData(new TaskSet(items)))      // to something else
    .DropBetweenItems((DropEvent e, int index, TaskSet set) => Insert(index, set))
    .DropOnItems((e, task, files) => e.Effect = task.IsOpen ? e.Effect : DropEffect.None, (DropEvent e, Task task, FileList files) => task.Attach(files));
```

A [`DataGrid`](grids.md) has the same methods.

- **What is dragged** is the row that was pressed, or all selected rows when it is one of them. So a press on one of several selected rows selects it alone only when the button goes up. The function gets the items in the order of the list.
- **`CanMoveItems`** moves them in the `BindableList` of the app, and `Ended` hears `None`, because nobody else has taken them. With the keyboard it is Alt and an arrow: it moves the current row, or all selected ones when it is one of them. Rows that are apart come together.
- **On a row or between two:** with both, the upper and the lower quarter of a row are for the place between two. What no row takes goes to the `Drop` of the list.
- **A list that filters, sorts or groups** has no place between two rows that says something, so there nothing moves and nothing drops between them. The same goes for items that are loaded later. While a selected item is not loaded, no drag begins.

## Keys

| | Windows, Linux | macOS |
| :--- | :--- | :--- |
| Copy | Ctrl | Option |
| Move | Shift | Command |
| Link | Ctrl+Shift | Option+Command |
| Cancel | Escape | Escape |

The other mouse button cancels too. A drag needs a pointer, so give the user the same with the keyboard, such as a command for Cut and Paste. Only the rows of a list have keys already.

## Other windows and other apps

| From | To | |
| :--- | :--- | :--- |
| A visual | Another window of the app | On macOS, Windows and X11. A window of another app that lies above takes nothing. With Wayland no app knows where its windows are, so there a drag stays in its window |
| Another app | A visual | Files and texts, always as a copy |
| A visual | Another app | Not yet |

- The system offers the windows of an app only when something in one of them takes a drop. SDL then offers all of them, and shows the sign for a copy also where nothing takes it.
- SDL leaves out the empty lines of a text.

## In a test

```csharp
app.Find(Role.ListItem, "Report").DragTo(app.Find(Role.List, "Done"));   // also in another window

app.System.Drag.MoveTo(app.Find(Role.List, "Files"));                    // from another app
app.System.Drag.Drop("/tmp/a.txt", "/tmp/b.txt");
```

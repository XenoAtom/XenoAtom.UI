# Drag and drop

<!-- given:
sealed class Item { public string Name => ""; public int Id => 0; public bool IsOpen => true; public ItemList? List => null; public void Attach(FileList files) { } }
sealed class ItemList : Component { public void Insert(int index, Item item) { } protected override Visual Build() => new VStack(); }
sealed record ItemSet(IReadOnlyList<Item> Items);
Visual row = null!;
ItemList list = null!;
Item item = null!;
BindableList<Item> items = null!;
Window window = null!;
TestApplication app = null!;
void Move(Item item, ItemList list) { }
void Open(FileList files) { }
void Insert(int index, ItemSet set) { }
int GetIndex(PointF64 position) => 0;
Visual CreateRow(State<Item> item) => new TextBlock(() => item.Value.Name);
void Log(string text) { }
void Add(FileList files) { }
Task SendAsync(FileGrant file) => Task.CompletedTask;
BindableList<FileGrant> sent = null!;
Visual pictures = null!;
Visual content = null!;
RectF64 GetLineBetweenRows(PointF64 position) => default;
-->

The user takes something with the pointer and drops it on something else: a row on a list, a file of another app on a window.

```csharp
row.Drag(() => new DragData(item));
list.Drop((DropEvent e, Item item) => Move(item, list));
window.Drop((DropEvent e, FileList files) => Open(files));
```

The type in the function says what the visual takes. It is a class of the app, or a `FileList` or a `string`, which also come from other apps. A visual can take several types, with one `Drop` for each.

## What the person sees

All of this is there without code of the app:

| When | What |
| :--- | :--- |
| A drag begins | What is dragged is in the hand, and its place is faded. Each visual that would take it has a dashed edge |
| Over a visual that takes it | A full edge around the visual, and a weak tint behind its content |
| Between two rows or tiles | They make room, and a slot shows where it lands |
| Over one that refuses it | Long dashes in the color of a fault, a sign at the picture, and the [reason](#where-it-drops) |
| After the drop | The picture goes to its new place, which is marked for a moment |
| After Escape, or a drop on nothing | The picture goes back |

- **No mark says something with its color alone,** and all of them are there in high contrast.
- **The ways take the time of [`Motions.Room`](motion.md).** Without motion, each thing is at its place at once.
- **A screen reader says the result,** such as "Moved to place 3" or "2 added", also after a paste and after Alt with an arrow.
- **Another look** comes from the skin: `GetDropLook` returns a `DropLook`, which draws the edges, the tints and the slot of all visuals. See [Looks](looks.md).

## A place for files

A `DropZone` says what somebody can drop, and what happens with it. Its button opens the dialog of the system, for a person who does not drag.

```csharp
new DropZone("Drop pictures here") { Hint = "JPG or PNG", Icon = Icons.Image }
    .TakeFiles(files => Add(files), new FileDialogFilter("Pictures", ["jpg", "png"]));
```

- **Filters** leave out the files that do not fit. When none fits, the zone refuses them and says "Only Pictures".
- **It asks for a copy of files,** because the source of a move would remove them. When a source allows only a move, the zone takes all files or none, and only with a function that is not `async`.
- **Something of the app** comes with `Take<TData>(take)`. A second function says why something does not fit, or returns `null`: `Take<Item>(Add, item => item.IsOpen ? null : "It is closed")`. A zone can take several types, and files too.
- **Paste** works as for each other target, while the focus is on the button or in the content.

**With something in it,** a zone shows its `Content`, and its own words are in one line below. A new item in a list there is where the picture goes. What somebody drags out of a list there is in the zone already, so the zone does not take it again.

```csharp
var zone = new DropZone("Drop files to send them") { Content = pictures };
zone.ShowsContent(() => sent.Count > 0);
zone.TakeFiles(async files =>
{
    for (var i = 0; i < files.Count; i++)
    {
        zone.Progress = (double)i / files.Count;     // without it, the bar only says that something happens
        await SendAsync(files[i]);
        sent.Add(files[i]);
    }
});
```

While the `Task` runs, the zone shows a bar, and what is dropped meanwhile belongs to the same work. Then it says "2 added" for a moment. The message of an exception stays until the next drop.

**A whole window** can be one. With `IsOverlay` the content fills the zone, and the words lie over it only while something is dragged there:

```csharp
new DropZone("Let go to open them") { IsOverlay = true, Content = content }.TakeFiles(files => Open(files));
```

The message of an exception goes away there after a few seconds, so that the content can be used again.

## What is dragged

The function of `Drag` runs when a drag begins. It returns `null` when there is nothing to drag now.

```csharp
row.Drag(() => new DragData(item, item.Name)         // two contents that say the same: a list takes the item, a field its name
{
    Allowed = DropEffect.Copy | DropEffect.Move,     // this is the default. What else a target asks for is not done
    Text = item.Name,                                // in the hand. Or a visual, with Picture. Without both, a row of a list shows itself, and an object a sign
    Ended = effect => Log($"Dropped: {effect}"),     // DropEffect.None when nobody has taken it
});
```

- **A drag begins** when the pointer has moved 4 units with the left button down. The visual gets no click then. A finger rests first, because otherwise it scrolls. When it goes up again without a move, it opens the context menu.
- **A visual in it that uses the pointer keeps it:** a slider, a field, or a text that can be selected.

## Where it drops

```csharp
list.Drop(
    over: (DropEvent e, Item? item) =>
    {
        e.Effect = item?.List == list ? DropEffect.None : e.Effect;
        e.Mark = GetLineBetweenRows(e.Position);
    },
    drop: (DropEvent e, Item item) => list.Insert(GetIndex(e.Position), item));
```

- **`over` runs for each move.** It should be quick, and changes nothing but the event.
- **`Effect`** is what the user wants: a move in the app, a copy from outside, or what the [keys](#keys) say. `None` refuses, and then the visual around this one is asked. The innermost visual that takes it gets the drop. A `drop` that has failed sets `None`, and `Ended` hears that.
- **`e.Refuse("The folder is full")`** refuses with a reason, which the person sees beside the pointer. Then no other handler of the visual is asked, so a document does not come as its text.
- **A window is the last one that is asked,** also a window in a `WindowArea`. The person sees another window there, so what is around the area does not get the drop. One behind a dialog takes nothing.
- **`Mark`** is the part with an edge around it, by default the whole visual. A part without a height or a width is a line, for a place between two things. The rows of a list [make room](#the-rows-of-a-list) by themselves.
- **What comes from another app is `null` in `over`** while the system does not tell what it is. With SDL this is always so. `IsFromOutside` says where it comes from.
- **The framework moves nothing.** `drop` is the answer of the user, and the app does the rest.

While something is dragged, what is near the edge of a `ScrollViewer` or a list scrolls, the closer the faster. A tab opens after 0.7 seconds below the pointer, and so does what is closed.

## The rows of a list

```csharp
new ListView<Item, int>(items, static item => item.Id, CreateRow)
    .CanMoveItems()                                            // to another place in this list
    .DragItems(items => new DragData(new ItemSet(items)))      // to something else
    .DropBetweenItems((DropEvent e, int index, ItemSet set) => Insert(index, set))
    .DropOnItems((e, item, files) => e.Effect = item.IsOpen ? e.Effect : DropEffect.None, (DropEvent e, Item item, FileList files) => item.Attach(files));
```

A [`DataGrid`](grids.md) and a [`TileView`](lists.md#tiles) have the same methods.

- **What is dragged** is the row that was pressed, or all selected rows when it is one of them. So a press on one of several selected rows selects it alone only when the button goes up. The function gets the items in the order of the list. A drag that begins beside the items draws [a rectangle](lists.md#with-a-rectangle) that selects, and so does one from the free part of a row in a [`DataGrid`](grids.md#what-the-user-does).
- **`CanMoveItems`** moves them in the `BindableList` of the app, and `Ended` hears `None`, because nobody else has taken them. With the keyboard it is Alt and an arrow, for tiles the one to the left or the right: it moves the current row, or all selected ones when it is one of them. Rows that are apart come together.
- **On a row or between two:** with both, the upper and the lower quarter of a row are for the place between two. Of a tile it is the first and the last quarter of its width, and the room between two tiles. What no row takes goes to the `Drop` of the list.
- **They make room** for what lands between two of them. A list in which it can also land on a row shows a line instead, because the row to which somebody goes would run away. So does a `TileView` whose tiles have shapes of their own.
- **A list that filters, sorts or groups** has no place between two rows that says something, so there nothing moves and nothing drops between them. The same goes for items that are loaded later. While a selected item is not loaded, no drag begins.

## Keys

| | Windows, Linux | macOS |
| :--- | :--- | :--- |
| Copy | Ctrl | Option |
| Move | Shift | Command |
| Link | Ctrl+Shift | Option+Command |
| Cancel | Escape | Escape |

The other mouse button cancels too.

## Cut, Copy and Paste

A drag needs a pointer, so the same sources and targets take Cut, Copy and Paste: Ctrl+X, Ctrl+C and Ctrl+V (Command on macOS), and also Shift+Delete, Ctrl+Insert and Shift+Insert on Windows and Linux. A key goes to the focused visual and to those around it, after all keys of their own and all commands of the app: a field in a list keeps its own paste.

- **Cut and Copy** take what `Drag` gives, and for a list its selected rows, or the current row when none is selected. While a filter hides all that is selected, they do nothing. The clipboard of the system gets its text and its files for other apps. Rows without a text give the text of each row, one on each line. Cut needs `DropEffect.Move` in `Allowed`.
- **Paste** asks the targets as a drop does, and `IsPaste` of the event says so. The effect is `Move` for what was cut and `Copy` for a copy, and nothing else: a copy never moves anything, and a copy of what may only move goes only to other apps. Between rows it goes after the current row, or at the end. From another app it is files, or a text, and files that were cut there move.
- **`Ended`** hears of the paste of what was cut, once. A copy can be pasted again and again, and `Ended` hears nothing of it. What was cut and is not pasted ends with `None` when something else comes into the clipboard.
- **From a menu:** `list.CutToClipboard()`, `CopyToClipboard()` and `PasteFromClipboard()` do what the keys do.
- **The app keeps its data:** what was cut or copied stays in the app, and the clipboard has a mark of it. A paste after another app has put something there takes what that app has put.

## Other windows and other apps

| From | To | |
| :--- | :--- | :--- |
| A visual | Another window of the app | On macOS, Windows and X11. A window of another app that lies above takes nothing. With Wayland no app knows where its windows are, so there a drag stays in its window |
| Another app | A visual | Files and texts, always as a copy |
| A visual | Another app | The files with a path and the text of `DragData`, on macOS and Windows. When the pointer leaves all windows of the app, the system drags them on with its own picture, and `Ended` hears what the other app has done. Only the mouse does this: what a finger drags stays in the app. Back over a window of the app, it is again what the app drags. With Linux a drag stays in the app |

- The text goes out only when no file does. Otherwise the Finder would make a file of it beside the others, and some programs would take the text and leave the files.
- A file that the other app has moved itself, as the Explorer on one disk, is a `Move` for the source: it has gone from its place.

- The system offers the windows of an app only when something in one of them takes a drop. SDL then offers all of them, and shows the sign for a copy also where nothing takes it.
- SDL leaves out the empty lines of a text.
- A popup that a press outside closes lies over its whole window, so what is dragged out of it finds no target there. Another window of the app takes it.

## In a test

```csharp
app.Find(Role.ListItem, "Report").DragTo(app.Find(Role.List, "Done"));   // also in another window

app.System.Drag.MoveTo(app.Find(Role.List, "Files"));                    // from another app
app.System.Drag.Drop("/tmp/a.txt", "/tmp/b.txt");

// to another app: after the pointer has left all windows, app.System.Drag.Out has what goes out
app.System.Drag.EndOut(DropEffect.Copy);                                 // what the other app does
```

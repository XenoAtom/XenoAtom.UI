# Docking

<!-- given:
sealed class FileTree : Component { protected override Visual Build() => new TextBlock("src"); }
sealed class SearchView : Component { protected override Visual Build() => new TextBlock("Search"); }
sealed class Editor(DockKey key) : Component { protected override Visual Build() => new TextBlock($"{key}"); }
DockView dock = null!;
DockLayout layout = null!;
DockPane output = null!;
LogDocument log = null!;
ExampleRun run = null!;
string? saved = null;
sealed class ExampleRun { public bool IsRunning { get; set; } public int FaultCount { get; set; } }
Task<bool> AskToSaveAsync(IReadOnlyList<DockPane> panes) => Task.FromResult(true);
void Track(string text) { }
-->

`DockView` shows documents with tools around them, as an IDE does. The user takes a pane by its tab, sees at once where everything will be, and lets go.

```csharp
var dock = new DockView(key => key.Name switch
{
    "files" => new DockPane("Files", () => new FileTree()) { Icon = Icons.Folder, Tint = ThemeColor.Signal },
    "search" => new DockPane("Search", () => new SearchView()) { Icon = Icons.Search },
    _ => new DockPane(Path.GetFileName(key.Name), () => new Editor(key)) { IsDocument = true },
})
{
    Layout = new DockLayout(new DockGroup("Program.cs", "readme.md")).WithTools(DockSide.Left, new DockGroup("files", "search"), 260),
};
```

- **The app says what a pane is,** once for each name in the layout. Its content is made when somebody sees it for the first time. From then on it is moved and never made again, so a text keeps its caret and a list its place.
- **The keyboard** goes to the control of a pane that had it last, and at first to the first one. A pane with buttons above its text sets `FocusTarget` to the text.
- **A document** is in the middle, and it is gone when it is closed. **A tool** is at one of the four sides, and keeps its place there when it is closed.
- **`null` is right** for a pane that is not there now, such as the tool of a plugin. The layout keeps its place. `dock.Refresh("todo")` asks again.

## The layout

`DockLayout` is a value. Each function gives a new one, and the old one stays as it is. So an app can keep one, compare two, or go back.

```csharp
var ide = new DockLayout(new DockGroup("Program.cs", "readme.md"))
    .WithTools(DockSide.Left, DockSplit.Column(new DockGroup("files", "search"), "outline"), 260)
    .WithTools(DockSide.Bottom, new DockGroup("problems", "output"), 200)
    .WithCorners(DockCorners.Bottom);

ide = ide.Move("outline", DockPlace.Edge(DockSide.Right));
ide = ide.Fold(DockSide.Left, true);
```

- **A place names another pane,** such as `DockPlace.Beside("Program.cs", DockSide.Right)`, `DockPlace.With("files")` or `DockPlace.Tools(DockSide.Left)`.
- **The sides have a length in units.** A wider window gives its room to the documents.
- **`DockCorners`** says which tools go through the corners. With `DockCorners.Bottom` those below lie under everything, otherwise only under the documents.
- **`IsPinned`** of a `DockItem` puts a tab before the others. **`IsPreview`** gives its tab to the next document that is only looked at. It stays when somebody clicks twice on the tab or writes in it.
- **The same document twice** has two keys with one name: `new DockKey("Program.cs", 1)`. With `HasSeveralViews` the user opens the second one from the menu.

## Show and close

```csharp
dock.Show("search");
dock.Show(new DockItem("Theme.cs") { IsPreview = true }, DockPlace.Documents);
dock.Show("Notes.cs", DockPlace.Beside("Program.cs", DockSide.Right), takesFocus: false);
```

`Show` finds a pane wherever it is and gives it the keyboard, or leaves that where it is with `takesFocus: false`. It unfolds a side, makes a group small that covers the others, and brings a minimized window back.

`ActivePane` had the keyboard last. It stays the same when the app shows another pane beside it with `takesFocus: false`, or moves it. `ActiveDocument` stays the same while a tool has it, so a menu or a status bar follows it:

```csharp
new TextBlock(() => dock.ActiveDocument?.Title ?? "Nothing is open")
```

Closing asks once, also for ten documents:

```csharp
dock.Closing += async e =>
{
    var changed = e.Panes.Where(pane => pane.IsChanged).ToList();
    e.IsCanceled = changed.Count > 0 && !await AskToSaveAsync(changed);
};
dock.Changed += change => Track($"{change.Kind} {change.Pane.Title}");
```

`CloseAsync` closes panes as the user does. To close without a question, change the layout.

## Windows of their own

```csharp
dock.Layout = dock.Layout.Move("output", DockPlace.Window(new SizeF64(700, 400)));
```

- **A tab that leaves the window** is a window at the pointer, and goes with the hand until the button is up. Over a window with panes it is a tab again. A pane that is alone in its window takes the window with it.
- **Such a window** has its tabs in the title, the look of the dock, and takes other panes as the main window does. It closes with its last pane. When the user closes it, its panes close, with the same question, and `Undo` brings them back. It stays open while it has a pane with `CanClose = false`.
- **Tools** stay in front of the main window. A window with a document is one beside it. What it has when it opens decides, and it stays like this until it opens the next time.
- **Keys** that nobody wants there go on to the dock and to its window, so all shortcuts work.
- **The layout** has the windows with their sizes. Where they are on the screen is remembered by the name of the dock, `dock.Name`. When the main window closes, the layout keeps them for the next start.
- **With Wayland** no window can go with the pointer. It opens at the drop, where the desktop puts it.

### Windows inside of the main one

```csharp
dock.CanHaveWindows = false;   // no windows of the system
dock.Layout = dock.Layout.Move("outline", DockPlace.Floating(RectF64.FromSize(300, 120, 400, 320)));
```

- **A pane floats** above the others in the same cases, when `CanHaveWindows` is `false` or the window system has one window only. The user drops it in the middle of a pane, and moves the window by the free part of its title. The row of tabs is where a pane joins a group.
- **`DockPlace.Floating`** puts a pane there from code, also beside windows of the system. The place counts from the corner of the panes, at the start of the text, and is a part of the layout.
- **An app that wants neither** refuses it: `dock.Accepts = (pane, next) => next.WindowOf(pane.Key) is null;`.

## The head of a pane, and the strips

```csharp
output = new DockPane("Output", () => new LogView(log)) { Tools = new SearchBox { Width = 180 } }
    .IsBusy(() => run.IsRunning)
    .Badge(() => run.FaultCount > 0 ? $"{run.FaultCount}" : null);
output.WantsAttention = true;
```

- **`Tools`** stand at the end of the row of tabs while the pane is open. `CreateMenuItems` adds lines to its menu.
- **A folded side** is a strip of icons. One click shows a tool above the content, and it goes when the keyboard leaves it, or with Esc. Its pin brings it back into the layout. With `Strips = DockStripMode.Always` each tool has an icon all the time. A drag shows them as they are after the drop, and a tool that is dropped on a strip goes to its side.
- **An icon** shows the `Badge`, the `Progress`, whether the tool is busy, and whether it wants attention.
- **`EmptyContent`** is in the middle while no document is open.

## Several layouts

```csharp
dock.AddLayout("Edit", layout);
dock.AddLayout("Debug", new DockLayout(new DockGroup()).WithTools(DockSide.Right, DockSplit.Column("variables", "calls"), 320));
dock.LoadLayouts(saved);

dock.ShowLayout("Debug");
saved = dock.SaveLayouts();
```

The tools go to their places in the other layout, and the documents stay open. Each layout remembers what the user has changed in it, and `ResetLayout` brings its first places back. `LoadLayouts` changes nothing and returns `false` when the text is broken or has no layout of the app, and a layout that the text does not have stays as it is. A tool that is new in this version of the app gets its place from the layout of `AddLayout`.

## What the user can do

| | |
| :--- | :--- |
| Drag a tab | To another place in its row, into another group, to a side of a group, to an edge of the window, or out of it. Esc brings it back |
| Drag the free part of a row | The whole group goes |
| Two clicks there | Makes the group large, and small again |
| Ctrl+Tab | Goes through the panes in the order of their last use |
| F6 | Goes to the next group |
| Ctrl+W, or Cmd+W on a Mac | Closes the pane |
| Shift+Esc | Folds the tool |
| The menu of a tab | Has all of this without a drag, also *Move with the arrow keys* |

These are [commands](input.md#commands) of the view, so they are in the palette, and an app gives them other keys. `Undo` takes back what the user has moved or closed, and leaves alone what has changed since then: other panes that were opened, closed or moved, and sides that were folded or made wider.

## Rules of the app

```csharp
dock.Accepts = (pane, next) => pane.IsDocument || next.SideOf(pane.Key) is not null;
dock.IsLocked = true;
```

- **`Accepts`** gets the layout as it would be. A place that is refused does not show itself during a drag, and is not in the menu. It is asked again at the drop, because the app can change the layout during a drag.
- **`IsLocked`** leaves each pane where it is. Tabs still open and close, and seams move.
- **`CanMove`, `CanClose`, `MinWidth` and `MinHeight`** belong to one pane.

## Looks

`Skin.GetDockStripItem` gives the renderer of an icon in a strip. The tabs and their plate have the renderers of [`TabView`](around.md#tabview). How fast the panes make room is `Room` in the [settings of the motion](motion.md).

# Docking

`using XenoAtom.UI.Docking;`. A `DockView` has two parts: a function that creates the pane for a key, and a layout that says where the panes are.

```csharp
var dock = new DockView(key => key.Name switch
{
    "files" => new DockPane("Files", () => CreateFiles()) { Icon = Icons.Folder },
    "output" => new DockPane("Output", () => new LogView(log)) { Icon = Icons.Terminal },
    _ => new DockPane(Path.GetFileName(key.Name), () => CreateEditor(key.Name)) { IsDocument = true },
})
{
    Layout = new DockLayout(new DockGroup("Program.cs", "readme.md"))
        .WithTools(DockSide.Left, new DockGroup("files"), 260)
        .WithTools(DockSide.Bottom, new DockGroup("output"), 200),
    EmptyContent = new TextBlock("Open a file"),
};
window.Content = dock;
```

- The function runs once for each key. Return `null` for a key that no longer exists, such as a deleted file.
- **Document** (`IsDocument = true`): in the middle, gone when closed. **Tool**: at a side, and comes back to its place.
- The content is created when first visible, and stays the same object when the pane moves.
- `DockLayout` is immutable: each method returns a new one. `dock.Layout = dock.Layout.Move(…)`.
- `DockGroup` is tabs, `DockSplit.Column` and `DockSplit.Row` put groups beside each other, `.WithCorners(DockCorners.Bottom)` gives the corners to the bottom.

```csharp
dock.Show("files");                                                       // opens or finds, and focuses
dock.Show("Theme.cs", DockPlace.Beside("Program.cs", DockSide.Right));
dock.Show("notes.md", DockPlace.Documents);                               // also With(key), Tools(side), Edge(side)
new TextBlock(() => dock.ActiveDocument?.Title ?? "No document");         // stays while a tool has the focus
```

`dock.Find(key)`, `dock.ActivePane`, `dock.Undo()`. `dock.Panes` has those that are open, and `Find` also a closed tool.

A command that hides a tool and brings it back:

```csharp
new Command("Files", () => dock.Layout = dock.Panes.Any(static pane => pane.Key.Name == "files")
    ? dock.Layout.Close("files")
    : dock.Layout.Show("files"));
```

## Unsaved documents

```csharp
pane.IsChanged(() => document.IsModified);                                // a dot on the tab
dock.Closing += async e =>                                                // once, also for ten panes
{
    var changed = e.Panes.Where(static pane => pane.IsChanged).ToList();
    e.IsCanceled = changed.Count > 0 && !await AskToSaveAsync(changed);
};
window.Closing += async e => e.IsCanceled = !await AskToSaveAsync(dock.Panes.Where(static pane => pane.IsChanged).ToList());
```

The dock is not asked when the main window closes: do both. It is asked when the user closes a window that one of its panes has for itself. `dock.Layout.Close` in code asks nobody.

Limits: `IsLocked`, `Accepts = (pane, layout) => …`, and `CanMove`, `CanClose`, `MinWidth` of a pane. The user drags tabs, double-clicks to maximize, and has all of it in the menu of a tab too.

Save it, floating panes, badges: [docking-layouts](docking-layouts.md). Whole example: [example-documents](example-documents.md). More: <https://xenoatom.github.io/ui/docs/docking.md>

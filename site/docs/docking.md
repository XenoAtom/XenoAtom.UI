---
title: Docking
---

# Docking

A `DockView` shows documents with tools around them, like an IDE. The user drags a tab to another place and sees the result before letting go.

<!-- given:
Visual CreateEditor(string name) => new TextArea { Name = name, Text = $"// {name}" };
Task<bool> AskToSaveAsync(IReadOnlyList<DockPane> panes) => Task.FromResult(true);
DockView dock = null!;
-->

```csharp
var dock = new DockView(static key => key.Name switch
{
    "files" => new DockPane("Files", () => new TextBlock("Program.cs"))
    {
        Icon = Icons.Folder,
    },
    "search" => new DockPane("Search", () => new SearchBox()) { Icon = Icons.Search },
    _ => new DockPane(key.Name, () => CreateEditor(key.Name)) { IsDocument = true },
})
{
    Layout = new DockLayout(new DockGroup("Program.cs", "readme.md"))
        .WithTools(DockSide.Left, new DockGroup("files", "search"), 260),
};
```

![Two documents in tabs, with Files and Search on the left](../img/shots/docking-light.webp)

There are two parts:

- **The function** creates a pane for a name. It runs once for each name in the layout. The content of a pane is created when it is first visible, and moves with the pane from then on.
- **The layout** says where the panes are.

## Documents and tools

| | Document | Tool |
| :--- | :--- | :--- |
| Place | In the middle | At one of the four sides |
| When it is closed | It is gone | It keeps its place, and comes back there |
| Set by | `IsDocument = true` | The default |

## Describe a layout

A `DockLayout` is a value. Each method returns a new layout, so you can build one step by step:

```csharp
var layout = new DockLayout(new DockGroup("Program.cs"))
    .WithTools(DockSide.Left, DockSplit.Column("files", "outline"), 260)
    .WithTools(DockSide.Bottom, new DockGroup("problems", "output"), 200)
    .WithCorners(DockCorners.Bottom);
```

- **`DockGroup`** shows several panes in one place, as tabs.
- **`DockSplit.Column`** puts them below each other, and `DockSplit.Row` side by side.
- **The number** is the size of the side in units. When the window grows, the documents get the space.
- **`DockCorners.Bottom`** lets the tools at the bottom use the full width.

## Open a pane from code

```csharp
dock.Show("search");
dock.Show("Theme.cs", DockPlace.Beside("Program.cs", DockSide.Right));
```

`Show` opens a pane, or finds it wherever the user has put it, and gives it the focus.

`ActiveDocument` is the last document that had the focus. It stays the same while the user works in a tool, so a status bar can follow it:

```csharp
new TextBlock(() => dock.ActiveDocument?.Title ?? "No document")
```

## Ask before closing

```csharp
dock.Closing += async e =>
{
    var changed = e.Panes.Where(static pane => pane.IsChanged).ToList();
    e.IsCanceled = changed.Count > 0 && !await AskToSaveAsync(changed);
};
```

`Closing` is raised once, even when the user closes ten documents at the same time. `AskToSaveAsync` is your code: let it return `false` if the user cancels or if saving fails, and the documents stay open. When the user closes the main window, the dock is not asked: handle [`Closing` of the window](windows.md#before-and-after-closing) too.

## What the user can do

| Action | Result |
| :--- | :--- |
| Drag a tab | Moves the pane into another group, beside one, or out of the window |
| Drag the empty part of a tab row | Moves the whole group |
| Double-click it | Maximizes the group, or restores it |
| <kbd>Ctrl</kbd>+<kbd>Tab</kbd> | Switches to the last used pane |
| <kbd>F6</kbd> | Goes to the next group |
| <kbd>Shift</kbd>+<kbd>Esc</kbd> | Folds a tool into a strip at the edge |

The menu of a tab does all of this too, for people who do not use a pointer.

To forbid something, `Accepts` checks each new layout, `IsLocked` keeps all panes where they are, and `CanMove` and `CanClose` belong to one pane.

## Next step

Your users will arrange this to their taste. [Save it for them](docking-layouts.md), and let panes leave the window.

---
title: Docking layouts and floating panes
---

# Docking layouts and floating panes

Save what the user has arranged, offer several layouts, and let panes live in windows of their own.

<!-- given:
DockView dock = null!;
DockLayout edit = null!;
string file = "layouts.json";
LogDocument log = null!;
sealed partial class Build { [Bindable] public partial bool IsRunning { get; set; } [Bindable] public partial int Errors { get; set; } }
Build build = new();
-->

```csharp
dock.AddLayout("Edit", edit);
dock.AddLayout("Debug", new DockLayout(new DockGroup())
    .WithTools(DockSide.Right, DockSplit.Column("variables", "calls"), 320));

if (File.Exists(file))
{
    dock.LoadLayouts(await File.ReadAllTextAsync(file));
}
```

Write them back when the main window closes. `ReplaceAsync` keeps the old file until the new one is complete:

```csharp
var layouts = dock.SaveLayouts();
await new FileGrant(file).ReplaceAsync(async (stream, cancel) =>
{
    await using var writer = new StreamWriter(stream, leaveOpen: true);
    await writer.WriteAsync(layouts.AsMemory(), cancel);
});
```

- **Broken text** changes nothing, so an old or damaged file is safe to load.
- **A new tool** in a later version of your app appears where `AddLayout` puts it.

## Switch between layouts

```csharp
var debug = new Button("Debug").Click(() => dock.ShowLayout("Debug"));
var reset = new Button("Reset the layout").Click(() => dock.ResetLayout());
```

The tools move to their places in the other layout, and the documents stay open. Each layout remembers what the user has changed in it. `ResetLayout` brings back the one from `AddLayout`.

## Panes in windows of their own

A tab that the user drags out of the window becomes a window. Your code can do it too:

```csharp
dock.Layout = dock.Layout.Move("output", DockPlace.Window(new SizeF64(700, 400)));
```

- **It works like the main window:** it shows tabs in its title bar, and other panes can join it.
- **Shortcuts work there too.** Keys that the pane does not use go to the main window.
- **The layout includes these windows**, so they open again at the next start.

On Wayland, a window cannot follow the pointer. It opens when the user lets go.

## Panes that float inside the window

To keep everything in one window, let panes float above the others instead:

```csharp
dock.CanHaveWindows = false;
dock.Layout = dock.Layout.Move("outline",
    DockPlace.Floating(new RectF64(300, 120, 700, 440)));
```

## Show what a tool is doing

A pane can say something while it is hidden behind a tab or folded away:

```csharp
var output = new DockPane("Output", () => new LogView(log)) { Icon = Icons.Terminal }
    .IsBusy(() => build.IsRunning)
    .Badge(() => build.Errors > 0 ? $"{build.Errors}" : null);
```

`WantsAttention = true` highlights the pane until the user opens it. `Tools` puts controls, such as a search box, at the end of its row of tabs.

## Next step

For windows that have nothing to do with docking, read [Windows](windows.md).

# Docking layouts

## Save for the next start

```csharp
dock.AddLayout("Edit", edit);                       // the defaults: a DockLayout for each name
if (File.Exists(path))
{
    dock.LoadLayouts(await File.ReadAllTextAsync(path));      // false and no change for a damaged text
}

window.Closing += async _ =>
{
    var layouts = dock.SaveLayouts();               // JSON of all layouts
    await new FileGrant(path).ReplaceAsync(async (stream, cancel) =>
    {
        await using var writer = new StreamWriter(stream, leaveOpen: true);
        await writer.WriteAsync(layouts.AsMemory(), cancel);
    });
};
```

- Catch `IOException` and `UnauthorizedAccessException` there: a layout that is not saved must not end the app.
- The keys are saved. Use names that stay: paths for documents, fixed words for tools.
- A tool that a new version brings appears where `AddLayout` has it.

## Several layouts

```csharp
dock.AddLayout("Debug", new DockLayout(new DockGroup())
    .WithTools(DockSide.Right, DockSplit.Column("variables", "calls"), 320));
new Button("Debug").Click(() => dock.ShowLayout("Debug"));
new Button("Reset the layout").Click(() => dock.ResetLayout());
```

The documents stay open. Each layout keeps what the user has changed. `dock.LayoutName`, `dock.LayoutNames`.

## Panes that leave the window

```csharp
dock.Layout = dock.Layout.Move("output", DockPlace.Window(new SizeF64(700, 400)));
dock.CanHaveWindows = false;                        // or keep all in this window
dock.Layout = dock.Layout.Move("outline", DockPlace.Floating(new RectF64(300, 120, 700, 440)));
```

A window of a pane shares the shortcuts of the main window, and is part of the saved layout. Other edits: `Close`, `Fold`, `Maximize`, `Activate`, `Remove`, `WithTools`.

## Say something in the tab

```csharp
new DockPane("Output", () => new LogView(log)) { Icon = Icons.Terminal }
    .IsBusy(() => build.IsRunning)
    .Badge(() => errors.Value > 0 ? $"{errors.Value}" : null);
```

`WantsAttention = true` marks it until the user opens it, `Progress` shows a share, `Tint` a color. `Tools` puts controls at the end of the row of tabs.

More: <https://xenoatom.github.io/ui/docs/docking-layouts.md>

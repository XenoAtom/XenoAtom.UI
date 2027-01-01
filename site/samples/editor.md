---
title: "Editor"
layout: sample
---
## What to try

- Drag the title of a pane to another edge, or out of the window.
- Press <kbd>Ctrl</kbd>+<kbd>P</kbd> and write a part of a file name. <kbd>Ctrl</kbd>+<kbd>K</kbd> has all commands.
- Build with <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>B</kbd>. The panes change their places for it, and come back when all is right.
- Open `data/stations.json`. It lacks a comma, and the editor finds the place.
- Give a folder in the place of `--practice` to work on your own code.

`--practice` plays a small project in memory. On a Mac, use <kbd>Cmd</kbd> in the place of <kbd>Ctrl</kbd>.

## A layout for writing, and one for building

A layout says which panes are at which side, and how large they are. The user can change each of them, and it stays as they leave it:

<!-- file: samples/Editor/Editor.Views/Shell/EditorWindow.cs -->
```csharp
_dock.AddLayout(WriteLayout, new DockLayout(new DockGroup())
    .WithTools(DockSide.Left, new DockGroup(FilesKey, ChangesKey), 250)
    .WithTools(DockSide.Right, new DockGroup(OutlineKey, SearchKey), 280)
    .WithTools(DockSide.Bottom, new DockGroup(ProblemsKey, OutputKey), 200)
    .Fold(DockSide.Bottom, true));
```

## A pane says what goes on in it

A pane has a title, an icon and a function that creates its content. A badge and a sign for work are functions too, so they follow the values that they read:

<!-- file: samples/Editor/Editor.Views/Shell/EditorWindow.cs -->
```csharp
[ProblemsKey] = new DockPane("Problems", () => _problems.List)
{
    Icon = Icons.Warning, Tint = ThemeColor.Caution
}
    .Badge(() => _problems.ErrorCount + _problems.WarningCount is > 0 and var count
        ? $"{count}"
        : null),
```

## The window follows the build

Before a build, the window goes to the second layout. Afterwards it goes back, but only when there is nothing to repair:

<!-- file: samples/Editor/Editor.Views/Shell/EditorWindow.cs -->
```csharp
if (_session.Options.FollowsRuns && _dock.LayoutName != RunLayout)
{
    _beforeRun = _dock.LayoutName;
    _dock.ShowLayout(RunLayout);
}

var isRight = await run.RunAsync(kind);
```

## Read more

- [Docking](../docs/docking.md), and [layouts](../docs/docking-layouts.md)
- [Code editor](../docs/code-editor.md), with colors for many languages
- [Commands and shortcuts](../docs/commands.md)

---
title: Templates and samples
---

# Templates and samples

Try the controls in the gallery, start a project from a template, and read a sample to see how a real app does something.

## Try the gallery

```sh
dnx XenoAtom.UI.Demo.Gallery
```

{{ include "gallery-before-release.md" }}

![The Gallery: a list of controls on the left, the start page, and settings for the look on the right](../img/shots/gallery-light.webp)

The gallery shows every control. Change its properties, try it with another theme or a larger text, and copy its code. One command is enough: you need the SDK of .NET 11, and no project.

The terminal is free again when the window is open. Options go after `--`:

```sh
dnx XenoAtom.UI.Demo.Gallery -- button --theme aubade
dnx XenoAtom.UI.Demo.Gallery -- --help
```

With `--agent`, [a coding agent](agents.md) on your computer can see and use the gallery too.

## Two templates

```sh
dotnet new xenoui -n Letters           # an app with a sample in it
dotnet new xenoui -n Letters --empty   # one window that says Hello
```

![A habit tracker with cards for eight habits, and a panel with the last two weeks](../img/shots/habits-light.webp)

Without `--empty`, you get the habit tracker in the picture. Read it, keep what you like, and delete the rest.

| Folder | Contents |
| :--- | :--- |
| `Letters` | The app. `Program.cs` starts it, and `MainWindow.cs` creates the window |
| `Letters/Views`, `Letters/Model` | The views, and the data behind them |
| `Letters.Controls` | Three custom controls |
| `Letters.Tests` | Tests for the window, a control and the model |

An empty app only has `Letters` and `Letters.Tests`.

Both are ready to ship: `dotnet publish` creates a native program, screen readers work, and the window reopens where it was closed, on systems that allow it. Before you ship, change the app id in `Program.cs` and `app.manifest` to your own.

> [!TIP]
> In a Debug build, <kbd>F12</kbd> shows what each frame costs, warnings of the framework appear in the terminal, and a coding agent on your computer can see and use the app. A Release build contains none of this.

## Samples

[Each sample has a page](../samples/readme.md) that shows how it is made, and a package that starts it without a project:

```sh
dnx XenoAtom.UI.Demo.Files -- --practice
```

| You want to see | Sample |
| :--- | :--- |
| The smallest app | [Counter](../samples/counter.md) |
| The app that this guide builds [step by step](small-app.md) | [Packing](../samples/packing.md) |
| Themes, skins and a custom renderer | [Looks](../samples/looks.md) |
| Animation, also while the app is busy | [Motion](../samples/motion.md) |
| Every kind of window | [Windows](../samples/windows.md) |
| Forms, search, errors, undo, two languages | [Settings](../samples/settings.md) |
| Live values, a grid that stays sorted while it changes, a log | [System](../samples/system.md) |
| Tabs, tiles, drag and drop, background work | [Files](../samples/files.md) |
| Docking, a code editor, running a build | [Editor](../samples/editor.md) |
| A grid with a million rows, formulas | [Sheets](../samples/sheets.md) |

With `--practice`, `System`, `Files` and `Editor` use sample data, so your own files are safe.

Their code is in the [repository](https://github.com/XenoAtom/XenoAtom.UI/tree/main/samples). In a clone of it, `dotnet run --project samples/Counter` starts one.

## Next step

Build [a small app, step by step](small-app.md).

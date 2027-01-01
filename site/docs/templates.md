---
title: Templates and samples
---

# Templates and samples

Start a project from a template, and read a sample to see how a real app does something.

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

The samples are in the [repository](https://github.com/XenoAtom/XenoAtom.UI/tree/main/samples). Clone it and run one:

```sh
dotnet run --project samples/Gallery
```

![The Gallery: a list of controls on the left, the start page, and settings for the look on the right](../img/shots/gallery-light.webp)

| Sample | What it shows |
| :--- | :--- |
| `Counter` | The smallest app |
| `Packing` | A packing list, built [step by step](small-app.md) in this guide |
| `Gallery` | Every control with its properties, and code to copy |
| `Looks`, `Motion` | Themes, skins, a custom renderer, animation |
| `Windows` | Every kind of window |
| `Settings` | Forms, search, errors, undo, two languages |
| `System` | Live values, a grid that stays sorted while it changes, menus, a log |
| `Files` | Tabs, tiles, drag and drop, background work, undo |
| `Editor` | Docking, a code editor, search in files, running a build |

The last four are complete apps. `System`, `Files` and `Editor` can also run with sample data, so your own files are safe:

```sh
dotnet run --project samples/Files/Files.Desktop -- --practice
```

## Next step

Build [a small app, step by step](small-app.md).

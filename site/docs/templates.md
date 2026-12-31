---
title: Templates and samples
---

# Templates and samples

Start from a template, and look into a sample when you want to see how a real app does something.

## Two templates

```sh
dotnet new xenoui -n Letters           # an app with a sample in it
dotnet new xenoui -n Letters --empty   # one window with a text
```

![An app with cards for eight habits, and a panel with the last two weeks](../img/shots/habits-dark.webp)

Without `--empty` you get the app of the picture: habits that somebody marks day by day. Read it, keep what you like, and delete the rest.

| Folder | What is in it |
| :--- | :--- |
| `Letters` | The app. `Program.cs` starts it, and `MainWindow.cs` has the window |
| `Letters/Views`, `Letters/Model` | What the window shows, and what the app knows |
| `Letters.Controls` | Two controls that draw themselves, and one with a renderer |
| `Letters.Tests` | Tests of the window, of a control and of the model |

An empty app has `Letters` and `Letters.Tests`.

Each of them is ready to be given away: `dotnet publish` makes a native program, a screen reader can read it, and the window opens where it was closed. Before you do that, change the id in `Program.cs` and in `app.manifest` to a name of your own.

> [!TIP]
> In a Debug build, <kbd>F12</kbd> shows what each frame costs, and an agent on your computer can see and use the app. A Release build has none of this.

## Samples

The samples are in the [repository](https://github.com/XenoAtom/XenoAtom.UI/tree/main/samples). Clone it, and start one:

```sh
dotnet run --project samples/Gallery
```

| Sample | Look at it for |
| :--- | :--- |
| `Counter` | The smallest app |
| `Packing` | The app of [the next page](small-app.md) |
| `Gallery` | Each control with all its properties, and code to copy |
| `Looks`, `Motion` | Themes, skins, a renderer of your own, things that move |
| `Windows` | Each kind of window |
| `Settings` | Forms, search, errors, undo, two languages |
| `System` | Live values, a grid that sorts while it changes, menus, a log |
| `Files` | Tabs, tiles, drag and drop, long work, undo |
| `Editor` | Docking, a code editor, search in files, a build |

`Settings`, `System`, `Files` and `Editor` are complete apps. The last three can run with played data, so nothing happens to your files:

```sh
dotnet run --project samples/Files/Files.Desktop -- --practice
```

## Next step

Build an app with a list yourself, in [A small app, step by step](small-app.md).

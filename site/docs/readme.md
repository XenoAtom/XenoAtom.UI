---
title: What is XenoAtom.UI?
---

# What is XenoAtom.UI?

XenoAtom.UI is a high-performance reactive UI framework for desktop apps in .NET. You write the interface in code, and the app runs on Windows, macOS and Linux.

```csharp
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Sdl;

Application.Run(Desktop.Default, static () =>
{
    var volume = new State<double>(40);
    return new Window("Volume")
    {
        Width = 320,
        Height = 140,
        Content = new VStack(
            new TextBlock(() => $"{volume.Value:0} %").Kind(TextKind.Headline),
            new Slider(volume).Maximum(100).Name("Volume")).Spacing(8).Padding(16),
    };
});
```

![A window with the text 40 % above a slider](../img/shots/volume-light.webp)

This is a complete program. Move the slider, and the text follows. There is no event handler and no update code.

## What you get

- **Just code.** No markup and no second language, so the compiler finds a misspelled name, and your editor can rename it everywhere.
- **A UI that follows your data.** A control reads a value. When the value changes, that control updates. The view is not built again.
- **Controls for a whole app:** buttons and fields, lists and grids for a million rows, trees, charts, docking, a code editor.
- **A window that does not freeze.** It keeps scrolling and moving while your code is busy. Clicks and keys wait until [your code is done](two-threads.md).
- **The same look on every system**, in dark, light and high contrast. You can change its colors, or draw a control your own way.
- **Tests without a window.** A test finds a button by its name, clicks it and checks the result.
- **Speed.** Scrolling and animations create no objects, and a window at rest does nothing. [XenoAtom.Drawing](https://xenoatom.github.io/drawing/), our 2D engine, [draws it](performance.md#where-the-speed-comes-from) on the GPU.
- **Native programs.** Your users do not need to install .NET.

## Is it for me?

It is a good fit for a desktop app with a look of its own that has to respond instantly: a tool, an editor, a monitor, an audio or image app. This one is the sample Editor, a small IDE:

![The sample Editor: files at the left, a file with its changes in the middle, and the output of a build below](../img/shots/editor-light.webp)

Use something else if you need one of these:

| You need | XenoAtom.UI has |
| :--- | :--- |
| Phones or the browser | Desktop only |
| Native controls of each system | Its own look, the same everywhere |
| XAML or a visual designer | An interface in code, with hot reload |
| A web view, printing or a rich text editor | None of them yet |

It requires .NET 11. The examples in this guide are in C#.

## Where it stands

The API can still change until version 1.0.

{{ include "before-release.md" }}

{{ include "systems.md" }}

## Next step

Build [your first app](first-app.md) in ten minutes.

You know another framework? These pages translate its words: [WPF](from-wpf.md), [Avalonia](from-avalonia.md), [SwiftUI](from-swiftui.md), [Compose](from-compose.md), [XenoAtom.Terminal.UI](from-terminal-ui.md).

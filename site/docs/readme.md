---
title: What is XenoAtom.UI?
---

# What is XenoAtom.UI?

XenoAtom.UI is a framework for desktop apps in .NET. You write the interface in C#, and the app runs on Windows, macOS and Linux.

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

![A window with the text 40 % above a slider](../img/shots/volume-dark.webp)

This is a whole program. Move the slider, and the text follows: nothing else had to be written for it.

## What you get

- **C# only.** No markup, no second language. The compiler checks all of it.
- **A screen that follows your data.** A control reads a value. When the value changes, this control changes, and no other code runs.
- **More than seventy controls:** buttons and fields, lists and grids for a million rows, trees, charts, docking, a code editor.
- **A window that does not hang.** It scrolls and moves while your code works.
- **One look on all systems**, dark, light and in high contrast. You can change its colors, or draw a control in another way.
- **Tests without a window.** A test finds a button by its name, clicks it, and runs in milliseconds.
- **A native program** that starts without .NET on the computer of your user.

## Is it for me?

It fits when you make a desktop app that has its own look and has to react at once: a tool, an editor, a monitor, an app for sound or pictures.

Take something else when you need one of these:

| You need | It has |
| :--- | :--- |
| Phones or the browser | Only the desktop |
| Buttons that look like those of the system | A look of its own, the same everywhere |
| XAML, or a visual designer | C#, and an app that shows your changes while it runs |
| A web page inside the app, printing, or a rich text editor | None of them yet |

It needs `net11.0`.

## Where it stands

The names of the library can still change until version 1.0.

| System | What was tried |
| :--- | :--- |
| Linux | Real windows with X11 and with Wayland, on each change of the library |
| macOS | Real windows, on the computer on which the library is written |
| Windows | It builds, but nobody has used a window there for long yet |

## Next step

[Your first app](first-app.md) takes ten minutes.

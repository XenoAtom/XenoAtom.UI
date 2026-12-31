# XenoAtom.UI [![ci](https://github.com/XenoAtom/XenoAtom.UI/actions/workflows/ci.yml/badge.svg)](https://github.com/XenoAtom/XenoAtom.UI/actions/workflows/ci.yml)

<img align="right" width="160px" height="160px" src="https://raw.githubusercontent.com/XenoAtom/XenoAtom.UI/main/img/XenoAtom.UI.png">

XenoAtom.UI is a reactive UI framework for desktop applications in .NET. The window, its controls and their look are written in one language, without markup, and drawn on the GPU with [XenoAtom.Drawing](https://github.com/XenoAtom/XenoAtom.Drawing).

It is made for Windows, macOS and Linux, and for [XenoAtom.Melody](https://github.com/XenoAtom/XenoAtom.Melody), an operating system written in C#.

> [!NOTE]
> This project is in development. There is no package yet.

![The sample Files: a folder with pictures](https://raw.githubusercontent.com/XenoAtom/XenoAtom.UI/main/site/img/shots/files-light-1500.webp)

```csharp
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Sdl;

Application.Run(Desktop.Vulkan, static () =>
{
    var count = new State<int>(0);
    return new Window("Counter")
    {
        Width = 320,
        Height = 160,
        Content = new VStack(
            new TextBlock(() => $"Clicked {count.Value} times"),
            new Button("Click").Primary().Click(() => count.Value++)).Spacing(12).Padding(16),
    };
});
```

## ✨ Features

- **Built once.** The tree of visuals stays. A change of a value runs only the code that has read it, with [XenoAtom.Reactive](https://github.com/XenoAtom/XenoAtom.Reactive).
- **[Looks from outside](https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/looks.md).** Change the colors, one renderer or all of them, for an app or for a part of a window. The controls do not know it.
- **[One look up to the edge](https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/window-systems.md#the-title-bar).** Each window has the title bar of the framework, on Windows, macOS and Linux, or the frame of the system when an app wants it.
- **[Two threads](https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/window-systems.md).** A slow handler never blocks the window.
- **Quiet.** No allocation while a user moves the pointer, and no frame while nothing changes.
- **[Lists](https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/lists.md), [trees](https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/trees.md), [grids](https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/grids.md) and [logs](https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/logs.md).** A million rows cost as much as those that can be seen. Sort, filter, group, edit, and load pages when somebody looks at them.
- **[Any window system](https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/window-systems.md#your-own).** SDL on the desktop, or your own behind three small interfaces.
- **[Tests without a window](https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/testing.md).** Find a button as a screen reader does, click it, and look at the pixels.
- **[Screen readers](https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/screen-readers.md).** The controls say what they are, and a package connects them with the system.
- **NativeAOT.** A program contains only the controls that it uses, and their renderers.

The same app in four looks. One line at its start changes:

| | |
| :---: | :---: |
| ![Dark](https://raw.githubusercontent.com/XenoAtom/XenoAtom.UI/main/site/img/shots/look-nocturne-800.webp) | ![Light](https://raw.githubusercontent.com/XenoAtom/XenoAtom.UI/main/site/img/shots/look-aubade-800.webp) |
| ![High contrast](https://raw.githubusercontent.com/XenoAtom/XenoAtom.UI/main/site/img/shots/look-marcato-800.webp) | ![Another skin](https://raw.githubusercontent.com/XenoAtom/XenoAtom.UI/main/site/img/shots/look-draft-800.webp) |

## 📐 Requirements

XenoAtom.UI targets `net11.0`.

## 📖 Documentation

See the [documentation](https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/readme.md).

## 🏗️ Build

```sh
cd src
dotnet test -c Release
```

## 🪪 License

This software is released under the [BSD-2-Clause license](https://opensource.org/licenses/BSD-2-Clause). The packages contain the [work of others](https://github.com/XenoAtom/XenoAtom.UI/blob/main/third-party-notices.txt).

Please report a security problem [privately](https://github.com/XenoAtom/XenoAtom.UI/blob/main/SECURITY.md).

## 🤗 Author

Alexandre Mutel aka [xoofx](https://xoofx.github.io).

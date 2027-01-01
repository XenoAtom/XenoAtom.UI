# XenoAtom.UI [![ci](https://github.com/XenoAtom/XenoAtom.UI/actions/workflows/ci.yml/badge.svg)](https://github.com/XenoAtom/XenoAtom.UI/actions/workflows/ci.yml) [![NuGet](https://img.shields.io/nuget/v/XenoAtom.UI.svg)](https://www.nuget.org/packages/XenoAtom.UI/)

<img align="right" width="160px" height="160px" src="https://raw.githubusercontent.com/XenoAtom/XenoAtom.UI/main/img/XenoAtom.UI.png">

XenoAtom.UI is a high-performance reactive UI framework for desktop applications in .NET. The window, its controls and their look are written in one language, without markup, and drawn on the GPU.

It is powered by [XenoAtom.Drawing](https://xenoatom.github.io/drawing/), a fast 2D engine for .NET that allocates nothing in the steady state.

It is made for Windows, macOS and Linux, and for [XenoAtom.Melody](https://github.com/XenoAtom/XenoAtom.Melody), an operating system written in C#.

See all controls, without a project. Each of the [samples](https://xenoatom.github.io/ui/samples/) starts in the same way:

```sh
dnx XenoAtom.UI.Demo.Gallery
```

Or begin [your first app](https://xenoatom.github.io/ui/docs/first-app/):

```sh
dotnet new install XenoAtom.UI.Templates
dotnet new xenoui -n MyApp
```

![The sample Files: a folder with pictures](https://raw.githubusercontent.com/XenoAtom/XenoAtom.UI/main/site/img/shots/files-light-1500.webp)

```csharp
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Sdl;

Application.Run(Desktop.Default, static () =>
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
- **[Looks from outside](https://xenoatom.github.io/ui/docs/themes/).** Change the colors, one renderer or all of them, for an app or for a part of a window. The controls do not know it.
- **[One look up to the edge](https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/window-systems.md#the-title-bar).** Each window has the title bar of the framework, on Windows, macOS and Linux, or the frame of the system when an app wants it.
- **[Two threads](https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/window-systems.md).** A slow handler never blocks the window.
- **Quiet.** No allocation while a user moves the pointer, and no frame while nothing changes.
- **[Lists](https://xenoatom.github.io/ui/docs/lists/), [trees](https://xenoatom.github.io/ui/docs/trees/), [grids](https://xenoatom.github.io/ui/docs/grids/) and [logs](https://xenoatom.github.io/ui/docs/logs/).** A million rows cost as much as those that can be seen. Sort, filter, group, edit, and load pages when somebody looks at them.
- **[Code editor](https://xenoatom.github.io/ui/docs/code-editor/).** Use your own line scanner or add `XenoAtom.UI.Tint` for incremental [TextMate highlighting](https://github.com/sebastienros/tint) with a choice of grammars and themes.
- **[Any window system](https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/window-systems.md#your-own).** SDL on the desktop, or your own behind three small interfaces.
- **[Tests without a window](https://xenoatom.github.io/ui/docs/testing/).** Find a button as a screen reader does, click it, and look at the pixels.
- **[Screen readers](https://xenoatom.github.io/ui/docs/screen-readers/).** The controls say what they are, and a package connects them with the system.
- **NativeAOT.** A program contains only the controls that it uses, and their renderers.

The same app in four looks. One line at its start changes:

| | |
| :---: | :---: |
| ![Dark](https://raw.githubusercontent.com/XenoAtom/XenoAtom.UI/main/site/img/shots/files-dark-800.webp) | ![Light](https://raw.githubusercontent.com/XenoAtom/XenoAtom.UI/main/site/img/shots/files-light-800.webp) |
| ![High contrast](https://raw.githubusercontent.com/XenoAtom/XenoAtom.UI/main/site/img/shots/look-marcato-800.webp) | ![Another skin](https://raw.githubusercontent.com/XenoAtom/XenoAtom.UI/main/site/img/shots/look-draft-800.webp) |

More from the samples and the Gallery. The [website](https://xenoatom.github.io/ui/) has all of them:

| | |
| :---: | :---: |
| ![Docking, in the sample Editor](https://raw.githubusercontent.com/XenoAtom/XenoAtom.UI/main/site/img/shots/editor-light-1000.webp) | ![A 3D scene with controls beside it](https://raw.githubusercontent.com/XenoAtom/XenoAtom.UI/main/site/img/shots/3d-scene-light-1000.webp) |
| ![A tree with badges and buttons in its rows](https://raw.githubusercontent.com/XenoAtom/XenoAtom.UI/main/site/img/shots/screen-tree-light-1000.webp) | ![Charts and gauges](https://raw.githubusercontent.com/XenoAtom/XenoAtom.UI/main/site/img/shots/screen-charts-light-1000.webp) |

## 📐 Requirements

XenoAtom.UI targets `net11.0`.

## 📖 Documentation

Begin with the [guide](https://xenoatom.github.io/ui/docs/). How the library works inside is in [doc](https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/readme.md).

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

---
title: Publishing a native app
---

# Publishing a native app

`dotnet publish` turns your app into a native program. Your users do not need to install .NET.

```sh
dotnet publish Letters -c Release
```

It needs three lines in the project file. An app from the [template](templates.md) has them:

```xml
<PropertyGroup>
  <OutputType>WinExe</OutputType>
  <PublishAot>true</PublishAot>
  <ApplicationManifest>app.manifest</ApplicationManifest>
</PropertyGroup>
```

- **`WinExe`** avoids a console window on Windows, and a terminal is free again as soon as the app starts. Other systems ignore it. Use it during development too: the [next section](#starting-from-a-terminal) shows how you still see errors.
- **`PublishAot`** creates native code. .NET can only do this for the system it runs on, so publish on Windows for Windows, on a Mac for macOS, and on Linux for Linux.

> [!NOTE]
> To compile native code, .NET needs the C++ tools of the system: Visual Studio with C++ on Windows, Xcode on a Mac, and `clang` on Linux. Its [documentation](https://learn.microsoft.com/dotnet/core/deploying/native-aot/) has the list.

## Starting from a terminal

An app does not need a terminal, but developers and scripts start it from one. Each system has its own habit:

| System | What happens |
| :--- | :--- |
| Windows | With `WinExe`, the terminal is free at once. The app keeps running when you close the terminal |
| macOS | `open Letters.app` gives the terminal back at once. The program inside the bundle keeps the terminal until it ends |
| Linux | The program keeps the terminal until it ends. `letters &` gives it back. Menus and desktop icons use no terminal |

`dotnet run` always waits for the app, on every system. Press <kbd>Ctrl+C</kbd> to close both.

A `WinExe` has no console, so its texts are lost on Windows: the help, a wrong option, an error. One line at the start of `Program.cs` shows them in the terminal:

```csharp
using XenoAtom.UI;
using XenoAtom.UI.Sdl;

Desktop.UseParentConsole();
Application.Run(Desktop.Default, static () => new Window("Letters"));
```

The app still does not belong to the terminal. Output that goes to a file or to another program, as in `letters --help > help.txt`, works with and without this line.

## Before the first release

- [ ] **A name and an id** in `ApplicationInfo`. The id names the [folder of your app](app-data.md), so do not change it later.
- [ ] **`Desktop.Default`** in `Application.Run`. It draws with the graphics card, and with the CPU if there is none.
- [ ] **An icon**, as shown on the pages for each system. A [`dotnet tool`](#a-tool-for-dnx) needs one in its code.
- [ ] **No access for tools.** A Release build must not contain `XenoAtom.UI.Mcp`. The warning [`XUI100`](warnings.md) tells you if it does.
- [ ] **The licenses** of the libraries, see below.

```csharp
using XenoAtom.UI;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Sdl;

var info = new ApplicationInfo
{
    AppId = "com.example.letters",
    Name = "Letters",
};
Application.Run(Desktop.Default, info, static () => new Window("Letters"));
```

## A tool for dnx

With `PackAsTool` in the project file, `dotnet pack` makes a package that others start with `dnx Letters`. The program is then `dotnet`, so the task bar and the Dock would show its icon, or none. Give the app its own:

```csharp
var assembly = System.Reflection.Assembly.GetEntryAssembly()!;
using var stream = assembly.GetManifestResourceStream("icon.png")!;
var tool = new ApplicationInfo
{
    AppId = "com.example.letters",
    Name = "Letters",
    Icon = Bitmap.Load(stream),
};
```

`icon.png` is an `EmbeddedResource` with this `LogicalName`, a square with 256 pixels.

## How large is it?

This is the sample `Counter` as a native app with `Desktop.Default`:

| File | Mac with Apple silicon | Linux on Arm64 |
| :--- | ---: | ---: |
| The program | 9.9 MB | 8.8 MB |
| SDL, for windows and input | 2.4 MB | 3.0 MB |
| HarfBuzz, for text | 1.9 MB | 3.8 MB |
| MoltenVK, for the graphics card of other Macs | 5.3 MB | |
| **All files** | **19.5 MB** | **15.6 MB** |

On a Mac, HarfBuzz has this size after the [script for macOS](macos.md) has removed the code for the other processor. AccessKit adds 0.8 MB there, only if you use [screen readers](screen-readers.md).

With `Desktop.Metal` all files have only 11.4 MB, because the program is smaller (7.1 MB) and [MoltenVK can stay out](macos.md#the-graphics-card), but your users then need macOS 26 and Apple silicon.

A control that you do not use is not in the program. You do not have to do anything for that.

The sample does not need the number and date formats of other countries, so it sets `InvariantGlobalization`. Without this setting, the program has 0.3 MB more. Read [Languages](languages.md) before you use it.

## Code that does not work in a native program

Native programs cannot load code at run time, and reflection is limited. `dotnet publish` warns you about it. XenoAtom.UI itself causes no such warnings, but another package may. JSON is the usual case: use the [source generator](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/source-generation) of `System.Text.Json`.

If a package cannot work this way, remove `PublishAot` and publish with .NET inside:

```sh
dotnet publish Letters -c Release -r win-x64 --self-contained
```

## Licenses

Your app contains the work of others, and their licenses ask you to ship their text. Add these files:

- `third-party-notices.txt` from the package `XenoAtom.UI`
- `licenses/THIRD-PARTY-NOTICES.txt` from `XenoAtom.Interop.sdl3`, on macOS from `XenoAtom.Interop.moltenvk`, and from `XenoAtom.Interop.accesskit` if you use screen readers

The packages are in `~/.nuget/packages`, and in `%USERPROFILE%\.nuget\packages` on Windows.

## Next step

Continue with the system you ship for: [Windows](windows-os.md), [macOS](macos.md) or [Linux](linux.md).

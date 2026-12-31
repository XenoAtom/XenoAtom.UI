---
title: One native program
---

# One native program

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

- **`WinExe`** avoids a console window on Windows. Other systems ignore it. During development, `Exe` is better, because you see errors in the console.
- **`PublishAot`** creates native code. .NET can only do this for the system it runs on, so publish on Windows for Windows, on a Mac for macOS, and on Linux for Linux.

> [!NOTE]
> To compile native code, .NET needs the C++ tools of the system: Visual Studio with C++ on Windows, Xcode on a Mac, and `clang` on Linux. Its [documentation](https://learn.microsoft.com/dotnet/core/deploying/native-aot/) has the list.

## Before the first release

- [ ] **A name and an id** in `ApplicationInfo`. The id names the [folder of your app](app-data.md), so do not change it later.
- [ ] **`Desktop.Default`** in `Application.Run`. It draws with the graphics card, and with the CPU if there is none.
- [ ] **An icon**, as shown on the pages for each system.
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

## How large is it?

This is the sample `Counter` on a Mac with Apple silicon:

| File | Size |
| :--- | ---: |
| The program, with `Desktop.Default` | 8.2 MB |
| SDL, for windows and input | 2.4 MB |
| HarfBuzz, for text | 1.9 MB |
| MoltenVK, for the graphics card, only on macOS | 5.3 MB |
| AccessKit, only if you use [screen readers](screen-readers.md) | 0.8 MB |

A control that you do not use is not in the program. You do not have to do anything for that.

If your app does not need the number and date formats of other countries, `InvariantGlobalization` saves another 0.3 MB. Read [Languages](languages.md) first.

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

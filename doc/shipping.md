# Ship your app

From a project to what users start: one native program for each system, with its driver, its icon and its place in the menu of the desktop. The samples here are packed with the same commands: [Gallery](../samples/Gallery) is a complete one.

## The project

```xml
<PropertyGroup>
  <OutputType>WinExe</OutputType>
  <PublishAot>true</PublishAot>
  <ApplicationIcon>app.ico</ApplicationIcon>
  <ApplicationManifest>app.manifest</ApplicationManifest>
  <AssemblyName>letters</AssemblyName>
</PropertyGroup>
```

- **`PublishAot`** makes one native program that needs no .NET on the computer. Build it on the system that it is for: .NET does not make a native program for another one.
- **`AssemblyName`** is the file name of the program. On Linux it is also a command, so the script takes only small letters, digits and hyphens. The user sees the name of the app instead.
- **`WinExe`** shows no console window on Windows. Nobody sees an error there either, so `Exe` is better during development. The other systems ignore it.
- **[`Desktop.Default`](window-systems.md#sdl)** also runs where no driver for Vulkan is. `Application.Graphics` tells what draws, for the page about your app.
- **An [`AppId`](window-systems.md#about-the-app)** such as `com.example.letters` names the folders of the app and groups its windows. Use the same one in the commands below. It also keeps what the driver has compiled for the next start.
- **`InvariantGlobalization`** makes the app 0.3 MB smaller, when it needs no [numbers and dates of other cultures](languages.md).

## macOS

macOS has no Vulkan, so the packages bring a driver, and `dotnet publish` puts it beside your program. [`eng/ship/macos.sh`](../eng/ship/macos.sh) makes the `.app`. It is one file without other parts: copy it into your project.

```sh
dotnet publish samples/Gallery -c Release -r osx-arm64
eng/ship/macos.sh samples/Gallery/bin/Release/net11.0/osx-arm64/publish out \
  --program gallery --name Gallery --id io.xenoatom.ui.samples.gallery --version 0.1.0 --icon img/XenoAtom.UI.png \
  --license license.txt --license samples/Gallery/Svg/fluent-license.txt --license third-party-notices.txt
```

- **The driver** is MoltenVK. The script puts its license and its notices into the app. `--driver` takes another one. An app that never draws with the GPU can leave it out: `<XenoAtomGraphicsMoltenVK>false</XenoAtomGraphicsMoltenVK>` in its project.
- **The menu** has "About" with the name, the icon and the version, and "Quit", which closes the windows as a user does. They come from the system.
- **A signature** needs a certificate of Apple: `--sign "Developer ID Application: …"`. Without one, macOS warns everybody who downloads the app. To [notarize](https://developer.apple.com/documentation/security/notarizing-macos-software-before-distribution) it is a step of its own, which the script does not do.

### Why MoltenVK

The Vulkan SDK also has another driver, KosmicKrisp of Mesa. All 2,930 GPU tests of XenoAtom.Drawing 0.6.0 pass with MoltenVK 1.4.2, and it starts much faster:

| `Counter`, from the start of the process to its first picture | MoltenVK 1.4.2 | KosmicKrisp of SDK 1.4.370 |
| :--- | ---: | ---: |
| First start of the app | 104 ms (best 101) | 328 ms (best 324) |
| Later starts | 102 ms (best 97) | 231 ms (best 226) |

These are the middle and the best of 20 starts on an Apple M4 Pro with macOS 27.3, while other programs used the computer. The app was built with NativeAOT. macOS checks a new program once more before its very first start, which is not in the numbers. KosmicKrisp needs more than 100 ms only to be loaded. It also compiles more slowly, and `pipelines.vulkan` saves this for later starts.

MoltenVK does not tell which frame an image still holds. So each frame is drawn completely there, and with KosmicKrisp only what has changed. This costs the GPU some time, and the CPU next to nothing:

| `Gallery`, time of the GPU for a frame, median | MoltenVK 1.4.2 | KosmicKrisp of SDK 1.4.370 |
| :--- | ---: | ---: |
| A slider that is dragged, 1,800 × 1,200 pixels | 0.53 ms | 0.18 ms |
| A slider that is dragged, 3,400 × 1,946 pixels | 1.23 ms | 0.18 ms |
| A progress bar without a value, 3,400 × 1,946 pixels | 1.17 ms | 0.14 ms |

This is the same computer, with a display that was asleep.

## Windows

```sh
dotnet publish samples/Gallery -c Release -r win-x64
```

The folder has the program and the libraries beside it, and all of them belong to the app: `SDL3.dll`, `libHarfBuzzSharp.dll`, and `accesskit.dll` with the [bridge to the screen readers](screen-readers.md). The driver for Vulkan comes with the driver of the GPU.

The [manifest of the gallery](../samples/Gallery/app.manifest) tells Windows to use the scale of each display, UTF-8 for native libraries, and long paths. Copy it, and change the name in it. The icon has all sizes from 16 to 256 pixels.

> [!NOTE]
> The program for Windows was only built on a Mac, without NativeAOT. Its manifest, its icon and its missing console were read back from the file. Nobody has tried them on Windows yet.

## Linux

[`eng/ship/linux.sh`](../eng/ship/linux.sh) makes an archive with the program, its icons and its `.desktop` file. It runs on Linux and on macOS.

```sh
dotnet publish samples/Gallery -c Release -r linux-x64
eng/ship/linux.sh samples/Gallery/bin/Release/net11.0/linux-x64/publish out \
  --program gallery --name Gallery --id io.xenoatom.ui.samples.gallery --version 0.1.0 \
  --icon img/XenoAtom.UI.svg --icon img/XenoAtom.UI.png --categories Development \
  --license license.txt --license samples/Gallery/Svg/fluent-license.txt --license third-party-notices.txt
```

A user unpacks it with `tar -xzf gallery-0.1.0-linux-x64.tar.gz -C ~/.local`, and an administrator into `/usr/local`. Then the app is in the menu, and `gallery` is a command. Both need the folder `bin` in the `PATH`: many systems add `~/.local/bin` only at the next login, and some never do.

- **Windows belong to the icon** by the `AppId`: Wayland compares it with the name of the `.desktop` file, and X11 with `StartupWMClass`.
- **The system** needs glibc 2.27 or later, for .NET and for SDL. The bridge to the screen readers needs 2.34 on x64, and [without it the app still runs](screen-readers.md). A native program can also need the glibc of the computer that has built it, so build it on the oldest system that you support.
- **The libraries of the desktop** such as `libX11` and `libwayland-client` are there on each desktop, but not in a container.

Tried with a window on X11 and on Wayland, in containers:

| | Arm, native | x64, self-contained |
| :--- | :--- | :--- |
| Debian 13 | yes | yes, emulated |
| Fedora 43 | yes | yes, emulated |

These containers have no GPU, so `Desktop.Default` took the CPU. The icon in the menu of a real desktop was not tried.

## The size

The native [Counter](../samples/Counter) for macOS on Arm, in bytes:

| | |
| :--- | ---: |
| `Desktop.Software` | 5,822,248 |
| `Desktop.Vulkan` | 7,659,032 |
| `Desktop.Default`, with both | 8,172,776 |

Beside the program are SDL with 2.4 MB, HarfBuzz with 1.9 MB, with the bridge to the screen readers AccessKit with 0.8 MB, and on macOS MoltenVK with 5.3 MB. The complete `Gallery.app` has 26.3 MB, and the archive of the gallery for Linux on Arm 11.2 MB.

This is in the program with `Desktop.Vulkan`:

| Part | KB |
| :--- | ---: |
| .NET: the runtime, the garbage collector and the base library | 1,758 |
| Names, tables and constants that belong to no single part, with the font (150) | 1,703 |
| XenoAtom.Drawing | 1,206 |
| The shaders of XenoAtom.Drawing.Vulkan, which are compressed | 882 |
| XenoAtom.UI, with its bridges to SDL (68) and Vulkan (17) | 531 |
| XenoAtom.Drawing.Vulkan without its shaders | 526 |
| XenoAtom.Graphics and the functions of Vulkan | 453 |
| XenoAtom.Drawing.Text | 382 |
| XenoAtom.Collections, Interop and Allocators | 121 |
| XenoAtom.Reactive | 98 |

[`eng/native/check.sh`](../eng/native/check.sh) measures it for each change, and fails when `Counter` gets larger than 12 MB and the font, or contains something that it does not use.

**What costs nothing:** a control, a renderer or a part of the inspection that the app does not use is not in the program. **What the base library adds** at the first use: `Console` 55 KB, `TimeZoneInfo` 53 KB, `Trace` 11 KB.

## The licenses

Your app contains the work of others, and their licenses ask for their text beside it. Your app has to ship these files:

- **[`third-party-notices.txt`](../third-party-notices.txt)**, also in the package `XenoAtom.UI`. Put it into your app with `--license`, as above, and add those of your own libraries.
- **`licenses/THIRD-PARTY-NOTICES.txt`** of each package with a native library that you ship: `XenoAtom.Interop.sdl3`, `XenoAtom.Interop.accesskit` for the bridge to the screen readers, and on macOS `XenoAtom.Interop.moltenvk`. They name the work of others in these libraries, such as 90 packages in Rust in AccessKit. Both scripts take them from the packages on your computer. On Windows, copy them yourself: they are in `%USERPROFILE%\.nuget\packages`, below the name and the version of the package.

| | |
| :--- | :--- |
| XenoAtom libraries | BSD-2-Clause |
| .NET | MIT |
| [SDL](https://github.com/libsdl-org/SDL/blob/main/LICENSE.txt) | zlib |
| [HarfBuzz](https://github.com/harfbuzz/harfbuzz/blob/main/COPYING) | Old MIT |
| [Recursive](../eng/fonts/OFL.txt), the font | SIL Open Font License 1.1 |
| Data of [Unicode](https://www.unicode.org/license.txt), for texts | Unicode License V3 |
| [Veldrid](https://github.com/veldrid/veldrid/blob/master/LICENSE), from which XenoAtom.Graphics comes | MIT |
| [MoltenVK](https://github.com/KhronosGroup/MoltenVK/blob/main/LICENSE), in an app for macOS | Apache-2.0 |
| [AccessKit](https://github.com/AccessKit/accesskit), with the bridge to the screen readers | MIT or Apache-2.0 |

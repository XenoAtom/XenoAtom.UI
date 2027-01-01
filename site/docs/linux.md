---
title: Publishing for Linux
---

# Publishing for Linux

A script packs the app with its icon and its entry for the menu of the desktop.

```sh
dotnet publish Letters -c Release -r linux-x64

./linux.sh Letters/bin/Release/net11.0/linux-x64/publish out \
  --program letters --name Letters --id com.example.letters \
  --version 1.0.0 --icon icon.svg --icon icon.png \
  --categories Office \
  --license license.txt --license third-party-notices.txt
```

Copy [`linux.sh`](https://github.com/XenoAtom/XenoAtom.UI/blob/main/eng/ship/linux.sh) into your project. `third-party-notices.txt` is in the [package `XenoAtom.UI`](publish.md#licenses).

The script creates an archive that a user unpacks into their home folder:

```sh
tar -xzf letters-1.0.0-linux-x64.tar.gz -C ~/.local
```

Now the app is in the menu, and `letters` starts it from a terminal if `~/.local/bin` is in the `PATH`.

> [!TIP]
> The program is also a command, so give it a name in lowercase: `<AssemblyName>letters</AssemblyName>` in the project file.

## What must be there

| | |
| :--- | :--- |
| **The C library** | glibc 2.27 or later, and 2.34 on x64 for [screen readers](screen-readers.md) |
| **A desktop** | X11 or Wayland |
| **A driver for Vulkan 1.3** | Comes with the driver of the graphics card. Without it, `Desktop.Default` draws with the CPU |

A native program may also need the glibc of the computer that built it. So build on the oldest system you want to support.

## The icon

The desktop finds the icon of a window by the id of the app. Use the same `AppId` in `ApplicationInfo` and for `--id`, or the window shows a generic icon.

## X11 and Wayland

Your code is the same for both. Some things are not possible on Wayland:

- An app cannot place its window, or learn where it is. The compositor decides.
- `IsAlwaysOnTop` has no effect.

## What was tested

Packed apps were started in containers with Debian 13 and Fedora 43, on X11 and Wayland. The containers had no graphics card, so the CPU did the drawing. The icon in the menu of a real desktop has not been checked.

## Next step

Read about [safety](safety.md): what the framework protects, and what is up to you.

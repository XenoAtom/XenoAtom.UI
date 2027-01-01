---
title: A window system of your own
---

# A window system of your own

XenoAtom.UI does not know how to open a window. A window system does that, and you can write one for a place where the usual one does not run, such as a game engine or a device without a desktop.

```csharp
using XenoAtom.UI;
using XenoAtom.UI.Sdl;

// The window system is the first argument
Application.Run(Desktop.Default, static () => new Window("Letters"));
```

`Desktop` is in the package `XenoAtom.UI.Sdl`. It uses SDL for windows on Windows, macOS and Linux. The package `XenoAtom.UI` does not depend on it.

| | |
| :--- | :--- |
| `Desktop.Default` | Draws with the graphics card, or with the CPU if there is none |
| `Desktop.Vulkan` | Always draws with the graphics card, with Vulkan |
| `Desktop.Metal` | Always draws with the graphics card, with Metal. It needs a Mac with Apple silicon and macOS 26, where `Desktop.Default` uses Metal too |
| `Desktop.Software` | Always draws with the CPU |

You do not need your own for a server: [tests](testing.md) and [agents](agents.md) already run without a display.

## What you write

Two interfaces in `XenoAtom.UI.Hosting`:

| Interface | Its job |
| :--- | :--- |
| `IWindowPlatform` | Creates windows, waits for events, and can be woken up from any thread |
| `IPlatformWindow` | One window: its size, its state, and showing a finished frame |

And you call two others, which the framework gives you: one for the events of the whole system, and one for the input of a window.

You do not have to support everything. `IWindowPlatform` says what is missing, and the framework adapts. For example, without real popup windows, a menu is drawn inside the window.

## How to start

1. **Read an existing one.** The [source for SDL](https://github.com/XenoAtom/XenoAtom.UI/tree/main/src/XenoAtom.UI.Sdl) is complete.
2. **Begin with one window** that draws with the CPU. You get the pixels of each frame, and only have to show them.
3. **Add the pointer, then the keyboard**, then text input.
4. **Add the graphics card last.** The package `XenoAtom.UI.Vulkan` shows frames with Vulkan, also on a device that you already have. On a Mac, `XenoAtom.UI.Metal` shows them in a `CAMetalLayer`.

The [reference for authors](https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/window-systems.md) has each method, and the rules about threads.

> [!NOTE]
> These interfaces can still change before the first release.

## Next step

You have reached the end of the guide. For a short question, look into the [recipes](recipes.md) first.

---
title: Tool windows and windows inside a window
---

# Tool windows and windows inside a window

A window can be a small palette, a note without a frame, or a window that lives inside another one. It is always the same class, `Window`.

<!-- given:
Window main = null!, letter = null!;
WindowArea desk = null!;
Visual colors = new TextBlock("Colors"), paper = new TextBlock("Buy milk"), button = null!;
-->

```csharp
var palette = new Window("Colors")
{
    Owner = main,
    IsTool = true,
    CanResize = false,
    SizeToContent = true,
    Content = colors,
};
Application.Current.Show(palette, button);
```

![A small window with a low title bar, and a panel to choose a color](../img/shots/more-windows-light.webp)

The second argument of `Show` is a visual, and the window opens beside it. On Wayland, the system chooses the place.

## What a window can be

| Property | Effect |
| :--- | :--- |
| `IsTool` | A lower title bar with only a close button, and no entry in the task bar |
| `CanResize = false` | The user cannot resize or maximize it |
| `IsAlwaysOnTop` | It stays above other windows, also those of other apps. Not possible on Wayland |
| `IsMovedByContent` | The user can drag it by its content |
| `FrameKind = WindowFrameKind.None` | No title bar, no edge, no round corners |
| `IsTransparent` | You see what is behind the window where it draws nothing. X11 needs a compositor for this |

## A window without a frame

Combine them for a note, a splash screen or a small player:

```csharp
var note = new Window("Note")
{
    TitleBar = null,
    FrameKind = WindowFrameKind.None,
    IsMovedByContent = true,
    IsTransparent = true,
    SizeToContent = true,
    Content = paper,
};
Application.Current.Show(note);
```

The window has no close button now, so add a way to close it.

## Windows inside a window

A `WindowArea` is a small desktop inside your window. Show a window there instead of on the screen:

```csharp
var desk = new WindowArea();
var letter = new Window("Letter")
{
    Width = 400,
    Height = 300,
    Content = new TextBox { Name = "Subject", Margin = new InsetsF64(16) },
};
desk.Show(letter);
```

![Two overlapping windows inside a larger one](../img/shots/more-windows-area-light.webp)

A window can move between the two while it is open. It keeps its text, its selection and its undo:

```csharp
Application.Current.Show(letter);   // to the screen
desk.Show(letter);                  // and back
```

The user moves and resizes these windows as usual. <kbd>Ctrl</kbd>+<kbd>F6</kbd> goes to the next one, and <kbd>Ctrl</kbd>+<kbd>F4</kbd> closes one.

Unlike on the screen, here your code knows and sets the places:

```csharp
desk.Tile();                        // side by side
desk.Cascade();                     // overlapping, each a little lower
await desk.CloseAllAsync();         // asks each window first
```

`new WindowCommands(desk).All` has commands for all of this, ready for a menu.

## Next step

Every window has a title bar, and it is yours to fill: [The title bar](title-bar.md).

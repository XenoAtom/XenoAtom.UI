---
title: The title bar
---

# The title bar

Every window has a title bar in the look of your app, on every system. You can put your own controls into it.

<!-- given:
Visual letters = new TextBlock("Letters");
sealed class Editor(string name) : Component { protected override Visual Build() => new TextArea { Name = name, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }; }
-->

```csharp
var window = new Window("Letters")
{
    Width = 720,
    Height = 420,
    TitleBar = new TitleBar
    {
        Icon = new Icon(Icons.Mail),
        Subtitle = "Inbox",
        Content = new SearchBox { Name = "Search", Width = 240 },
    },
    Content = letters,
};
```

![A window with an icon, its title, Inbox and a search box in the title bar](../img/shots/title-bar-dark.webp)

- **The title** is the `Title` of the window.
- **The icon** appears on Windows and Linux. No window has one on macOS.
- **`Content`** gets the space between the title and the window buttons. It sits at the end of this space, unless you set its `HorizontalAlignment`. The user can still drag the window by the free parts of the bar.
- **The window buttons** are on the left on macOS, and on the right on Windows and Linux.

Without any of this code, the bar still has the title and the buttons. Its height is part of the `Height` of the window.

## Tabs in the title bar

A `TabView` can hand over its content, so that only its tabs are in the title bar:

```csharp
var tabs = new TabView(
    new Tab("Program.cs", () => new Editor("Program.cs")),
    new Tab("readme.md", () => new Editor("readme.md"))) { HasContentApart = true };

var editor = new Window("Editor")
{
    Width = 720,
    Height = 420,
    TitleBar = new TitleBar { Title = "", Content = tabs },
    Content = tabs.ContentPart
        .HorizontalAlignment(HorizontalAlignment.Stretch)
        .VerticalAlignment(VerticalAlignment.Stretch),
};
```

![A window with two tabs in its title bar](../img/shots/title-bar-tabs-dark.webp)

## Use the title bar of the system

```csharp
var plain = new Window("Letters") { FrameKind = WindowFrameKind.System, Content = letters };
```

The system then draws the title and the buttons. If the window has a `TitleBar` with a `Content`, your controls appear in a bar below it.

## No title bar

With `TitleBar = null`, your content fills the whole window. Someone still has to be able to move and close it. You can place a `TitleBar` anywhere in your content, or let the user [drag the window by its content](more-windows.md#a-window-without-a-frame).

## Next step

The window is complete. Now let the user do something in it, starting with [buttons and choices](buttons.md).

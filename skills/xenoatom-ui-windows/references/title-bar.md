# Title bar

Each window has one in the look of the app, with title, icon and the buttons at the place of the system. Its height is part of the window.

```csharp
window.TitleBar = new TitleBar
{
    Icon = new Icon(Icons.Mail),                    // Windows and Linux. macOS has none
    Subtitle = "Inbox",
    Content = new SearchBox { Name = "Search", Width = 240 },
};
```

- `Content` is at the end of the free space. `.HorizontalAlignment(HorizontalAlignment.Center)` or `Stretch` changes this. Several controls go into an `HStack`. The free parts still move the window.
- The title is `window.Title`. `TitleBar.Title = ""` hides it in the bar, and the system still has it.
- A `MenuBar` as content goes to the bar of the screen on macOS by itself.
- Leave room: on a narrow window the content gets less.

## Tabs in the title bar

```csharp
var tabs = new TabView(
    new Tab("Program.cs", () => CreateEditor("Program.cs")),
    new Tab("readme.md", () => CreateEditor("readme.md"))) { HasContentApart = true };
new Window("Editor")
{
    TitleBar = new TitleBar { Title = "", Content = tabs },
    Content = tabs.ContentPart,
};
```

## Others

| You want | |
| :--- | :--- |
| The bar of the system | `FrameKind = WindowFrameKind.System`. `Content` then is in a bar below it |
| No bar | `TitleBar = null`. Give a way to move (`IsMovedByContent`) and to close |
| The bar elsewhere | A `TitleBar` is a visual: with `TitleBar = null` put one into the content |
| A dark bar in a light app | `bar.Use(Theme.Nocturne)` |
| Room for the buttons of the system | `window.SystemButtons` has their place |

More: <https://xenoatom.github.io/ui/docs/title-bar.md>

Whole code, in the folder of this skill: `samples/TitleBarSample.cs`.

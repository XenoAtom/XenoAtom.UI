---
title: "Title bar"
layout: control
---
```csharp
var window = new Window("Letters")
{
    TitleBar = new TitleBar
    {
        Icon = new Icon(Icons.Message),
        Subtitle = "Inbox",
        Content = new SearchBox { Name = "Search", Width = 140 },
    },
    Content = new TextBlock("Drag the window by its title."),
};
```

- Commands of a view inside of the window: [Tool bar](tool-bar.md)
- The menus of the app: [Menu bar](menu-bar.md)

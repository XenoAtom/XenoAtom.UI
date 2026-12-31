---
title: "Menu bar"
layout: control
---
<!-- given:
void Save() { }
void ExportPicture() { }
void ShowAbout() { }
-->
```csharp
var save = new Command("Save", Save) { Gesture = KeyGesture.Primary(Key.S) };
var bar = new MenuBar(
    new MenuBarItem("File",
        new MenuItem(save),
        new MenuItem("Export", new MenuItem("Picture", ExportPicture))),
    new MenuBarItem("Help", new MenuItem("About", ShowAbout)));
```

- The commands that are used most: [Tool bar](tool-bar.md)
- One menu at a button: [Menu](menu.md)

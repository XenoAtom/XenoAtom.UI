---
title: "Drag and drop"
layout: control
---
<!-- given:
BindableList<string> songs = [];
-->
```csharp
var list = new ListView<string, string>(songs, static song => song,
    static song => new TextBlock(() => song.Value)) { Name = "Tonight" }
    .CanMoveItems()
    .DragItems(static items => new DragData(string.Join('\n', items)));

var player = new Plate(new TextBlock("Drop a song here"))
    .Drop((DropEvent _, string song) => songs.Add(song));
```

- A place that waits for files, and says so: [Drop zone](drop-zone.md)
- Rows of a list that change places: it has this itself: [List](list.md)
- Panes that go to another place of the window: [Dock view](dock-view.md)

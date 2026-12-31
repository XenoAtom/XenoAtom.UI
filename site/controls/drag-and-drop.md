---
title: "Drag and drop"
layout: control
---
```csharp
BindableList<string> songs = ["Low tide", "Harbor", "Rain"];
var playing = new State<string>("Drop a song here");

var list = new ListView<string, string>(songs, static song => song,
    static song => new TextBlock(() => song.Value)) { Name = "Tonight" }
    .CanMoveItems()
    .DragItems(static items => new DragData(string.Join('\n', items)));

var player = new Plate(new TextBlock(() => playing.Value))
    .Drop((DropEvent _, string song) => playing.Value = $"Playing {song}");
```

- A place that waits for files, and says so: [Drop zone](drop-zone.md)
- Rows of a list that change places: it has this itself: [List](list.md)
- Panes that go to another place of the window: [Dock view](dock-view.md)

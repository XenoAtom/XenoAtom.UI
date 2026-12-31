---
title: "Navigation list"
layout: control
---
```csharp
var open = new State<string>("Inbox");
var folders = new NavigationList<string>(open, "Inbox", "Sent", "Trash")
{
    Name = "Folders",
    ItemIcon = static folder => folder == "Trash" ? Icons.Trash : Icons.Inbox,
    ItemNumber = static folder => folder == "Inbox" ? 3 : null,
};
var title = new TextBlock(() => open.Value).Kind(TextKind.Title);
```

- Documents that somebody opens and closes: [Tab view](tab-view.md)
- Places in places, many levels deep: [Tree](tree.md)
- Two to five views of the same thing: [Segmented control](segmented-control.md)

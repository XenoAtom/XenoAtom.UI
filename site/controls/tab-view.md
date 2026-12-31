---
title: "Tab view"
layout: control
---
```csharp
var text = new State<string>("");
var note = new Tab("Note", () => new TextBox { Name = "Note" }.Text(text))
    .IsChanged(() => text.Value.Length > 0);
note.Closing += e =>
{
    e.IsCanceled = note.IsChanged;
    return ValueTask.CompletedTask;
};

var tabs = new TabView();
tabs.Add(note);
tabs.NewTabCommand = new Command("New note", () => tabs.Add(new Tab("Another", "Empty")));
```

- The places of an app: [Navigation list](navigation-list.md)
- Tools around the documents, and panes to drag: [Dock view](dock-view.md)
- Two to five views of the same thing: [Segmented control](segmented-control.md)

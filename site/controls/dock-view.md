---
title: "Dock view"
layout: control
---
```csharp
var dock = new DockView(static key => key.Name switch
{
    "files" => new DockPane("Files", static () => new TextBlock("The files")),
    "output" => new DockPane("Output", static () => new TextBlock("The output")),
    _ => new DockPane(key.Name, static () => new TextArea()) { IsDocument = true },
})
{
    Layout = new DockLayout(new DockGroup("Notes", "Plan"))
        .WithTools(DockSide.Left, new DockGroup("files"), 200)
        .WithTools(DockSide.Bottom, new DockGroup("output"), 120),
};
```

- Two parts that keep their places: [Splitter](splitter.md)
- Only documents, without tools around them: [Tab view](tab-view.md)

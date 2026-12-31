---
title: "Breadcrumb"
layout: control
---
```csharp
var folder = new State<string?>("/Projects/Drawing/fonts");
var path = new Breadcrumb<string>(folder,
    static path => path == "/" ? null : Path.GetDirectoryName(path),
    static path => path == "/" ? "Disk" : Path.GetFileName(path)) { Name = "Folder" };
var text = new TextBlock(() => folder.Value ?? "");
```

- The places stand beside the view all the time: [Navigation list](navigation-list.md)
- All folders at once: [Tree](tree.md)

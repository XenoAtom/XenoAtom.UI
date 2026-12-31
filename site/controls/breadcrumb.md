---
title: "Breadcrumb"
layout: control
---
```csharp
var folder = new State<string?>("/Projects/Drawing/fonts");
var path = new Breadcrumb<string>(folder,
    static path => path == "/" ? null : Parent(path),
    static path => path == "/" ? "Disk" : path[(path.LastIndexOf('/') + 1)..]);
var text = new TextBlock(() => folder.Value ?? "");

static string Parent(string path) => path[..Math.Max(1, path.LastIndexOf('/'))];
```

- The places stand beside the view all the time: [Navigation list](navigation-list.md)
- All folders at once: [Tree](tree.md)

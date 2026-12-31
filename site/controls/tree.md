---
title: "Tree"
layout: control
---
```csharp
BindableList<Folder> folders =
    [new("Projects", [new("Drawing", []), new("Tideline", [])]), new("Trash", [])];
var tree = new TreeView<Folder, string>(folders, static folder => folder.Name,
    static folder => folder.Children)
{
    Name = "Folders",
    ItemText = static folder => folder.Name,
    ItemIcon = static _ => Icons.Folder,
};

sealed record Folder(string Name, BindableList<Folder> Children);
```

- One level only: [List](list.md)
- The places of an app: [Navigation list](navigation-list.md)

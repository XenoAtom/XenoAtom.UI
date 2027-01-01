---
title: "Tree grid"
layout: control
---
```csharp
BindableList<Folder> folders =
[
    new("Projects", 1_310, [new("Drawing", 870, []), new("Tideline", 440, [])]),
    new("Trash", 12, []),
];
var grid = new DataGrid<Folder, string>(folders, static folder => folder.Name,
    static folder => folder.Children)
{
    Name = "Folders",
    Columns =
    {
        new TextColumn<Folder>("Name", static folder => folder.Name)
            { Icon = static _ => Icons.Folder, Width = Track.Share(1) },
        new NumberColumn<Folder, int>("Size", static folder => folder.Size) { Unit = "MB" },
    },
};

sealed record Folder(string Name, int Size, BindableList<Folder> Children);
```

- Rows without others in them: [Data grid](data-grid.md)
- One text in each row: [Tree](tree.md)

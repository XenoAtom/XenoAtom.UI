---
title: "List"
layout: control
---
```csharp
var takes = new BindableList<int>(Enumerable.Range(1, 5000));
var selected = new ItemSelection<int>();
var list = new ListView<int, int>(takes, static take => take)
{
    ItemContent = static (take, _) => new TextBlock(() => $"Take {take.Value}"),
    Name = "Takes",
    ItemText = static take => $"Take {take}",
    SelectionMode = SelectionMode.Several,
    Selection = selected,
    Height = 220,
};
```

- Columns to compare and to sort: [Data grid](data-grid.md)
- Pictures beside each other: [Tiles](tiles.md)
- Items with others in them: [Tree](tree.md)
- A check box for each: [Selection list](selection-list.md)

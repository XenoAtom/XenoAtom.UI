---
title: "Cell grid"
layout: control
---
```csharp
var products = CellSource.Create(rows: 1_000_000, columns: 1_000,
    static cell => ((cell.Row + 1L) * (cell.Column + 1)).ToString("N0"));

var grid = new CellGrid(products)
{
    Name = "Products",
    Frozen = new CellPanes(Rows: 1, Columns: 1),
    Height = 280,
};
```

- Rows that are items, to sort and to choose: [Data grid](data-grid.md)
- Items with others inside, as in a tree data grid: [Tree grid](tree-grid.md)
- A few controls in rows and columns: [Grid](grid.md)

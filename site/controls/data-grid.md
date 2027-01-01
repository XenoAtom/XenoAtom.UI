---
title: "Data grid"
layout: control
---
```csharp
BindableList<Service> services = [new("network", 15.2, true), new("printing", 36.5, false)];
var grid = new DataGrid<Service, string>(services, static service => service.Name)
{
    Name = "Services",
    Columns =
    {
        new TextColumn<Service>("Name", static service => service.Name),
        new NumberColumn<Service, double>("Memory", static service => service.Memory)
            { Unit = "MiB" },
        new CheckColumn<Service>("Auto", static service => service.StartsAlone),
    },
    Height = 280,
};

sealed record Service(string Name, double Memory, bool StartsAlone);
```

- One text in each row: [List](list.md)
- Names and values of one object: [Property grid](property-grid.md)
- Cells as in a spreadsheet: [Cell grid](cell-grid.md)
- A few cells that never change: [Grid](grid.md)

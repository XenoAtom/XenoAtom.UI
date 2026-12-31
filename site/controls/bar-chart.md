---
title: "Bar chart"
layout: control
---
```csharp
BindableList<Folder> folders =
    [new("Pictures", 184.2), new("Projects", 38.9), new("Mail", 21.7)];
var chart = new BarChart<Folder>(folders, static folder => folder.Name)
{
    Name = "Room on the disk",
    IsHorizontal = true,
    Values = BarValues.Bars,
    ValueAxis = { Unit = "GB" },
    Series = { new BarSeries<Folder>("size", static folder => folder.Size) },
};

sealed record Folder(string Name, double Size);
```

- Values that go on with the time: [Line chart](line-chart.md)
- One level against its limit: [Meter](meter.md)

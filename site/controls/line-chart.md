---
title: "Line chart"
layout: control
---
```csharp
var data = new ChartData();
data.Fill(start: 0, step: 1, [24, 31, 28, 45, 38]);
var chart = new LineChart
{
    Name = "Time of an answer",
    Height = 190,
    ValueAxis = { Unit = "ms" },
    Limits = { new ChartLimit("Too slow", 250) },
    Series = { new LineSeries("median", data) },
};
```

- To compare a few things: [Bar chart](bar-chart.md)
- A curve without axes in a row: [Sparkline](sparkline.md)
- A signal that comes all the time: [Scope](scope.md)

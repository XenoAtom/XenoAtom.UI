---
title: "Sparkline"
layout: control
---
```csharp
var load = new LiveHistory(TimeSpan.FromSeconds(1), 40);
load.Fill([12, 18, 40, 33, 51, 47]);
var row = new HStack(
    new TextBlock("Search").Grow(1),
    new Sparkline { Name = "Search", History = load, Minimum = 0, Maximum = 100 },
    new TextBlock(() => $"{load.Value:0} %")).Spacing(12);
```

- Somebody wants to read values from it: [Line chart](line-chart.md)
- Many values each second: [Scope](scope.md)
- Only the present value matters: [Meter](meter.md)

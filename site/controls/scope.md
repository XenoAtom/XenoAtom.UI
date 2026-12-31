---
title: "Scope"
layout: control
---
```csharp
// The last 60 values, five in each second
var load = new LiveHistory(TimeSpan.FromMilliseconds(200), 60);
var scope = new Scope
{
    Name = "Processor",
    History = load,
    Maximum = 100,
    Unit = "%",
    Height = 96,
};
load.Add(48); // From a timer of your app
```

- The past matters, with an axis and its values: [Line chart](line-chart.md)
- A small curve in a row: [Sparkline](sparkline.md)

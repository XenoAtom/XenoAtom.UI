---
title: "Gauge"
layout: control
---
```csharp
var memory = new State<double>(12.4);
var gauge = new Gauge
{
    Name = "Memory in use",
    Maximum = 32,
    Unit = "GiB",
    CautionFrom = 24,
    FaultFrom = 29,
    MarkDistance = 8,
    Width = 180,
}.Value(memory);
```

- A bar has more room, or many of them stand below each other: [Meter](meter.md)
- The person changes the value: [Dial](dial.md)
- How the value was before: [Line chart](line-chart.md)

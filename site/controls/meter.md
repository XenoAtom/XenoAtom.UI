---
title: "Meter"
layout: control
---
```csharp
var memory = new State<double>(12.4);
var meter = new Meter
{
    Name = "Memory",
    Maximum = 32,
    Unit = "GiB",
    CautionFrom = 24,
    FaultFrom = 29,
}.Value(memory);
```

- How far some work is: [Progress bar](progress-bar.md)
- The number is what matters, or a dashboard: [Gauge](gauge.md)
- The person changes the value: [Slider](slider.md)

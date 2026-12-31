---
title: "Dial"
layout: control
---
```csharp
var gain = new State<double>(-6);
var dial = new Dial(gain)
{
    Name = "Gain",
    Minimum = -60,
    Maximum = 12,
    Step = .5,
    DefaultValue = 0, // A double click goes back to it
};
var text = new TextBlock(() => $"{gain.Value:0.0} dB");
```

- There is room, and the hand wants a long way: [Slider](slider.md)
- The person knows the digits: [Number box](number-box.md)
- Only the app changes the value: [Gauge](gauge.md)

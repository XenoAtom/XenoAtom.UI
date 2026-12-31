---
title: "Masked input"
layout: control
---
```csharp
var serial = new State<string>("");
var field = new MaskedInput(">AAAA-AAAA-AAAA") { Name = "Serial number" }.Text(serial);
var add = new Button("Add the printer").Primary()
    .IsEnabled(() => field.IsComplete);
```

- Any text: [Text box](text-box.md)
- A number to calculate with: [Number box](number-box.md)
- A date or a time: [Date picker](date-picker.md) or [Time picker](time-picker.md)

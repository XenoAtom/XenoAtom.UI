---
title: "Radio group"
layout: control
---
```csharp
var update = new State<string>("ask");
var updates = new RadioGroup<string>(
    update,
    new RadioButton<string>("night", "Install at night", "When nobody uses the computer"),
    new RadioButton<string>("ask", "Ask me"),
    new RadioButton<string>("never", "Never")) { Name = "Updates", Spacing = 8 };
```

- More than five, or little room: [Select](select.md)
- One or two words each, and it counts at once: [Segmented control](segmented-control.md)
- Several may be chosen: [Selection list](selection-list.md)

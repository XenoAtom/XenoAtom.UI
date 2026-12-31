---
title: "Progress bar"
layout: control
---
```csharp
var copied = new State<int>(3);
var bar = new ProgressBar { Name = "Copying files" }.Value(() => copied.Value / 10d);

// Without a value it says that something goes on
var waiting = new ProgressBar { Name = "Connecting" };
```

- A level that goes up and down: [Meter](meter.md)
- A moment, without a known end: [Spinner](spinner.md)
- Several works, each with a button that cancels it: [Task list](task-list.md)

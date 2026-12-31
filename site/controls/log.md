---
title: "Log"
layout: control
---
```csharp
var log = new LogDocument();
var view = new LogView(log) { Name = "Build", Height = 200 };

// From each thread
log.Add(LogSeverity.Info, "14 projects are up to date");
log.Add(LogSeverity.Error, "Tide.cs(12): a value is missing");
```

- Items that somebody opens or moves: [List](list.md)
- A text to change: [Code editor](code-editor.md)

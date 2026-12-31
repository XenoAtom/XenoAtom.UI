---
title: "Tool bar"
layout: control
---
<!-- given:
void Write() { }
void Undo() { }
void Find() { }
-->
```csharp
var write = new Command("Write", Write) { Icon = Icons.Edit };
var undo = new Command("Undo", Undo) { Icon = Icons.Undo };
var find = new Command("Find", Find) { Icon = Icons.Search };

// Two groups. What has no room goes into a menu at the end
var bar = new ToolBar([write, undo], [find]);
```

- All commands of the app: [Menu bar](menu-bar.md)
- States and measured values: [Status bar](status-bar.md)

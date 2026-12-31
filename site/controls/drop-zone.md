---
title: "Drop zone"
layout: control
---
```csharp
var names = new BindableList<string>();
var zone = new DropZone("Drop files to send them") { Hint = "Of any kind", Height = 200 }
    .TakeFiles(files =>
    {
        foreach (var file in files)
        {
            names.Add(file.Name);
        }
    });
```

- Rows, tiles or other things that move inside the app: [Drag and drop](drag-and-drop.md)

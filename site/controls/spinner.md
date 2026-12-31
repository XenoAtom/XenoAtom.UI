---
title: "Spinner"
layout: control
---
```csharp
var row = new HStack(new Spinner(), "Reading 214 packages").Spacing(8);

// Another look, and larger
var ripple = new Spinner { Look = SpinnerLooks.Ripple, Height = 56 };
```

- The app knows how far it is: [Progress bar](progress-bar.md)
- It takes long, and somebody may cancel it: [Task list](task-list.md)

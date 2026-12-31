---
title: User guide
---
# User guide

XenoAtom.UI builds desktop apps in C#. You write a tree of controls once, and values flow into it.

```csharp
var count = new State<int>(0);
var view = new VStack(
    new TextBlock(() => $"Clicked {count.Value} times"),
    new Button("Click").Primary().Click(() => count.Value++)).Spacing(12);
```

## What a page can have

> [!NOTE]
> This page is a placeholder for the look of the guide.

| Column | Another one |
| :--- | :--- |
| `State<T>` | A value that wakes who has read it |
| <kbd>Ctrl</kbd>+<kbd>K</kbd> | All commands |

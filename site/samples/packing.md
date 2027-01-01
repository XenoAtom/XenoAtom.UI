---
title: "Packing"
layout: sample
---
## What to try

- Write a thing into the field and press <kbd>Enter</kbd>.
- Tick off some things, and choose *To pack*.
- Remove one, and press *Undo* in the message.

## The data knows no window

An item is a class with a property that others can follow. `[Bindable]` is all that it needs:

<!-- file: samples/Packing/PackingList.cs -->
```csharp
public sealed partial class PackingItem(string name)
{
    public string Name { get; } = name;

    [Bindable]
    public partial bool IsPacked { get; set; }
}
```

The text and the bar at the top read it, and change with it:

<!-- file: samples/Packing/MainWindow.cs -->
```csharp
new TextBlock(() => $"{list.PackedCount} of {list.Items.Count} packed")
    .Kind(TextKind.Headline),
new ProgressBar()
    .Name("Packed")
    .Value(() => (double)list.PackedCount / Math.Max(1, list.Items.Count)),
```

## Remove first, and offer to undo

The app does not ask before it removes something. It says what has happened, with a way back:

<!-- file: samples/Packing/MainWindow.cs -->
```csharp
var index = list.Items.IndexOf(item);
list.Items.RemoveAt(index);
var undo = new Command("Undo",
    () => list.Items.Insert(Math.Min(index, list.Items.Count), item));
Toast.Show(owner, $"{item.Name} removed", undo);
```

## Read more

- [Build this app step by step](../docs/small-app.md), with its tests
- [State and data binding](../docs/values.md)
- [Dialogs, tooltips and toasts](../docs/dialogs.md)

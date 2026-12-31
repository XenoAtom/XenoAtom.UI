---
title: A small app, step by step
---

# A small app, step by step

You build a packing list: things to check off, a field to add more, and an undo for what was removed. It shows how the parts of an app fit together.

![A window with 2 of 6 packed, a bar, a list with check boxes, and a field to add something](../img/shots/small-app-dark.webp)

The finished code is the sample [`Packing`](https://github.com/XenoAtom/XenoAtom.UI/tree/main/samples/Packing). To write it yourself, begin with `dotnet new xenoui --empty -n Packing`.

## What the app knows

Begin with the data, in `PackingList.cs`. It knows nothing of a window:

<!-- file: samples/Packing/PackingList.cs -->
```csharp
public sealed partial class PackingItem(string name)
{
    public string Name { get; } = name;

    [Bindable]
    public partial bool IsPacked { get; set; }
}
```

`[Bindable]` makes a property that tells who reads it when it changes. The property and its class have to be `partial`, because a generator writes the rest.

A `BindableList` does the same for items that come and go:

<!-- file: samples/Packing/PackingList.cs -->
```csharp
public BindableList<PackingItem> Items { get; } = [];

public int PackedCount => Items.Count(static item => item.IsPacked);
```

`PackedCount` is plain C#. It is still up to date on the screen, because it reads values that tell of a change.

## A row for each item

`ForEach` makes a visual for each item. Now you are in `MainWindow.cs`:

<!-- file: samples/Packing/MainWindow.cs -->
```csharp
var showsAll = new State<bool>(true);
var rows = new ForEach<PackingItem, PackingItem>(
    () => list.Items.Where(item => showsAll.Value || !item.IsPacked),
    static item => item,
    item => CreateRow(list, item.Value));
```

- **The first function** says which items to show. It reads `showsAll`, the list and `IsPacked`, and runs again after a change of any of them.
- **The second one** gives the key: what makes an item different from all others. Here it is the item itself.
- **The third one** makes the row. It runs once for each item, and the row stays as long as the item is shown.

A row is a check box and a button:

<!-- file: samples/Packing/MainWindow.cs -->
```csharp
private static Visual CreateRow(PackingList list, PackingItem item)
{
    var remove = new Command($"Remove {item.Name}", () => Remove(list, item))
    {
        Icon = Icons.Trash,
    };
    return new HStack(
        new CheckBox(item.Name).IsOn(item.Bind.IsPacked).Grow(1),
        Button.IconOnly(remove).Kind(ButtonKind.Quiet));
}
```

`item.Bind.IsPacked` ties the check box to the property, in both directions: a click changes the item, and a change of the item moves the check. `Grow(1)` gives the check box all the room that the button leaves.

## The top of the window

<!-- file: samples/Packing/MainWindow.cs -->
```csharp
private static Visual CreateHead(PackingList list, State<bool> showsAll) => new VStack(
    new TextBlock(() => $"{list.PackedCount} of {list.Items.Count} packed")
        .Kind(TextKind.Headline),
    new ProgressBar()
        .Name("Packed")
        .Value(() => (double)list.PackedCount / Math.Max(1, list.Items.Count)),
    new SegmentedControl<bool>(showsAll, static all => all ? "All" : "To pack", true, false)
        .Name("Show"))
    .Spacing(12)
    .Padding(16);
```

Three controls read the same data, and none knows of the others. The `SegmentedControl` writes `showsAll`, which the rows read. That is the whole filter.

The `Name` is what a screen reader says for a control without a text. Tests use it too.

## Add something

What the app can do is a `Command`. A button and a key can both run it:

<!-- file: samples/Packing/MainWindow.cs -->
```csharp
var name = new State<string>("");
var add = new Command("Add", () =>
{
    list.Items.Add(new PackingItem(name.Value.Trim()));
    name.Value = "";
})
{
    Gesture = new KeyGesture(Key.Enter),
    CanExecute = () => name.Value.Trim() != "",
};
var field = new TextBox().Name("New item").Placeholder("What else?").Text(name).Grow(1);
field.Commands.Add(add);
```

<kbd>Enter</kbd> works while the keyboard is in the field, because the command belongs to the field. `CanExecute` turns the button off while the field is empty.

## Remove something, and take it back

<!-- file: samples/Packing/MainWindow.cs -->
```csharp
private static void Remove(PackingList list, PackingItem item)
{
    var index = list.Items.IndexOf(item);
    list.Items.RemoveAt(index);
    var undo = new Command("Undo",
        () => list.Items.Insert(Math.Min(index, list.Items.Count), item));
    Toast.Show(Application.Current.Windows[0], $"{item.Name} is gone", undo);
}
```

A `Toast` is a short message in the corner of the window. This is kinder than a question before each removal.

## Put it together

`EdgeLayout` has bars at the edges, and gives the rest to the center:

<!-- file: samples/Packing/MainWindow.cs -->
```csharp
return new Window("Packing list")
{
    Width = 420,
    Height = 560,
    Content = new EdgeLayout()
        .Top(CreateHead(list, showsAll))
        .Bottom(new HStack(field, new Button(add).Primary()).Spacing(8).Padding(16))
        .Center(new ScrollViewer(rows.Margin(new InsetsF64(16, 0)))),
};
```

`Program.cs` makes the list and hands it to the window:

<!-- file: samples/Packing/Program.cs -->
```csharp
var list = new PackingList(
    "Passport", "Train tickets", "Rain jacket",
    "Hiking boots", "Phone charger", "Sunscreen");
Application.Run(Desktop.Default, () => MainWindow.Create(list));
```

## Test it

A test uses the window as a person does:

<!-- file: src/XenoAtom.UI.Docs.Tests/PackingTests.cs -->
```csharp
[TestMethod]
public void AnItem_IsAdded_WithEnter()
{
    var list = new PackingList("Passport");
    using var app = new TestApplication(() => MainWindow.Create(list));

    app.Find(Role.TextBox, "New item").Click();
    app.Type("Camera");
    app.PressKey(Key.Enter);
    app.Find(Role.CheckBox, "Camera").Click();

    Assert.IsTrue(app.Exists(Role.Text, "1 of 2 packed"));
}
```

## Next step

The app works, and you have used most ideas of the framework once. The next pages explain them, beginning with [The tree is built once](tree.md).

---
title: A small app, step by step
---

# A small app, step by step

You build a packing list: check things off, add more, and undo a removal. It shows how the parts of an app fit together.

![A window with 2 of 6 packed, a bar, a list with check boxes, and a field to add something](../img/shots/small-app-light.webp)

The finished code is the sample [`Packing`](https://github.com/XenoAtom/XenoAtom.UI/tree/main/samples/Packing). To write it yourself, start with `dotnet new xenoui --empty -n Packing`.

## The data

Start with the data, in `PackingList.cs`. It does not know about windows:

<!-- file: samples/Packing/PackingList.cs -->
```csharp
public sealed partial class PackingItem(string name)
{
    public string Name { get; } = name;

    [Bindable]
    public partial bool IsPacked { get; set; }
}
```

`[Bindable]` makes a property that notifies its readers when it changes. The property and its class must be `partial`, because a C# source generator writes the rest.

A `BindableList` does the same for items that come and go:

<!-- file: samples/Packing/PackingList.cs -->
```csharp
public sealed class PackingList
{
    public PackingList(params ReadOnlySpan<string> names)
    {
        foreach (var name in names)
        {
            Items.Add(new PackingItem(name));
        }
    }

    public BindableList<PackingItem> Items { get; } = [];

    public int PackedCount => Items.Count(static item => item.IsPacked);
}
```

`PackedCount` is a normal property. It still stays up to date on the screen, because the values it reads report their changes.

## A row for each item

The window needs the list, so change the method in `MainWindow.cs` to `Create(PackingList list)`. Everything from here on goes into this class.

`ForEach` creates a row for each item. This is the start of `Create`:

<!-- file: samples/Packing/MainWindow.cs -->
```csharp
var showsAll = new State<bool>(true);
var rows = new ForEach<PackingItem, PackingItem>(
    () => list.Items.Where(item => showsAll.Value || !item.IsPacked),
    static item => item,
    item => CreateRow(list, item.Value));
```

- **The first function** returns the items to show. It reads `showsAll` and the list, and `IsPacked` when it has to filter. It runs again when one that it has read changes.
- **The second** returns the key that identifies an item. Here, it is the item itself.
- **The third** creates the row. It runs once per item, and the row stays as long as the item is shown.

A row has a check box and a button:

<!-- file: samples/Packing/MainWindow.cs -->
```csharp
private static Visual CreateRow(PackingList list, PackingItem item)
{
    var check = new CheckBox(item.Name).IsOn(item.Bind.IsPacked).Grow(1);
    var remove = new Command($"Remove {item.Name}", () => Remove(check, list, item))
    {
        Icon = Icons.Trash,
    };
    return new HStack(check, Button.IconOnly(remove).Kind(ButtonKind.Quiet));
}
```

`item.Bind.IsPacked` binds the check box to the property in both directions: a click changes the item, and changing the item updates the check box. `Grow(1)` gives the check box all the space the button does not need.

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

These controls share the same data and do not know about each other. The `SegmentedControl` writes `showsAll`, and the rows read it. That is the whole filter.

`Name` is what a screen reader says for a control that has no text. Tests use it too.

## Add an item

An action of the app is a `Command`. A button and a key can both run it. This continues `Create`:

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

The command belongs to the field, so <kbd>Enter</kbd> works while the field has the focus. `CanExecute` disables the button while the field is empty.

## Remove an item, with undo

<!-- file: samples/Packing/MainWindow.cs -->
```csharp
private static void Remove(Visual owner, PackingList list, PackingItem item)
{
    var index = list.Items.IndexOf(item);
    list.Items.RemoveAt(index);
    var undo = new Command("Undo",
        () => list.Items.Insert(Math.Min(index, list.Items.Count), item));
    Toast.Show(owner, $"{item.Name} removed", undo);
}
```

A `Toast` is a short message in the corner of the window. Its owner is any visual in that window: here, the check box of the row. An undo is friendlier than a confirmation before every removal.

## Put it together

`EdgeLayout` places bars at the edges and gives the rest to the center. This is the end of `Create`:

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

`Program.cs` creates the list and passes it to the window:

<!-- file: samples/Packing/Program.cs -->
```csharp
var list = new PackingList(
    "Passport", "Train tickets", "Rain jacket",
    "Hiking boots", "Phone charger", "Sunscreen");
Application.Run(Desktop.Default, () => MainWindow.Create(list));
```

## Test it

A test uses the window like a person does:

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

The app works, and you have already used most ideas of the framework. The next pages explain them, starting with [The tree is built once](tree.md).

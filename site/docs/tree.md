---
title: The tree is built once
---

# The tree is built once

Your code builds the window once. After that, only values change, and the parts that read them update.

<!-- given:
List<string> log = [];
-->

```csharp
Window CreateWindow()
{
    log.Add("The window is built");
    var count = new State<int>(0);
    return new Window("Counter")
    {
        Content = new VStack(
            new TextBlock(() =>
            {
                log.Add("The text is made");
                return $"Clicked {count.Value} times";
            }),
            new Button("Click").Click(() => count.Value++)),
    };
}
```

Click three times and look at the log. "The window is built" appears once. "The text is made" appears four times: at the start, and after each click. Neither the window nor the button is built again.

## Visuals

Everything in a window is a **visual**: a text, a button, a panel that arranges other visuals, and the window itself. A visual is an object that you create with `new`, and it stays the same object until you remove it.

So you can keep one in a variable and use it later:

```csharp
var name = new TextBox { Name = "Name" };
var clear = new Button("Clear").Click(() =>
{
    name.Text = "";
    name.Focus();
});
```

A visual can only be in one place. To show the same thing twice, create two visuals that read the same value.

## Two ways to set a property

These two lines create the same button:

```csharp
var a = new Button("Save") { IsEnabled = false, Margin = new InsetsF64(8) };
var b = new Button("Save").IsEnabled(false).Margin(new InsetsF64(8));
```

Most properties also have a method with the same name, which returns the visual. The method also accepts a function or a `State`, so use it for a value that changes:

```csharp
var isReady = new State<bool>(false);
var c = new Button("Save").IsEnabled(isReady);
```

## Adding and removing visuals

A function can change a text or a color, but it cannot add a button. These visuals can:

| Visual | Shows |
| :--- | :--- |
| `If` | One thing or another |
| `ForEach` | One visual for each item of a list |
| `ComputedVisual` | What your function returns. It creates this part again after each change |
| `ListView` | A long list. Only the items in view and a few around them have visuals |

```csharp
var isOpen = new State<bool>(false);
var panel = new VStack(
    new CheckBox("More options").IsOn(isOpen),
    new If(isOpen, () => new Slider { Name = "Quality" }));
```

## Split a window into components

When the code of a window gets long, split it into methods that return a `Visual`. When a part has properties of its own, make it a class. A `Component` is a visual made of other visuals:

```csharp
public sealed partial class Rating : Component
{
    [Bindable]
    public partial int Stars { get; set; }

    protected override Visual Build() => new HStack(
        new Button("−").Click(() => Stars--).IsEnabled(() => Stars > 0),
        new TextBlock(() => $"{Stars} of 5"),
        new Button("+").Click(() => Stars++).IsEnabled(() => Stars < 5)).Spacing(8);
}
```

`Build` also runs once. From the outside, it is a visual like any other: `new Rating().Stars(3)`.

## If you know other frameworks

In React, SwiftUI or Compose, a change runs the function that describes a view again, and the framework compares the result with the last one. Here, a change only runs the functions that read the value. There is no new description of the view to compare.

So you do not have to think about how often your view code runs, and a visual that you keep, such as the `TextBox` above, stays valid. The exceptions are the visuals in the table: `ForEach` compares keys to find what was added or removed, and `ComputedVisual` creates its part again.

## Next step

[Values that flow](values.md) covers all kinds of values, and three mistakes everybody makes once.

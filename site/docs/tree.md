---
title: The tree is built once
---

# The tree is built once

Your code builds the window one time. After that, values change, and the parts that read them follow.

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

Click three times, and look at the log. "The window is built" is there once. "The text is made" is there four times: at the start, and after each click. The button was not looked at again, because nothing that it shows has changed.

## Visuals

Each part of a window is a **visual**: a text, a button, a panel that arranges others, and the window itself. A visual is an object that you create with `new`, and it stays the same object until you take it out.

So you can keep one in a variable and use it later:

```csharp
var name = new TextBox { Name = "Name" };
var clear = new Button("Clear").Click(() =>
{
    name.Text = "";
    name.Focus();
});
```

A visual has one place. To show the same thing twice, create two visuals and let both read the same value.

## Two ways to set a property

These two make the same button:

```csharp
var a = new Button("Save") { IsEnabled = false, Margin = new InsetsF64(8) };
var b = new Button("Save").IsEnabled(false).Margin(new InsetsF64(8));
```

Each property also has a method with its name, which returns the visual. Only the method takes a function or a `State`, so it is the one for what changes:

```csharp
var isReady = new State<bool>(false);
var c = new Button("Save").IsEnabled(isReady);
```

## When the parts themselves change

A function can change a text or a color, but it cannot add a button. Four visuals do that:

| Visual | What it shows |
| :--- | :--- |
| `If` | Something, or something else |
| `ForEach` | One visual for each item of a list |
| `ComputedVisual` | What your function returns, made again after each change |
| `ListView` | A very long list, with visuals only for what can be seen |

```csharp
var isOpen = new State<bool>(false);
var panel = new VStack(
    new CheckBox("More options").IsOn(isOpen),
    new If(isOpen, () => new Slider { Name = "Quality" }));
```

## Give a part a name

When a window gets long, cut it into methods that return a `Visual`. When a part has values of its own, make it a class. A `Component` is a visual that is made of others:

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

`Build` runs once too. From outside, it is a visual like all others: `new Rating().Stars(3)`.

## If you know other frameworks

In React, SwiftUI or Compose, a function describes the window again after each change, and the framework compares. Here nothing is described again and nothing is compared. So you never ask yourself how often your code runs, and an object that you keep, such as the `TextBox` above, stays the right one.

## Next step

[Values that flow](values.md) shows all kinds of values, and the three mistakes that everybody makes once.

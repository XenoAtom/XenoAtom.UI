---
title: State and data binding
---

# State and data binding

Change a value, and everything on the screen that reads it updates. You do not tell a control to refresh.

<!-- given:
public sealed record Track(string Title, int Seconds);
static class Settings { public static void Save(string name, double value) { } }
-->

```csharp
var price = new State<double>(20);
var amount = new State<int>(3);
var total = new Computed<double>(() => price.Value * amount.Value);

var form = new Form(
    new Field("Price", new Slider(price) { Maximum = 100 }),
    new Field("Amount", new NumberBox<int>(amount) { Minimum = 1 }),
    new Field("Together", new TextBlock(() => $"{total.Value:0.00}")));
```

![A slider, a number field, and the total 60.00](../img/shots/values-light.webp)

Move the slider, and the text shows the new total in the next frame. The number field stays as it is, because it does not read the price.

## Which one do I use?

| You have | Use |
| :--- | :--- |
| A single value in a view, such as whether a panel is open | `State<T>` |
| A value calculated from others | `Computed<T>`, or a method that reads them |
| Items that are added and removed | `BindableList<T>` |
| A class of your app | Properties with `[Bindable]` |
| A value that another thread updates many times per second | `LiveState<T>` |
| A value that takes time to load | `AsyncState<T>` |

## Read in a function

A control follows a value when you pass it the value itself, or a function that reads it:

```csharp
var name = new State<string>("Ada");

new TextBox().Text(name);                       // two-way: the user edits name
new TextBlock(() => $"Hello {name.Value}");     // one-way
new Button("Go").IsEnabled(() => name.Value != "");
```

Pass the `State` to a control that edits it. Pass a function to a control that only shows it.

The framework records which values a function reads, each time it runs. So a function with an `if` works too.

## Your own classes

```csharp
public sealed partial class Player
{
    [Bindable]
    public partial double Volume { get; set; } = 50;

    [Bindable]
    public partial bool IsMuted { get; set; }

    public BindableList<Track> Queue { get; } = [];

    public int SecondsLeft => Queue.Sum(static track => track.Seconds);
}
```

The class needs no base class and does not know about windows, so you can test it on its own. For each `[Bindable]` property, `Bind` has a binding that a control can edit:

```csharp
var player = new Player();
var mute = new Switch("Mute").IsOn(player.Bind.IsMuted);
var volume = new Slider(player.Bind.Volume) { Name = "Volume", Maximum = 100 }
    .IsEnabled(() => !player.IsMuted);
var left = new TextBlock(() => $"{player.SecondsLeft / 60} min left");
```

`SecondsLeft` is a plain property, and it works too: what counts is what it reads.

## React to a change

Most of the time, a function is enough. To do something else when a value changes, such as saving a setting, use `Watch`:

```csharp
var zoom = new State<double>(1);
var slider = new Slider(zoom) { Name = "Zoom", Minimum = .5, Maximum = 4 };
slider.Watch(() => zoom.Value, zoom => Settings.Save("zoom", zoom));
```

The second function gets the first value, and then each new one, once per frame. It runs as long as the visual is in a window.

Do not load something in there: when two loads overlap, the older one can end last and win. An [`AsyncState<T>`](threads.md) takes care of that.

## Three mistakes

**A text without a function.** The first line creates its text once, and it never changes:

```csharp
var count = new State<int>(0);
new TextBlock($"{count.Value} files");         // always "0 files"
new TextBlock(() => $"{count.Value} files");   // follows count
```

**A change that nobody notices.** A `List<T>` does not report a new item, and a property without `[Bindable]` does not report the change. Use `BindableList<T>` and `[Bindable]`.

**A function that writes.** Functions read, and handlers write. Changing a value that the same function reads throws an exception, because it could run forever.

## Good to know

- Setting a value to what it already is does nothing.
- Ten changes in one handler cause one update of the screen.
- `count.Peek()` reads a value without following it.

## Next step

[The threading model](two-threads.md) explains which thread runs your code, and what to do with slow work.

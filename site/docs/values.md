---
title: Values that flow
---

# Values that flow

You change a value, and everything on the screen that has read it follows. You never tell a control to update.

<!-- given: public sealed record Track(string Title, int Seconds); -->

```csharp
var price = new State<double>(20);
var amount = new State<int>(3);
var total = new Computed<double>(() => price.Value * amount.Value);

var form = new Form(
    new Field("Price", new Slider(price) { Maximum = 100 }),
    new Field("Amount", new NumberBox<int>(amount) { Minimum = 1 }),
    new Field("Together", new TextBlock(() => $"{total.Value:0.00}")));
```

![A slider, a number field, and the total 60.00](../img/shots/values-dark.webp)

Move the slider, and the text shows the new total in the next frame. The number field is left alone, because it has not read the price.

## Which one do I take?

| You have | Take |
| :--- | :--- |
| One value of a view, such as an open panel | `State<T>` |
| A value that comes from others | `Computed<T>`, or a method that reads them |
| Items that come and go | `BindableList<T>` |
| A class of your app | Properties with `[Bindable]` |
| A value from another thread, many times each second | `LiveState<T>` |
| A value that has to be loaded | `AsyncState<T>` |

## Read in a function

A control follows a value when it gets the value itself, or a function that reads it:

```csharp
var name = new State<string>("Ada");

new TextBox().Text(name);                       // both ways: the user writes into name
new TextBlock(() => $"Hello {name.Value}");     // one way
new Button("Go").IsEnabled(() => name.Value != "");
```

Give the `State` to a control that changes it. Give a function to a control that only shows it.

The framework notes which values a function has read. Next time these can be other ones, for example after an `if`.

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

The class needs no base class and knows nothing of a window, so you can test it alone. For each `[Bindable]` property, `Bind` has a binding that a control can write to:

```csharp
var player = new Player();
var mute = new Switch("Mute").IsOn(player.Bind.IsMuted);
var volume = new Slider(player.Bind.Volume) { Name = "Volume", Maximum = 100 }
    .IsEnabled(() => !player.IsMuted);
var left = new TextBlock(() => $"{player.SecondsLeft / 60} min left");
```

`SecondsLeft` is a plain property, and it works: what counts is what it reads.

## Do something after a change

Mostly you do not need this, because a function is enough. To write a file or to load a picture, a visual has `Watch`:

```csharp
var path = new State<string>("notes.txt");
var text = new TextBlock();
text.Watch(() => path.Value, async path => text.Text = await File.ReadAllTextAsync(path));
```

The second function runs at the start and after each new value, as long as the visual is in a window.

## Three mistakes

**A text without a function.** The first one is made once and never changes:

```csharp
var count = new State<int>(0);
new TextBlock($"{count.Value} files");         // always "0 files"
new TextBlock(() => $"{count.Value} files");   // follows count
```

**A change that nobody hears of.** A `List<T>` does not tell that it has a new item, and a property without `[Bindable]` does not tell that it is another one. Take a `BindableList<T>` and `[Bindable]`.

**A function that writes.** A function reads, and a handler writes. A write in a function is an error that you see at once, because it could run for ever.

## Good to know

- Writing the same value again changes nothing.
- Ten changes in one handler are one update of the screen.
- `count.Peek()` reads a value without following it.

## Next step

[Two threads](two-threads.md) tells on which thread all of this happens, and what to do with work that takes long.

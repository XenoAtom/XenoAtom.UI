# State, binding and models

| You have | Use |
| :--- | :--- |
| One value of a view | `State<T>` |
| A value made of others, read often or expensive | `Computed<T>`. Otherwise a method or property that reads them |
| Items that come and go | `BindableList<T>` |
| A class of the app | `[Bindable] public partial` properties |
| A value that another thread writes often | `LiveState<T>`, skill `xenoatom-ui-data` |
| A value that loads | `AsyncState<T>`, see [async-and-errors](async-and-errors.md) |

```csharp
var price = new State<double>(20);
var amount = new State<int>(3);
var total = new Computed<double>(() => price.Value * amount.Value);

new VStack(
    new Slider(price) { Name = "Price", Maximum = 100 },              // edits price
    new NumberBox<int>(amount) { Name = "Amount", Minimum = 1 },      // edits amount
    new TextBlock(() => $"{total.Value:0.00}"),                       // shows
    new Button("Reset").IsEnabled(() => amount.Value != 1).Click(() => amount.Value = 1));
```

- What a function reads is recorded at each run, so an `if` in it is fine.
- Setting an equal value does nothing. Ten changes in one handler are one update of the screen.
- `price.Peek()` reads without following.
- A function that sets what it reads throws.

## A model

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

public sealed record Track(string Title, int Seconds);
```

- The class, all types around it, and the property are `partial`. No base class, no window needed, so a test creates it alone.
- There is no method that the generator calls on a change. Write a method that sets both values, or use `Watch`.
- `SecondsLeft` needs no attribute: what counts is what it reads.
- `player.Bind.Volume` is the two-way binding for a control that edits:

```csharp
var player = new Player();
new VStack(
    new Switch("Mute").IsOn(player.Bind.IsMuted),
    new Slider(player.Bind.Volume) { Name = "Volume", Maximum = 100 }.IsEnabled(() => !player.IsMuted),
    new TextBlock(() => $"{player.SecondsLeft / 60} min left"));
```

- Items are immutable records, or classes with `[Bindable]` properties. Change a record in a list by replacing it: `list[i] = list[i] with { Title = "B" }`. A plain property of an item that changes is not noticed.

## Two-way with a conversion

Keep one state for the field and write the other in a handler, or use a field for the type: `TextBox.For<Guid>()`, `NumberBox<T>`, `DatePicker`. See [forms](forms.md).

## Do something when a value changes

```csharp
slider.Watch(() => zoom.Value, zoom => Settings.Save("zoom", zoom));
```

- `Watch` belongs to a visual and runs while this is in a window. The handler gets the first value too, then each new one that is still there when a frame is made. When the handler itself changes what it watches, it is called again in the same frame.
- It is for saving, logging, calling a method of a control. A value that depends on another is a `Computed<T>`, not a `Watch`.
- Do not load in it: an older load can end last. Use `AsyncState<T>`.

## Names for tools

`new State<int>(0) { Name = "count" }` and a `ToString` of your types are what the inspector and warnings show.

More: <https://xenoatom.github.io/ui/docs/values.md>

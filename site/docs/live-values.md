---
title: Live data
---

# Live data

Show a value that changes all the time as a level or as a moving curve. Any thread can write it.

<!-- given:
sealed record Service(string Name, LiveHistory Load);
BindableList<Service> services = [new("audio", new LiveHistory(TimeSpan.FromMilliseconds(200), 60)), new("network", new LiveHistory(TimeSpan.FromMilliseconds(200), 60))];
-->

```csharp
var memory = new LiveState<double>(0);
var load = new LiveHistory(TimeSpan.FromMilliseconds(200), 60);

// There is no value before the first one arrives
static string Percent(double value) => double.IsNaN(value) ? "–" : $"{value:0} %";

var machine = new VStack(
    new TextBlock(() => $"Memory {memory.Value:0.0} of 32 GiB"),
    new Meter { Name = "Memory", Maximum = 32, Unit = "GiB", CautionFrom = 24 }
        .Value(() => memory.Value),
    new TextBlock(() => $"Processor {Percent(load.Value)}"),
    new Scope { Name = "Processor", Maximum = 100, Unit = "%", Height = 96 }.History(load))
    .Spacing(8);

// On any thread, as often as you like:
memory.Set(12.4);
load.Add(37);
```

![A meter with the memory, and a curve of the processor below it](../img/shots/live-values-light.webp)

There are two kinds of values:

- **`LiveState<T>`** is like a `State<T>` that any thread can `Set`. If it changes a thousand times between two frames, the window only shows the last value.
- **`LiveHistory`** keeps the last values for a curve. This one has 60 values, one every 200 ms, so it shows about 12 seconds. If you add values more often, it stores their average. Before the first one, its `Value` is `double.NaN`. The curve stays empty then, and `Percent` shows a dash.

## Which one do I use?

| You want to show | Use |
| :--- | :--- |
| How much of a limit is used | [`Meter` or `Gauge`](gauges.md) |
| What happened in the last seconds | `Scope` |
| The same, small and in many rows | `Sparkline` |
| A curve with axes to look into | [`LineChart`](charts.md) |
| How far some work is | [`ProgressBar`](gauges.md#progress) |

## A moving curve

A `Scope` moves smoothly with the display, even while your code is busy. If no values arrive, it says so instead of showing an old curve.

```csharp
var isPaused = new State<bool>(false);
var history = new LiveHistory(TimeSpan.FromMilliseconds(50), 200);

var level = new Scope { Name = "Microphone", Minimum = -60, Maximum = 0, Unit = "dB" }
    .History(history)
    .IsPaused(isPaused);
```

`IsPaused` stops the picture so that the user can look at it. The values keep coming, and are there when the pause ends.

Use `Add(double.NaN)` if there is no value at the moment. The curve has a gap where a step has no other value.

## Small curves in a list

```csharp
new ListView<Service, string>(services, static s => s.Name)
{
    ItemContent = static (s, _) => new HStack(
    new TextBlock(() => s.Value.Name).Grow(1),
    new Sparkline { Minimum = 0, Maximum = 100, Unit = "%" }
        .Name(() => s.Value.Name)
        .History(() => s.Value.Load),
    new TextBlock(() => s.Value.Load.Value is >= 0 and var load ? $"{load:0} %" : "–")
    {
        Width = 48,
    }).Spacing(12),
}
```

![Two services, each with a small curve and a percentage](../img/shots/live-values-sparkline-light.webp)

Set `Minimum` and `Maximum`, so that the user can compare the rows. Without them, each curve fills its own height.

## Nothing runs for nothing

A curve that nobody can see draws nothing, for example in a hidden page or a minimized window. When it is visible again, it has the current values.

## Next step

The page [Progress bars, meters and gauges](gauges.md) shows all controls for a level, and how to change their look.

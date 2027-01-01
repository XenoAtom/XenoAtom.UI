# Live data

| The value | Use | Written by |
| :--- | :--- | :--- |
| Only the last one counts | `LiveState<T>`, `.Set(value)` | Any thread, as often as you like |
| A curve of the last seconds | `LiveHistory(interval, count)`, `.Add(value)` | Any thread |
| Points of a chart | `ChartData(capacity)`, `.Add(time, value)` | Any thread |
| Lines of text | `LogDocument`, `.Add(line)` | Any thread |
| Items that come and go | `BindableList<T>` | UI thread: collect, then one `Dispatcher.Post` |

```csharp
var memory = new LiveState<double>(0);
var load = new LiveHistory(TimeSpan.FromMilliseconds(200), 60);      // 60 values, 12 seconds
new VStack(
    new TextBlock(() => $"Memory {memory.Value:0.0} of 32 GiB"),
    new Meter { Name = "Memory", Maximum = 32, Unit = "GiB", CautionFrom = 24 }.Value(() => memory.Value),
    new Scope { Name = "Processor", Minimum = 0, Maximum = 100, Unit = "%", Height = 96 }.History(load)).Spacing(8);

memory.Set(12.4);      // on any thread
load.Add(37);
```

- However often it is written, the window shows the last value once per frame. So no throttle of your own.
- A `LiveHistory` stores the average of what comes in one interval. Its `Value` is `double.NaN` before the first one: show a dash. An interval in which only `double.NaN` comes is a gap.
- A `Scope` and a `Sparkline` move by themselves. `.IsPaused(state)` of a `Scope` holds the picture, and the values go on.
- What is hidden draws nothing. When no more values come, a `Scope` shows once that they are missing, and then nothing runs.

## In rows

```csharp
new ListView<Service, string>(services, static s => s.Name)
{
    Name = "Services",
    ItemText = static s => s.Name,
    ItemContent = static (s, _) => new HStack(
        new TextBlock(() => s.Value.Name).Grow(1),
        new Sparkline { Minimum = 0, Maximum = 100, Unit = "%" }.Name(() => s.Value.Name).History(() => s.Value.Load)).Spacing(12),
};
```

Give all rows the same `Minimum` and `Maximum`, or nobody can compare them.

## Stop the source

```csharp
var stop = new CancellationTokenSource();
_ = Task.Run(() => ReadSensorAsync(memory, stop.Token));
window.Closed += (_, _) => stop.Cancel();
```

Nobody awaits this task, so its exception would be lost: catch it in `ReadSensorAsync`, and show it in a `LiveState<string>` or a `LogDocument`.

In a test, a second `Set` is seen with the next frame: `app.Advance(TimeSpan.FromMilliseconds(17))`. More: <https://xenoatom.github.io/ui/docs/live-values.md>

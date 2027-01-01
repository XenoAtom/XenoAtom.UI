---
title: "System"
layout: sample
---
## What to try

- Look at *Overview* while the values change, and point at a curve to read a moment of it.
- Sort the services by their load. The order stays right, but no row moves below your pointer.
- Start the service `melody.printing`, which has failed, and read the log.
- Leave `--practice` out to see the processes of your computer.

`--practice` plays a machine with 48 services. Nothing that you do there reaches your computer.

## A curve in each row

A column of the grid can have any control. This one shows the load of the last minute, and `Priority` says which columns go first when the window gets narrow:

<!-- file: samples/System/SystemApp.Views/Views/EntriesPage.cs -->
```csharp
new VisualColumn<Entry>(
    "Last minute",
    static entry => new Sparkline { Unit = "%", Minimum = 0 }
        .Name(() => $"Load of {entry.Value.Sample.Name}")
        .History(() => entry.Value.Loads),
    static _ => null)
{
    Title = "60 s", Width = Track.Fixed(96),
    CanSort = false, CanFilter = false, Priority = 2
},
```

## Nobody looks, nothing runs

The app measures again and again, but only while somebody can see it. With a hidden window, it waits for a signal and has no timer:

<!-- file: samples/System/SystemApp.Views/Model/SystemSession.cs -->
```csharp
while (!_end.IsCancellationRequested)
{
    if (!_isWatched)
    {
        _wakes = new TaskCompletionSource();
        await _wakes.Task;
        _wakes = null;
        continue;
    }

    try
    {
        Apply(await Source.ReadAsync(_end.Token));
        await Task.Delay(Source.Interval, _time, _end.Token);
    }
```

`_time` is a `TimeProvider`, so a test lets a minute pass at once.

## A question with a safe answer

To end a process is dangerous. The button says what it does, and <kbd>Enter</kbd> chooses the other one:

<!-- file: samples/System/SystemApp.Views/Views/EntryActor.cs -->
```csharp
private static readonly DialogButton s_end = new("End it") { IsDangerous = true };
private static readonly DialogButton s_keep = new("Keep it") { IsSafe = true };
```

<!-- file: samples/System/SystemApp.Views/Views/EntryActor.cs -->
```csharp
if (await Dialog.AskAsync(owner, $"End {name}?", details, s_end, s_keep) != s_end)
{
    return;
}
```

## Read more

- [Live values](../docs/live-values.md) and [gauges](../docs/gauges.md)
- [Grids](../docs/grids.md)
- [Logs](../docs/logs.md)

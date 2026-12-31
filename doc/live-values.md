# Live values

<!-- given:
State<double> used = new(210);
sealed record Service(string Name, LiveHistory Load);
BindableList<Service> services = null!;
LiveHistory level = null!;
State<bool> isPaused = new(false);
-->

A number that changes all the time says little. These controls show whether it is much, and where it goes.

```csharp
var memory = new LiveState<double>(0);
var load = new LiveHistory(TimeSpan.FromMilliseconds(200), 60);

var machine = new VStack(
    new Meter { Name = "Memory", Maximum = 32, Unit = "GiB", CautionFrom = 24, FaultFrom = 29 }.Value(() => memory.Value),
    new Scope { Name = "Processor", Maximum = 100, Unit = "%", History = load, Height = 96 }) { Spacing = 8 };

// On any thread, as often as it likes.
memory.Set(12.4);
load.Add(37);
```

| Control | What it shows | Its values |
| :--- | :--- | :--- |
| `Meter` | A level against a limit, such as memory or a disk | A number |
| `Sparkline` | A small curve in a row of a list, many at a time | A `LiveHistory` |
| `Scope` | A curve that moves evenly with the display | A `LiveHistory` |

Write the number beside each of them. For curves with axes that a person looks into, use a [`LineChart`](charts.md). For work that comes to an end, use a [`ProgressBar`](display.md#progress).

## Values over time

A `LiveHistory` keeps the last values. `new LiveHistory(interval, count)` has one value for each interval, and `count` of them:

- **Any thread adds to it.** `Add` allocates nothing and does not wait for a frame.
- **As often as it likes.** From values that come more often, it keeps the mean of each interval. The app hears only of those.
- **A gap:** `Add(double.NaN)` says that there is no value now. After four intervals without any there is a gap too.
- **What is known already** comes with `Fill`, the oldest value first, so a curve does not begin empty.
- **The last value** is `load.Value`. A text that reads it follows it: `new TextBlock(() => $"{load.Value:0} %")`.
- **One history for many:** a curve in a list and a large one can show the same history.

## Meter

```csharp
var disk = new VStack(
    new HStack(new TextBlock("Disk").Grow(1), new TextBlock(() => $"{used.Value:0} of 500 GB")),
    new Meter { Name = "Disk", Maximum = 500, Unit = "GB", CautionFrom = 400, FaultFrom = 475 }.Value(() => used.Value)) { Spacing = 4 };
```

- **Colors:** from `CautionFrom` on the marks are yellow, and from `FaultFrom` on red. They begin at these places and do not color the whole bar, so the place says it too.
- **Steps:** a value that comes in steps glides evenly to the next one.
- **Peak:** `HoldsPeak` leaves a thin line for two seconds at the highest value that was shown. Use it for a value that comes many times in a second.
- **No value:** with `double.NaN`, such as for a disk that is gone, the meter is empty.

## Sparkline

```csharp
var list = new ListView<Service, string>(services, static service => service.Name, static service => new HStack(
    new TextBlock(() => service.Value.Name).Grow(1),
    new Sparkline { Minimum = 0, Maximum = 100, Unit = "%" }.Name(() => service.Value.Name).History(() => service.Value.Load),
    new TextBlock(() => $"{service.Value.Load.Value:0} %") { Width = 48 })) { Name = "Services" };
```

- **The range:** set `Minimum` and `Maximum` to compare the rows with each other. Without them, each curve uses its whole height.
- **At work:** `IsLive` gives it the color of a signal. A list in which all rows have this color says nothing.
- **It goes one step with each value** and does not move between them. A row out of view costs nothing.

## Scope

```csharp
var microphone = new Scope { Name = "Microphone", Minimum = -60, Maximum = 0, Unit = "dB", History = level }.IsPaused(isPaused);
```

- **It moves with the time** and not with the values. The window thread does it, so the curve goes on while the app works. A fast curve has a frame in each refresh of the display. A slow one leaves refreshes out: it goes six tenths of a pixel at most in one step, and has 60 frames a second or more. The app draws only the end of the curve, once for each value of the history.
- **It is a little late:** by one and a quarter intervals and a sixteenth of a second. A value that comes late in this time changes nothing that somebody has seen already.
- **The time that it shows** is the one of the history: 60 values, one each 200 ms, are 12 seconds.
- **`IsPaused`** stops the picture while somebody looks at it. The values go on, and are there when the pause ends.
- **No signal:** after four intervals without a value the curve goes out at the left. Then the words are there, and nothing runs any more. `HasSignal` tells it.
- **Less motion:** with reduced motion, it goes one step with each value.

The time goes from left to right in each language.

## For a screen reader

The name comes from `Name`, and the rest from the values: "Memory, 12.4 of 32 GiB", "Processor, 37 %, rising". `Unit` and `Format` say how the number is read, in the culture of the app. Without a unit it is the percent of the range.

- **Rising, falling or steady** comes from the history. A `Meter` knows only a moment, so tell it with `Trend`.
- **The words** are in [`UIStrings`](languages.md): `GetMeasure`, `GetMeasureTrend`, `NoSignal` and `Paused`.
- **It does not speak by itself** when a value changes. Announce what somebody has to know, such as a disk that is full. See [Screen readers](screen-readers.md).

## What it costs

| | App | GPU, each frame | Allocated |
| :--- | ---: | ---: | ---: |
| A new value in a scope of 360 × 96 with 60 values | 17 µs | 0.4 ms | 0 |
| A new value in each of 50 sparklines, together | 37 µs | 0.5 ms, only with a new value | 0 |

An Apple M4 Pro with a window of twice the pixels, on 2026-12-30. A scope draws while its curve moves, and a sparkline only when it has a new value.

Most of the work is done for each frame and not for each value, so the number of frames decides. The sample `System` as a native program shows a curve of a minute that moves 0.28 pixels of the screen in a refresh of 120 Hz. With each second refresh it has 61 frames a second, and with each one it would have 119:

| Driver of macOS | Each refresh | Each second one |
| :--- | ---: | ---: |
| KosmicKrisp | 10.8 % of a core | 7.0 % of a core |
| MoltenVK | 10.9 % | 6.7 % |

These are medians of 2026-12-30. The computer was busy with other work, so compare the columns and do not take one number alone.

While nobody sees them, because the window or a part of it is hidden, they draw nothing and wake nobody. When they are shown again, they have the values of now.

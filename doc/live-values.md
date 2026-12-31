# Live values

<!-- given:
State<double> used = new(210), memory = new(12.4);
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
| `Meter` | A level against a limit on a straight line, such as memory or a disk | A number |
| `Gauge` | The same on an arc, with the number in the middle | A number |
| `Sparkline` | A small curve in a row of a list, many at a time | A `LiveHistory` |
| `Scope` | A curve that moves evenly with the display | A `LiveHistory` |

Write the number beside each of them, except the `Gauge`. For curves with axes that a person looks into, use a [`LineChart`](charts.md). For work that comes to an end, use a [`ProgressBar`](display.md#progress).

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

- **Limits:** from `CautionFrom` on the marks are yellow, and from `FaultFrom` on red. They begin at these places and do not color the whole bar, so the place says it too.
- **Upwards:** `IsVertical` has the largest value at the top, as beside a fader.
- **Steps:** a value that comes in steps glides evenly to the next one.
- **Peak:** `HoldsPeak` leaves a thin line for two seconds at the highest value that was shown. Use it for a value that comes many times in a second.
- **No value:** with `double.NaN`, such as for a disk that is gone, the meter is empty.
- **Target:** `Target` has a mark at a value that somebody wants to reach.
- **From the middle:** `FillFrom` is the value from which it is lit, such as 0 for a correction that goes to both sides.
- **Several values in one:** `Parts` are values that share the range, such as what is on a disk. As long as `Value` is 0 or none, the level is their sum. Otherwise the light ends at `Value`: with `MeterLooks.Parts`, what is more than the sum is grey. A screen reader says each of them.

`MeterLooks` has eleven looks. The [gallery](getting-started.md#the-gallery) shows all of them at the same level:

```csharp
var studio = new Meter { Name = "Studio", Look = MeterLooks.Parts, Maximum = 1000, Unit = "GB", Parts = [new("Recordings", 412), new("Samples", 168)] };
var microphone = new Meter { Name = "Battery", Look = MeterLooks.Battery, Trend = ValueTrend.Rising }.Value(() => level.Value);
```

- **Which one counts:** the `Look` of the meter, then the nearest `Use`, then the [skin](looks.md#skins). `Application.Current.Use(MeterLooks.Solid)` sets one for the whole app.
- **`Blocks`, `Dots` and `Leaning`** light only whole segments, and change at once.
- **`Marker`** shows all zones at full strength and a marker at the value, so it needs limits or `Colors`.
- **`Battery`** is red when a fifth or less is left (`Low` of its look), and never when it is full. `CautionFrom` and `FaultFrom` are for values that are bad when they are large, so for more colors give it zones: `Colors = ColorScale.Zones((0, ThemeColor.Fault), (.2, ThemeColor.Caution), (.4, ThemeColor.Ok))`. It has a bolt while `Trend` is `Rising`. Without a value, `Battery` and `Signal` have a cross.
- **`Channel`** has a lamp at its end for a value that reaches `Maximum`. With `HoldsPeak` it stays lit for two seconds.

### Your own meter

A class derived from `MeterLook` draws the light as if the value was the largest one, and the meter shows as much of it as there is. `GetPart` is right for a vertical meter and from right to left, and `GetColor` knows the limits:

```csharp
using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

// Lines as on a ruler.
sealed class RulerLook : MeterLook
{
    protected override void DrawRest(Meter control, DrawContext context, RectF64 track) => DrawLines(control, context, track, isLit: false);

    protected override void DrawLight(Meter control, DrawContext context, RectF64 track) => DrawLines(control, context, track, isLit: true);

    private void DrawLines(Meter control, DrawContext context, RectF64 track, bool isLit)
    {
        for (var i = 0; i < 50; i++)
        {
            context.Fill(GetPart(control, track, i / 50d, (i + .5) / 50), isLit ? GetColor(control, context, i / 50d) : RestColor);
        }
    }
}
```

`new MeterLook { Breadth = 14, Radius = 3 }` and `new SegmentMeterLook { Length = 6, Space = 2 }` change a ready one without a class.

## Gauge

```csharp
var machine = new HStack(
    new Gauge { Name = "Memory", Maximum = 32, Unit = "GiB", CautionFrom = 24, FaultFrom = 29, MarkDistance = 8, Width = 160 }.Value(() => memory.Value),
    new Gauge { Name = "Disk", Maximum = 500, Unit = "GB", Kind = GaugeKind.Band, Target = 400, Width = 160 }.Value(() => used.Value),
    new Gauge { Name = "Output", Minimum = -20, Maximum = 3, Unit = "VU", Kind = GaugeKind.Needle, Arc = GaugeArc.Flat, FaultFrom = 0, Width = 200 }.Value(() => level.Value)) { Spacing = 16 };
```

It has the same values, limits and colors as a `Meter`, and:

- **`Kind`:** `Marks` are lit up to the value. A `Band` is a thin arc with round ends. A `Needle` points to the value.
- **`Arc`:** three quarters, a half, a flat quarter as on a VU meter, or a whole ring. It goes clockwise in each language.
- **Size:** it is as large as its `Width` or its `Height`. The number gets smaller with it. Below about 48 units there is none, so write it beside the gauge there.
- **Marks:** `MarkDistance` has a mark for each such step, with its number where there is room. `Marks` has chosen ones, also with names. A needle has the numbers outside of its arc, so that it never lies on one.
- **Scale:** `Scale` gives a part of the range more room, such as `ValueScale.Decibels` for a level. A `Meter` has it too. See [Scales and marks](values.md#scales-and-marks).
- **The middle:** `Content` takes the place of the number.
- **For work that ends,** such as a download, the ring is `ProgressBarLooks.Ring` of a [`ProgressBar`](display.md#progress). It knows paused, failed and done.

Several rings are a gauge in a gauge. Each one has its own name, range and limits, also for a screen reader. `FromTop` leaves a corner open, and with `ShowsName` the names stand there:

```csharp
var rings = new Gauge
{
    Name = "Memory", Maximum = 32, Kind = GaugeKind.Band, Arc = GaugeArc.FromTop, ShowsName = true, Color = ThemeColor.Chart1, Width = 180,
    Content = new Gauge { Name = "Disk", Maximum = 500, Kind = GaugeKind.Band, Arc = GaugeArc.FromTop, ShowsName = true, Color = ThemeColor.Chart2 }.Value(() => used.Value),
}.Value(() => memory.Value);
```

## Several colors

`Color` is the color of a `Meter` or a `Gauge`. By default the look decides, which mostly takes `ThemeColor.Signal`. With `Colors` it has several along its range:

```csharp
var signal = new Meter { Name = "Left", Minimum = -60, Maximum = 6, Colors = ColorScale.Zones((-60, ThemeColor.Ok), (-12, ThemeColor.Caution), (0, ThemeColor.Fault)) }.Value(() => level.Value);
var heat = new Gauge { Name = "Heat", Minimum = 20, Maximum = 100, Unit = "°C", Colors = ColorScale.Blend((20, Colors.DeepSkyBlue), (60, Colors.Gold), (90, Colors.OrangeRed)), Width = 160 }.Value(() => level.Value);
```

- **`Zones`** change at once at a value, and there is a gap in the arc at each one. **`Blend`** goes softly from one color to the next.
- **Each color works,** one of the theme or one of the app. One of the theme fits dark, light and high contrast.
- **Do not say it with the color alone:** the place, the number or a text says the same.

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

- **Rising, falling or steady** comes from the history. A `Meter` and a `Gauge` know only a moment, so tell it with `Trend`.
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

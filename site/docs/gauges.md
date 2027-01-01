---
title: Progress bars, meters and gauges
---

# Progress bars, meters and gauges

These controls show how far something is, or how much of something is used. Each one has several looks to choose from.

<!-- given:
Visual details = new VStack();
-->

```csharp
var progress = new State<double>(.4);
var memory = new State<double>(12.4);

var view = new HStack(
    new VStack(
        new TextBlock(() => $"{progress.Value:P0} copied"),
        new ProgressBar { Name = "Copying files", Width = 200 }.Value(progress),
        new HStack(new Spinner(), new TextBlock("Reading the packages")).Spacing(8))
        .Spacing(12),
    new Gauge
    {
        Name = "Memory",
        Maximum = 32,
        Unit = "GiB",
        CautionFrom = 24,
        FaultFrom = 29,
        Width = 140,
    }.Value(memory)).Spacing(32);
```

![A progress bar at 40 percent, a spinner with a text, and a round gauge with 12.4 GiB](../img/shots/gauges-light.webp)

## Which one do I use?

| You want to show | Use |
| :--- | :--- |
| Work that ends, and you know how far it is | `ProgressBar` with a value |
| Work that ends, but nobody knows when | `ProgressBar` without a value |
| An answer that will be there in a moment | `Spinner` |
| How full something is, such as a disk | `Meter` |
| The same, large and with its number | `Gauge` |
| A number that the user turns | [`Dial`](buttons.md#a-number) |
| The last seconds as a curve | [`Scope`](live-values.md) |

A `ProgressBar` ends, and a `Meter` does not. That is the main difference.

## Progress

```csharp
var progress = new State<double>(.4);
var error = new State<string?>(null);

var copy = new VStack(
    new ProgressBar { Name = "Copying files" }
        .Value(progress)
        .IsFailed(() => error.Value is not null),
    new TextBlock(() => error.Value ?? $"{progress.Value:P0} copied")).Spacing(4);
```

- **The value** goes from 0 to 1. The bar moves smoothly between two values.
- **`IsPaused` and `IsFailed`** change the color and stop the animation. The bar still follows the value, so stop changing it.
- **The text** is up to you. Put it beside the bar, and say in the end how it went.

A `Spinner` waits for a moment before it appears, so quick work does not make the window flicker.

## Meters and gauges

A `Meter` is a straight line, and a `Gauge` is an arc with the number in the middle. They share most properties:

- **`Minimum` and `Maximum`** are the range. `Unit` is what screen readers say after the number.
- **`CautionFrom` and `FaultFrom`** give the part from there on the color of a warning and of an error.
- **`Target`** marks a value that you want to reach.
- **`Colors`** gives the range colors of your own.

```csharp
var disk = new State<double>(410);
var output = new State<double>(-4);

var gauges = new HStack(
    new Gauge
    {
        Name = "Disk",
        Maximum = 500,
        Unit = "GB",
        Kind = GaugeKind.Band,
        Target = 400,
        Width = 140,
    }.Value(disk),
    new Gauge
    {
        Name = "Output",
        Minimum = -20,
        Maximum = 3,
        Unit = "VU",
        Kind = GaugeKind.Needle,
        Arc = GaugeArc.Flat,
        FaultFrom = 0,
        Width = 200,
    }.Value(output)).Spacing(24);
```

![A ring with a mark at its target, and a needle over a flat arc](../img/shots/gauges-kinds-light.webp)

## Choose a look

`ProgressBarLooks` and `MeterLooks` have eleven looks each, and `SpinnerLooks` has sixteen. Set one for a control, for a part of the window, or for the app:

```csharp
var install = new ProgressBar
{
    Name = "Installing",
    Look = ProgressBarLooks.Steps,
    Steps = ["Download", "Check", "Install"],
    Value = .5,
};
details.Use(SpinnerLooks.Dots);                         // in this part
Application.Current.Use(ProgressBarLooks.Stripes);      // everywhere else
```

![A bar with three steps. The second one is at work](../img/shots/gauges-looks-light.webp)

The Gallery shows all looks at work, so you can compare them. A native app only contains the ones you use.

## Your own look

To change a few numbers, no class is needed:

```csharp
var thick = new ProgressBarLook { Height = 12, Radius = 3 };
var bars = new SegmentMeterLook { Length = 6, Space = 2 };
```

For your own drawing, derive from `ProgressBarLook`. Draw the bar as if everything were done, and the control shows only the part that is:

```csharp
using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

sealed class StairsLook : ProgressBarLook
{
    public StairsLook() => Radius = 0;

    protected override void DrawRest(
        ProgressBar control, DrawContext context, RectF64 track)
        => DrawStairs(context, track, RestColor);

    protected override void DrawFill(
        ProgressBar control, DrawContext context, RectF64 track, ThemeColor color)
        => DrawStairs(context, track, color);

    private static void DrawStairs(DrawContext context, RectF64 track, ThemeColor color)
    {
        for (var x = 0.0; x < track.Width; x += 8)
        {
            var height = track.Height * (.25 + .75 * x / track.Width);
            context.Fill(
                RectF64.FromSize(track.Left + x, track.Bottom - height, 5, height), color);
        }
    }
}
```

![Bars that get higher from left to right. The first half is lit](../img/shots/gauges-own-look-light.webp)

Use it like the others: `new ProgressBar { Look = new StairsLook { Height = 24 } }`. The movement, the colors for paused and failed, and the text for screen readers stay the same. A meter works the same way with `MeterLook`.

## Next step

To compare numbers or see how they changed, use a [chart](charts.md).

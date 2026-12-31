---
title: Charts
---

# Charts

A `LineChart` shows how something has changed. A `BarChart` compares things.

<!-- given:
sealed record Service(string Name, double Code, double Data);
BindableList<Service> services = [new("audio.engine", 120, 92), new("audio.mixer", 60, 36), new("network", 30, 18), new("storage", 40, 90)];
ChartData Curve(double start) { var data = new ChartData(); for (var i = 0; i < 120; i++) data.Add(new DateTimeOffset(2026, 12, 31, 12, 0, 0, TimeSpan.Zero).AddSeconds(i), start + 4 * Math.Sin(i / 9.0)); return data; }
ChartData requests = Curve(10), answers = Curve(40);
-->

```csharp
var packages = new ChartData(capacity: 3600);
var images = new ChartData(capacity: 3600);

var memory = new LineChart
{
    Name = "Memory",
    XAxis = new TimeAxis(),
    ValueAxis = { Unit = "MiB" },
    Series =
    {
        new LineSeries("packages", packages) { IsFilled = true },
        new LineSeries("images", images),
    },
    Limits = { new ChartLimit("Limit", 28) },
    Height = 240,
};

// On any thread, as often as you like:
packages.Add(DateTimeOffset.UtcNow, 24.3);
images.Add(DateTimeOffset.UtcNow, 11.8);
```

![Two lines over time, one of them filled, and a limit at 28 MiB](../img/shots/charts-light.webp)

- **`ChartData`** holds the points. With a `capacity`, it keeps the newest ones and never grows. Add them in the order of time: `Add` leaves out a point that is older than the last one, and returns `false`.
- **The axes** find their range and round numbers by themselves. Set `Minimum` and `Maximum` on an axis to fix it.
- **`Limits`** draws a line at a value that matters.

`XAxis` is a `TimeAxis` for moments, or a `NumberAxis` for anything else.

## What the user can do

The pointer or the arrow keys show the values at one point. The wheel zooms, and a drag shows only a part. While the newest point is visible, the chart follows new ones. A click in the legend hides a series, and <kbd>T</kbd> shows the values as a table.

All of this works without any code. To start with the last five minutes, set the range:

```csharp
new LineChart
{
    Name = "Requests",
    XAxis = new TimeAxis(),
    Series = { new LineSeries("requests", requests) },
    VisibleRange = ChartRange.Last(TimeSpan.FromMinutes(5)),
}
```

## Bars

```csharp
var bars = new BarChart<Service>(services, static service => service.Name)
{
    Name = "Memory of the services",
    ValueAxis = { Unit = "MiB" },
    Series =
    {
        new BarSeries<Service>("code", static service => service.Code),
        new BarSeries<Service>("data", static service => service.Data),
    },
    IsHorizontal = true,
    IsStacked = true,
};
```

![Four services with two bars each, one after the other](../img/shots/charts-bars-light.webp)

- **`IsHorizontal`** is better for long names or more than about ten items.
- **`IsStacked`** puts the series on top of each other, so that the user can compare the sums. Without it, they stand side by side.

Bars always start at zero, because the user compares their lengths.

## Two charts that move together

Give both charts the same states, and they show the same moment and the same range:

```csharp
var moment = new State<double?>(null);
var range = new State<ChartRange?>(null);

var both = new VStack(
    new LineChart
    {
        Name = "Requests",
        XAxis = new TimeAxis(),
        Series = { new LineSeries("requests", requests) },
    }.CurrentX(moment).VisibleRange(range),
    new LineChart
    {
        Name = "Answers",
        XAxis = new TimeAxis(),
        ValueAxis = { Unit = "ms" },
        Series = { new LineSeries("median", answers) },
    }.CurrentX(moment).VisibleRange(range));
```

A chart has one axis for its values. For two measures with different units, use two charts like this.

## Colors

Each series gets one of six colors of the theme and keeps it, even when others are hidden. Each one also has its own sign, so nobody has to tell them apart by color alone. Set `Color` if the same thing appears in several charts.

## Many points

A million points take no longer to draw than the pixels need, and no peak gets lost. For a small curve in a row of a list, use a [`Sparkline`](live-values.md#small-curves-in-a-list).

## Next step

For a drawing that is not a chart, use a [canvas](canvas.md).

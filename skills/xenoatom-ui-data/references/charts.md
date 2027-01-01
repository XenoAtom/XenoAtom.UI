# Charts

```csharp
var requests = new ChartData(capacity: 3600);       // keeps the newest. Without a capacity it keeps all
new LineChart
{
    Name = "Requests",
    XAxis = new TimeAxis(),                         // or NumberAxis, the default
    ValueAxis = { Unit = "ms", Minimum = 0 },
    Series = { new LineSeries("median", requests) { IsFilled = true }, new LineSeries("slowest", slowest) },
    Limits = { new ChartLimit("Limit", 250) },
    VisibleRange = ChartRange.Last(TimeSpan.FromMinutes(5)),
    Height = 240,
}.HorizontalAlignment(HorizontalAlignment.Stretch);

requests.Add(DateTimeOffset.UtcNow, 24.3);          // any thread, in the order of time
```

- `Add` returns `false` and leaves out a point older than the last. To replace all: `Fill(points)`, or `Fill(start, step, values)`.
- The axes find round numbers by themselves. `Minimum` and `Maximum` fix them.
- Cursor, zoom with the wheel, pan, legend that hides a series, table with T, and following the newest point are there.
- A chart has a size of its own: give it a `Height` and stretch its width, or `.Stretch()`.
- Six colors of the theme are given in order. Set `Color = ThemeColor.Chart2` when the same thing is in several charts.
- Two units are two charts. Together they move with shared states:

```csharp
var moment = new State<double?>(null);
var range = new State<ChartRange?>(null);
new VStack(
    first.CurrentX(moment).VisibleRange(range),     // LineChart
    second.CurrentX(moment).VisibleRange(range)).Spacing(8);
```

## Bars

```csharp
new BarChart<Service>(services, static service => service.Name)      // BindableList<T>
{
    Name = "Memory of the services",
    ValueAxis = { Unit = "MiB" },
    Series =
    {
        new BarSeries<Service>("code", static service => service.Code),
        new BarSeries<Service>("data", static service => service.Data),
    },
    IsHorizontal = true,        // for long names, or more than about ten
    IsStacked = true,           // sums. Otherwise side by side
    Height = 240,
};
```

The bars are a `BindableList<T>`. For sums of what a grid shows, compute them once and copy them into the list:

```csharp
var sums = new Computed<List<Month>>(() => Sum(orders, status.Value));       // reads the list and the filter
chart.Watch(() => sums.Value, all =>
{
    months.Clear();
    months.AddRange(all);
});
```

There is no pie chart: use a stacked bar, or a `Meter` with `Parts`. Small curves in rows are a `Sparkline`, a moving one a `Scope`: [live-data](live-data.md). Other drawings: `Canvas`, skill `xenoatom-ui-design`.

More: <https://xenoatom.github.io/ui/docs/charts.md>

Whole code, in the folder of this skill: `samples/LineChartSample.cs`, `samples/BarChartSample.cs`.

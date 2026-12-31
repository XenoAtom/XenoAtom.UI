# Charts

<!-- given:
sealed record Service(string Name, double Code, double Data);
BindableList<Service> services = null!;
ChartData requests = null!, answers = null!;
-->

A chart answers one of two questions:

- **How has it changed, and against others?** A `LineChart` has lines over time, or over another number.
- **Which one is the largest, and how much larger?** A [`BarChart`](#bars) has a bar for each item.

## Lines

```csharp
var packages = new ChartData(capacity: 3600);
var display = new ChartData(capacity: 3600);

var memory = new LineChart
{
    Name = "Memory",
    XAxis = new TimeAxis(),
    ValueAxis = { Unit = "MiB" },
    Series = { new LineSeries("packages", packages) { IsFilled = true }, new LineSeries("display", display) },
    Limits = { new ChartLimit("Limit", 28) },
    Height = 240,
};

// On any thread, as often as it likes.
packages.Add(DateTimeOffset.UtcNow, 24.3);
display.Add(DateTimeOffset.UtcNow, 11.8);
```

For one small curve in a row, and for one that glides with the display, see [Live values](live-values.md).

### The points

`ChartData` has points that go to the right:

- **Any thread adds to it.** The chart shows what is there with its next frame.
- **With a capacity** it keeps the last points, and allocates nothing after its creation. Without one it keeps all.
- **A point before the last one** is refused: `Add` returns `false`. So a clock that is set back does not stop a thread that measures.
- **A gap:** `Add(x, double.NaN)` says that there is no value there. The line ends, and nothing is made up for it. A gap that is narrower than a pixel is not seen.
- **Other points:** `Fill` takes others in the place of all. `Fill(start, step, values)` is for values with the same distance, such as those of a sound.
- **A million points** are drawn in the time that the pixels need. Each column of pixels shows its smallest and its largest value, so no peak is lost.

## The axes

- **Values:** `ValueAxis` has a `Unit`, a `Format`, and a `Minimum` and a `Maximum`. A side that is not set follows what is seen, and ends at a round number.
- **From zero on:** it begins there when a line is filled, and when the smallest value is less than half of the largest one.
- **Below:** `XAxis` is a `NumberAxis` or a `TimeAxis`. The one for moments has round times and dates, in the culture and the time zone of the app.
- **One axis for values:** two measures with other scales are two charts.
- **A limit:** `Limits` has lines at values that matter, each with its text.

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

- **The items are those of the app,** as in a list, and a function gets the value of each series. When a bindable value changes that it reads, the bar is another one in the next frame. `double.NaN` is no value, and a dash.
- **Side by side or on each other:** several series stand in groups, and with `IsStacked` they stand on each other. Then their sum can be compared, and of the parts only the first one.
- **To the side:** `IsHorizontal` is right for long names, and for more than about ten items. Such a chart is as high as its items need, up to twelve of them.
- **A bar begins at zero,** because its length is compared. So the axis always has the zero, also when `Minimum` says otherwise.
- **The values** stand at the ends of the bars when there is one series and all of them have room. Otherwise there is an axis. With `Values = BarValues.Bars` several series have their values there too, and bars on each other their sum.
- **More items than room:** a wheel, a drag and the arrows move the bars. The axis stays, because it is the one of all items.
- **Ten thousand items** are possible, but nobody can compare so many. Show the largest ones, and the sum of the others as one more item.
- **From right to left** all of it is mirrored, also the order of the items. Lines are not, because time goes to the right there too.

## The series

- **The color belongs to the series.** It gets the first of six colors that is free, and keeps it when others are hidden or go. Set `Color` when the same thing is in two charts.
- **Each series has a sign too,** such as a circle or a square: in the legend, at the end of its line and beside its values. Bars stand in the order of the legend, and with `HasPatterns` each series has a pattern. Colors alone do not tell all series apart, see [below](#colors).
- **The legend** is a row of buttons that hide a series and show it again. In a wide chart with two to six series the names stand at the ends of the lines. `Legend` decides otherwise.
- **An area:** `IsFilled` of a `LineSeries` is for one line, or for the one that matters most. With several lines it is fainter.

## The user

With lines:

| Input | What it does |
| :--- | :--- |
| Pointer, or Left and Right | Shows the values of one moment, always of real points |
| Up and Down | Another series |
| Home and End | The first and the last point |
| Page Up and Page Down | A tenth of what is seen |
| Wheel, `+` and `-`, or a double click | Closer, and further away |
| Drag over the whole chart, or with Shift | Shows only this part |
| Drag, a finger, or Shift with Left and Right | Moves what is seen |
| `0`, or the button that is there then | All points |
| `T` | The values as a table |
| Escape | Takes the moment away |

In a page that scrolls, the wheel belongs to the page. With Ctrl, or Cmd on a Mac, it belongs to the chart.

**While the newest point is seen, the chart goes on with new ones.** When somebody looks at something older, it stands still. `VisibleRange = ChartRange.Last(TimeSpan.FromMinutes(5))` begins with the last five minutes. `ZoomBy` shows less or more from code.

With bars:

| Input | What it does |
| :--- | :--- |
| Pointer, or the arrows along the bars | Shows the values of one item |
| The other arrows | Another series |
| Home and End | The first and the last item |
| Page Up and Page Down | As many items as are seen |
| Wheel, drag, or a finger | Moves the bars when not all of them have room |
| `T` | The values as a table |
| Escape | Takes the item away |

**Two charts of the same time** show the same moment and the same part with a state for each:

```csharp
var moment = new State<double?>(null);
var range = new State<ChartRange?>(null);

var both = new VStack(
    new LineChart { Name = "Requests", XAxis = new TimeAxis(), Series = { new LineSeries("requests", requests) } }.CurrentX(moment).VisibleRange(range),
    new LineChart { Name = "Answers", XAxis = new TimeAxis(), ValueAxis = { Unit = "ms" }, Series = { new LineSeries("median", answers) } }.CurrentX(moment).VisibleRange(range));
```

## For everybody

- **The table** has a row for each item, or for each place with a point, and a column for each series. `ShowsTable` or the key `T` puts it in the place of the picture. It has only the rows that are seen, so a million points are no problem.
- **A screen reader** says the values of the moment, and the arrows go from point to point. Of bars it says the largest item, until somebody goes to another one. In the table it reads row by row.
- **In a high contrast** the signs also stand along the lines, and bars have patterns.

### Colors

A test calculates how far the colors are apart in the three themes, for people who see all colors and for those without the cones for red, green or blue. The distance is the one of OKLab times 100.

- Each color has a contrast of at least 3 to 1 to the plate.
- Two series that follow each other have a distance of at least 7 for everybody, and so have any two of the first three.
- Others can look the same. The second and the fourth have a distance of 2 to 3 for somebody without the cones for green, in the light and in the dark theme. So a series is never told by its color alone.

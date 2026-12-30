# Charts

A chart shows how values have changed, and against others.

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

## The points

`ChartData` has points that go to the right:

- **Any thread adds to it.** The chart shows what is there with its next frame.
- **With a capacity** it keeps the last points, and allocates nothing after its creation. Without one it keeps all.
- **A point before the last one** is refused: `Add` returns `false`. So a clock that is set back does not stop a thread that measures.
- **A gap:** `Add(x, double.NaN)` says that there is no value there. The line ends, and nothing is made up for it.
- **Other points:** `Fill` takes others in the place of all. `Fill(start, step, values)` is for values with the same distance, such as those of a sound.
- **A million points** are drawn in the time that the pixels need. Each column of pixels shows its smallest and its largest value, so no peak is lost.

## The axes

- **Values:** `ValueAxis` has a `Unit`, a `Format`, and a `Minimum` and a `Maximum`. A side that is not set follows what is seen, and ends at a round number.
- **From zero on:** it begins there when a line is filled, and when the smallest value is less than half of the largest one.
- **Below:** `XAxis` is a `NumberAxis` or a `TimeAxis`. The one for moments has round times and dates, in the culture and the time zone of the app.
- **One axis for values:** two measures with other scales are two charts.
- **A limit:** `Limits` has lines at values that matter, each with its text.

## The series

- **The color belongs to the series.** It gets the first of six colors that is free, and keeps it when others are hidden or go. Set `Color` when the same thing is in two charts.
- **Each series has a sign too,** such as a circle or a square: in the legend, at the end of its line and beside its values. Colors alone do not tell all series apart, see [below](#colors).
- **The legend** is a row of buttons that hide a series and show it again. In a wide chart with two to six series the names stand at the ends of the lines. `Legend` decides otherwise.
- **An area:** `IsFilled` is for one line, or for the one that matters most. With several lines it is fainter.

## The user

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

**While the newest point is seen, the chart goes on with new ones.** When somebody looks at something older, it stands still. `VisibleRange = ChartRange.Last(TimeSpan.FromMinutes(5))` begins with the last five minutes.

**Two charts of the same time** show the same moment and the same part with a state for each:

```csharp
var moment = new State<double?>(null);
var range = new State<ChartRange?>(null);

var both = new VStack(
    new LineChart { Name = "Requests", XAxis = new TimeAxis(), Series = { new LineSeries("requests", requests) } }.CurrentX(moment).VisibleRange(range),
    new LineChart { Name = "Answers", XAxis = new TimeAxis(), ValueAxis = { Unit = "ms" }, Series = { new LineSeries("median", answers) } }.CurrentX(moment).VisibleRange(range));
```

## For everybody

- **The table** has a row for each point and a column for each series. `ShowsTable` or the key `T` puts it in the place of the picture. It has only the rows that are seen, so a million points are no problem.
- **A screen reader** says the values of the moment, and the arrows go from point to point. In the table it reads row by row.
- **In a high contrast** the signs also stand along the lines.

### Colors

A test calculates how far the colors are apart in the three themes, for people who see all colors and for those without the cones for red, green or blue. The distance is the one of OKLab times 100.

- Each color has a contrast of at least 3 to 1 to the plate.
- Two series that follow each other have a distance of at least 7 for everybody, and so have any two of the first three.
- Others can look the same. The second and the fourth have a distance of 2 to 3 for somebody without the cones for green, in the light and in the dark theme. So a series is never told by its color alone.

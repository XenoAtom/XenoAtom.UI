# A monitor: live rows, a chart and a log

Values come from another thread. The model takes them, and the view only reads.

```csharp
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Monitor;

public sealed class Machine(string name)
{
    public string Name { get; } = name;

    public LiveState<double> Memory { get; } = new(0);

    public LiveHistory Load { get; } = new(TimeSpan.FromMilliseconds(500), 60);
}

public sealed class Machines
{
    public BindableList<Machine> Items { get; } = [new("melody"), new("rhythm"), new("harmony")];

    public ChartData Requests { get; } = new(capacity: 3600);

    public LogDocument Log { get; } = new();

    // On any thread
    public async Task RunAsync(Machine[] machines, CancellationToken cancel)
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(500));
            while (await timer.WaitForNextTickAsync(cancel))
            {
                foreach (var machine in machines)
                {
                    machine.Load.Add(Random.Shared.NextDouble() * 100);
                    machine.Memory.Set(Random.Shared.NextDouble() * 32);
                }

                Requests.Add(DateTimeOffset.UtcNow, Random.Shared.Next(20, 60));
                Log.Add(LogSeverity.Info, "monitor", "Values of all machines are here");
            }
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            Log.Add(LogSeverity.Error, "monitor", $"No more values. {error.Message}");      // nobody awaits this task
        }
    }
}

public static class MonitorWindow
{
    public static Window Create(Machines machines)
    {
        var least = new State<LogSeverity>(LogSeverity.Info);
        var list = new DataGrid<Machine, string>(machines.Items, static m => m.Name)
        {
            Name = "Machines",
            Columns =
            {
                new TextColumn<Machine>("Name", static m => m.Name) { Width = Track.Share(1).Min(120) },
                new NumberColumn<Machine, double>("Memory", static m => m.Memory.Value) { Format = "0.0", Unit = "GiB" },
                new VisualColumn<Machine>("Processor",
                    static m => new Sparkline { Name = "Processor", Minimum = 0, Maximum = 100, Unit = "%", Width = 120 }
                        .History(() => m.Value.Load),
                    static m => $"{m.Load.Value:0} %") { Width = Track.Fixed(140) },
            },
        }.RowHeight(static () => 36 * Application.Current.Theme.Sizes.TextScale);      // higher with larger text
        var chart = new LineChart
        {
            Name = "Requests",
            XAxis = new TimeAxis(),
            ValueAxis = { Minimum = 0 },
            Series = { new LineSeries("requests", machines.Requests) { IsFilled = true } },
            VisibleRange = ChartRange.Last(TimeSpan.FromMinutes(2)),
        }.Stretch();
        var log = new LogView(machines.Log) { Name = "Log" }.Filter(() =>
        {
            var severity = least.Value;
            return line => line.Severity >= severity;
        });
        var logBar = new HStack(
            new TextBlock("Log").Kind(TextKind.Heading),
            new ZStack().Grow(1),
            new SegmentedControl<LogSeverity>(least, LogSeverity.Info, LogSeverity.Warning, LogSeverity.Error) { Name = "Level" })
            .Spacing(8).Padding(8);

        var stop = new CancellationTokenSource();
        Machine[] all = [.. machines.Items];      // read on the UI thread
        _ = Task.Run(() => machines.RunAsync(all, stop.Token));
        var window = new Window("Monitor")
        {
            Width = 960,
            Height = 640,
            Content = new Splitter(
                new Splitter(new Plate(list), new Plate(chart)) { Share = .45 },
                new Plate(new EdgeLayout().Top(logBar).Center(log))) { IsVertical = true, Share = .55 },
        };
        window.Closed += (_, _) => stop.Cancel();
        return window;
    }
}
```

- `LiveState<T>`, `LiveHistory`, `ChartData` and `LogDocument` take values from any thread. Only the `BindableList<T>` needs the UI thread: for a new machine `Dispatcher.Post(() => machines.Items.Add(machine))`.
- A `NumberColumn` that reads a `LiveState<T>` draws again only the rows whose value has changed.
- In a test, give the window a model without `RunAsync` and set the values yourself.

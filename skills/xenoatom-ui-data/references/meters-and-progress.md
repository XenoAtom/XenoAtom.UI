# Progress, meters, gauges

| To show | Use |
| :--- | :--- |
| Work that ends, with a known share | `ProgressBar` with a value from 0 to 1 |
| Work that ends, nobody knows when | `ProgressBar` without a value |
| An answer that comes in a moment | `Spinner` |
| How full something is | `Meter`, a line |
| The same, large with its number | `Gauge`, an arc |
| A number that the user turns | `Dial`, `Slider` |
| Work of the app with Cancel | `BackgroundTask` of the skill `xenoatom-ui` shows all of it by itself |

```csharp
new VStack(
    new ProgressBar { Name = "Copying files" }.Value(progress).IsFailed(() => error.Value is not null),
    new TextBlock(() => error.Value ?? $"{progress.Value:P0} copied"),
    new HStack(new Spinner(), "Reading the packages").Spacing(8),
    new Meter { Name = "Disk", Maximum = 500, Unit = "GB", CautionFrom = 400, FaultFrom = 470, Target = 350 }.Value(disk),
    new Gauge { Name = "Memory", Maximum = 32, Unit = "GiB", CautionFrom = 24, FaultFrom = 29, Width = 140 }.Value(memory))
    .Spacing(12);
```

- The range of `Meter` and `Gauge` is 0 to 1 unless you set `Minimum` and `Maximum`. From `CautionFrom` and `FaultFrom` on they change the color. `HoldsPeak` keeps the highest for a moment.
- The text beside a `ProgressBar` is yours. `IsPaused`, `IsFailed` change its color.
- A `Spinner` waits a moment before it appears. `new Spinner().IsVisible(isBusy)` is enough.
- `Gauge`: `Kind` is `Marks`, `Band` or `Needle`, and `Arc` is `ThreeQuarters`, `Half`, `Flat`, `Ring` or `FromTop`. `Content` puts a visual in the middle.
- Parts of a whole: `new Meter { Look = MeterLooks.Parts, Parts = [new MeterPart("Apps", 120), new MeterPart("Photos", 80)], Maximum = 500 }`.

## Looks

```csharp
new ProgressBar { Name = "Installing", Look = ProgressBarLooks.Steps, Steps = ["Download", "Check", "Install"], Value = .5 };
new Meter { Name = "Level", Look = MeterLooks.Blocks }.Value(level);
content.Use(SpinnerLooks.Dots);                                  // in this part
Application.Current.Use(ProgressBarLooks.Stripes);               // in the whole app
new ProgressBar { Look = new ProgressBarLook { Height = 12, Radius = 3 } };
```

| | Names |
| :--- | :--- |
| `ProgressBarLooks` | `Blocks`, `Dots`, `Gradient`, `Leaning`, `Line`, `Percent`, `Ring`, `Solid`, `Steps`, `Stripes`, `Wave` |
| `MeterLooks` | `Battery`, `Blocks`, `Channel`, `Dots`, `Leaning`, `Line`, `Marker`, `Marks`, `Parts`, `Signal`, `Solid` |
| `SpinnerLooks` | `Bounce`, `Comet`, `Dots`, `Duet`, `Equalizer`, `Fold`, `Grid`, `Metronome`, `Orbit`, `Ripple`, `Segments`, `Spokes`, `Sweep`, `Swell`, `Voice`, `Wave` |

Your own look: derive from `ProgressBarLook` and override `DrawRest` and `DrawFill` (draw it as if all were done, and the control shows the part that is), or from `MeterLook` with `DrawRest` and `DrawLight`. More: <https://xenoatom.github.io/ui/docs/gauges.md>

Whole code, in the folder of this skill: `samples/GaugeSample.cs`, `samples/MeterSample.cs`, `samples/ProgressBarSample.cs`.

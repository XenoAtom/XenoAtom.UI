# Which control for which job

| The user | Use |
| :--- | :--- |
| Starts something | `Button`. With the usual action and others like it: `SplitButton` |
| Says yes or no, with an effect at once | `Switch` |
| Says yes or no in a form | `CheckBox`. `IsMixed` is the third state |
| Turns on a mode, such as bold | `ToggleButton` |
| Chooses one of 2 to 5 short words | `SegmentedControl<T>` |
| Chooses one of a few with explanations | `RadioGroup<T>` |
| Chooses one of up to about 30 | `Select<T>` |
| Chooses one of hundreds, or finds it by typing | `ComboBox<T>` |
| Sets a number where the place matters | `Slider`, `Dial` |
| Sets an exact number | `NumberBox<T>` |
| Types text | [text-fields](text-fields.md) |
| Chooses a date, a time, a color | [forms](forms.md) |
| Chooses a page | `NavigationList<T>`, [navigation](navigation.md) |
| Chooses from many items | `ListView`, `TileView`, `DataGrid`: skill `xenoatom-ui-data` |
| Sees progress | `ProgressBar`, `Spinner`: skill `xenoatom-ui-data` |

```csharp
new VStack(
    new Switch("Share with this network").IsOn(isShared),
    new CheckBox("Keep a full log").IsOn(keepsLog),
    new SegmentedControl<View>(view, View.List, View.Grid) { Name = "View" },
    new RadioGroup<Update>(update,
        new RadioButton<Update>(Update.Ask, "Ask me first"),
        new RadioButton<Update>(Update.Never, "Never")) { Name = "Updates", Spacing = 8 },
    new Select<int>(rate, static rate => $"{rate / 1000.0} kHz", 44100, 48000, 96000) { Name = "Sample rate" },
    new ComboBox<Country>(country, static c => c.Name) { Name = "Country", Choices = countries })
    .Spacing(12);
```

- Each takes the state first, and writes it. Without a function, a choice shows its `ToString`.
- `Choices` can be a `BindableList<T>`.
- To act on a choice of the user, and not on a change by code: `.OnChosen(e => …)`, or `OnToggled` of a switch.

## Buttons

```csharp
new HStack(
    new Button("Install").Primary().Click(Install),
    new Button("Later").Click(Later),
    new Button("Delete") { Kind = ButtonKind.Danger }.Click(Delete),
    new Button("More") { Kind = ButtonKind.Quiet }.Click(More)).Spacing(8);
```

- One `Primary` in a window or dialog.
- `Click` takes an `Action` or an `async` function. Two clicks can start it twice. `new Button(command)` with a command that returns a `Task` is off while it runs: [commands-and-menus](commands-and-menus.md).
- The content is any visual: `new Button(new HStack(new Icon(Icons.Plus), "Add").Spacing(6))`.

## Numbers

```csharp
var fader = new Slider(gain) { Name = "Gain", Minimum = -60, Maximum = 12, Step = .5, DefaultValue = 0 };
fader.Committed += (_, _) => Save(gain.Value);     // once, at the end of a drag
new NumberBox<int>(memory) { Name = "Memory", Unit = "MiB", Minimum = 64, Maximum = 65536 };
```

- The range is 0 to 1 unless you set it. Set `Minimum` and `Maximum` before or with the value.
- The value changes all through a drag. Save in `Committed`.
- A double-click goes to `DefaultValue`. A `NumberBox` also calculates `1024/3`.

## All controls

`.Tooltip("…")`, `.ContextMenu(menu)`, `.IsEnabled(…)`, `.IsVisible(…)`, `.Opacity(…)`, `.Name("…")`, `.Id("save")`. `IsEnabled(false)` on a panel turns off all in it.

Each control has a page with its properties and keys: `https://xenoatom.github.io/ui/controls/<name>.md`, such as <https://xenoatom.github.io/ui/controls/select.md>.

Whole code, in the folder of this skill: `samples/CheckBoxSample.cs`, `samples/ComboBoxSample.cs`, `samples/SliderSample.cs`, `samples/SplitButtonSample.cs`.

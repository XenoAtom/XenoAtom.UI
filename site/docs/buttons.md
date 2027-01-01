---
title: Buttons, check boxes and sliders
---

# Buttons, check boxes and sliders

These controls take a click, a yes or no, one choice out of several, or a number. Bind each one to a `State`, and your code and the control always have the same value.

<!-- given:
enum Update { AtNight, Ask, Never }
enum View { List, Grid, Details }
sealed record Country(string Name);
Country[] countries = [new("Austria"), new("Belgium"), new("Canada")];
void Install() { }
void Delete() { }
void Save(double gain) { }
-->

```csharp
var isShared = new State<bool>(true);
var keepsLog = new State<bool>(false);
var update = new State<Update>(Update.Ask);

var settings = new VStack(
    new Switch("Share with this network").IsOn(isShared),
    new CheckBox("Keep a full log").IsOn(keepsLog),
    new RadioGroup<Update>(update,
        new RadioButton<Update>(Update.AtNight, "Install updates at night"),
        new RadioButton<Update>(Update.Ask, "Ask me first"),
        new RadioButton<Update>(Update.Never, "Never")) { Name = "Updates", Spacing = 8 })
    .Spacing(12);
```

![A switch that is on, a check box, and three radio buttons with the second one chosen](../img/shots/buttons-light.webp)

## Which one do I use?

| You ask for | Use |
| :--- | :--- |
| An action | `Button` |
| The usual action, or one like it | `SplitButton` |
| Yes or no, with an effect right away | `Switch` |
| Yes or no, in a form that is applied later | `CheckBox` |
| A mode of the view, such as bold | `ToggleButton` |
| One of 2 to 5 short choices | `SegmentedControl` |
| One of a few choices that need an explanation | `RadioGroup` |
| One of up to about 30 | `Select` |
| One of hundreds | `ComboBox` |
| A number where the position matters | `Slider`, `Dial` |
| An exact number | `NumberBox` |

## Buttons

```csharp
new HStack(
    new Button("Install").Primary().Click(Install),
    new Button("Later"),
    new Button("Delete") { Kind = ButtonKind.Danger }.Click(Delete),
    new Button("More") { Kind = ButtonKind.Quiet }).Spacing(8)
```

![Four buttons: a blue one, a normal one, a red one, and one without a background](../img/shots/buttons-kinds-light.webp)

Use one `Primary` button per window or dialog, for the action most people want. If a menu or a shortcut does the same thing, give all of them one [command](commands.md).

## One of several

```csharp
var view = new State<View>(View.List);
var country = new State<Country>(countries[0]);
var rate = new State<int>(48000);

var choices = new VStack(
    new SegmentedControl<View>(view, View.List, View.Grid, View.Details) { Name = "View" },
    new Select<int>(rate, static rate => $"{rate / 1000.0} kHz", 44100, 48000, 96000)
    {
        Name = "Sample rate",
    },
    new ComboBox<Country>(country, static c => c.Name)
    {
        Choices = countries,
        Name = "Country",
    }).Spacing(12);
```

![Three segments, a drop-down with 48 kHz, and a field with Austria](../img/shots/buttons-choices-light.webp)

- **The text** of a choice is its value, or what your function returns for it.
- **`Choices`** can be a `BindableList<T>`, so the list can change while the app runs.
- **A `ComboBox<T>`** finds a choice by typing a part of it. For a field that accepts any text and only suggests some, use the `ComboBox` without a type.

## A number

```csharp
var gain = new State<double>(-6);

var fader = new Slider(gain)
{
    Name = "Gain",
    Minimum = -60,
    Maximum = 12,
    Step = .5,
    DefaultValue = 0,
};
fader.Committed += (_, _) => Save(gain.Value);
```

![A slider with a mark at its default value](../img/shots/buttons-slider-light.webp)

- **The range** is 0 to 1 unless you set `Minimum` and `Maximum`. If the value is outside, the control shows the nearest end, and the framework warns you.
- **The value** changes while the user drags. `Committed` is raised once at the end, so save there.
- **A double-click** goes back to `DefaultValue`.

A `Dial` is the round version with the same properties. A `NumberBox` is a field for an exact number, and it also calculates `1024/3`:

```csharp
var memory = new State<int>(512);
new NumberBox<int>(memory) { Name = "Memory", Unit = "MiB", Minimum = 64, Maximum = 65536 };
```

## Names

A control without a text of its own needs a `Name`. Screen readers say it, and [tests](small-app.md) find the control by it. In a [form](forms.md), such a control gets the label as its name.

## Next step

For everything the user types, continue with [text fields](text-fields.md).

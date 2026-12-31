# Values

<!-- given:
enum Update { AtNight, Ask, Never }
enum View { List, Grid, Details }
sealed record Device(string Output);
State<double> gain = new(-6);
State<Device> device = new(new("Speakers"));
State<string> file = new(""), host = new("");
string[] names = [];
sealed record Country(string Name);
Country[] countries = [];
void Save(double gain) { }
State<IReadOnlyDictionary<string, string>> values = null!;
Task<string?> WriteAsync(string name, string? value) => Task.FromResult<string?>(null);
-->

The controls with which a person changes a value. Bind the value to a `State`, and it is the same on both sides:

```csharp
var keepsLog = new State<bool>(false);
var isShared = new State<bool>(true);
var isFollowing = new State<bool>(true);

var settings = new VStack(
    new CheckBox("Keep a full log").IsOn(keepsLog),
    new Switch("Share with this network", "Others see this computer").IsOn(isShared).HorizontalAlignment(HorizontalAlignment.Stretch),
    new ToggleButton("Follow").IsOn(isFollowing));
```

An event tells of a press, and not of a change by the app. `IsFromProgram` says whether a tool or a screen reader pressed, and not a person.

## On and off

| Control | For |
| :--- | :--- |
| `CheckBox` | A part of a form, which counts when the form is applied |
| `Switch` | Something that counts at once |
| `ToggleButton` | A state of the view, often in a bar of tools |

- **Value and event:** `IsOn` and `Toggled`.
- **Label:** it can be pressed too, and is the name for a screen reader. A second text is a quiet line below it. A `ToggleButton` with only an icon needs a `Name`.
- **Keys:** Space. Enter stays free for the default button of the dialog.
- **Switch:** the label is at the start and the switch at the end. Stretch it, and the switches of several rows are in one column.
- **Look:** `ButtonStyle` changes the height, the space and the corners of a `ToggleButton` too.

### A value that follows a function

`IsOn` can follow a function. A press cannot write it then. It only raises `Toggled`, and the app changes what the function reads.

A `CheckBox` for several things uses it. It shows a line while `IsMixed` is true:

```csharp
State<bool>[] services = [new(true), new(false), new(false)];
var all = new CheckBox("All services")
    .IsOn(() => services.All(static service => service.Value))
    .IsMixed(() => services.Any(static service => service.Value) && !services.All(static service => service.Value));
all.Toggled += (_, _) =>
{
    var isOn = !services.All(static service => service.Value);
    foreach (var service in services)
    {
        service.Value = isOn;
    }
};
```

A box with values of its own is on after a press while it was mixed.

## One of a few

```csharp
var update = new State<Update>(Update.Ask);

var updates = new RadioGroup<Update>(update,
    new RadioButton<Update>(Update.AtNight, "Install at night", "When nobody uses the computer"),
    new RadioButton<Update>(Update.Ask, "Ask me", "A message, never in the middle of work"),
    new RadioButton<Update>(Update.Never, "Never")) { Spacing = 8, Name = "Updates" };
```

- **Value and event:** the group has the `Value` of the button that is chosen, and raises `Chosen`. When no button has the value, none is chosen.
- **Keys:** the buttons are one stop for Tab, which goes to the chosen one. A field in the group is a stop of its own. The arrows go to the next button and choose it. After the last one comes the first one. Space chooses the button with the keyboard, when none is chosen yet.
- **Layout:** the buttons are below each other. They can also be in other visuals in the group, such as a `Grid`, or beside a field that belongs to one of them.
- **A value that follows a function** is left to the app, as for `IsOn`. `Chosen` comes with the value that somebody wants, `e.Value`, also from the two controls below:

```csharp
var output = new Select<string>(new Computed<string>(() => device.Value.Output), "Speakers", "Headphones");
output.Chosen += (_, e) => device.Value = device.Value with { Output = e.Value };
```

When a word is enough for each choice, a `SegmentedControl` is shorter:

```csharp
var view = new State<View>(View.List);

var views = new SegmentedControl<View>(view, View.List, View.Grid, View.Details);
var icons = new SegmentedControl<View>(view, static view => new Icon(view switch
{
    View.List => Icons.List,
    View.Grid => Icons.Grid,
    _ => Icons.Sidebar,
}).Name($"{view}"), View.List, View.Grid, View.Details);
```

- **Text:** a segment has the text of its value. A function makes other texts, or icons with a `Name`. Each value can be there once.
- **Keys:** it is one stop for Tab. The arrows at its sides, Home and End choose. At its end, an arrow goes on to what is beside it in a bar of tools.
- **Room:** each segment is as wide as its text. When the control is stretched, they share the rest. In less room, such as with texts of 200 %, the segments go into two or more rows, so each choice can still be seen.
- **One that is disabled:** `views.Segments[2].IsEnabled(() => hasDetails.Value)`.

For more choices, or long ones, a `Select` shows the one that is chosen, and opens a list over it:

```csharp
var rate = new State<int>(48000);

var rates = new Select<int>(rate, static rate => $"{rate / 1000.0} kHz", 44100, 48000, 96000, 192000) { Name = "Sample rate" };
var files = new Select<string>(file) { Choices = names, Placeholder = "No file" };
```

- **Text:** a choice has the text of its value, or the one that a function makes. Without a choice, the control shows its `Placeholder`.
- **Choices:** `Choices` can be a `BindableList<T>`. The control follows it, also while its list is open. `Filter` says which values can be chosen now.
- **Place:** the row of the present choice lies where the control shows the same text. The edge of the screen cuts the list, and it scrolls. It moves only when fewer than five rows would be left.
- **Pointer:** the list opens when the button goes down. Who holds it, goes to a row and lets it go has chosen this row. A finger opens it when it goes up.
- **Keys:** Enter, Space, Up and Down open the list. In it, the keys go as in a [menu](popups.md#menus), but do not begin again at the other end. Letters go to a row, a space among them too. Enter or Space choose, and Escape closes the list. It also closes when the control is disabled or has no choices any more.
- **Event:** `Chosen` comes after the list has closed, when somebody has chosen another value.
- **Room:** it is as wide as its widest text, so it keeps its width. In less room, the text is cut.

With hundreds of choices, it is faster to write a part of the one that you want. A `ComboBox<T>` is a field with a list below it:

```csharp
var country = new State<Country>(countries[0]);

var countryBox = new ComboBox<Country>(country, static c => c.Name) { Choices = countries, Name = "Country" };
var hostBox = new ComboBox(host, "studio.local", "stage.local") { Name = "Host" };
```

- **Only what is in the list, or any text:** with `ComboBox<T>` the value is one of the choices. With `ComboBox`, which is a `TextBox`, the list only helps.
- **What fits:** first the choices that begin with the text, then those with a word that does, then those that have it somewhere. Capitals and accents make no difference.
- **The value of a `ComboBox<T>`** changes when somebody has chosen, and not with each letter. The best row is the current one while somebody writes, and Enter, Tab or a press takes it. A text that fits nothing is an error. Who leaves with a text that is no choice, or presses Escape, has the value back.
- **The text of a `ComboBox`** changes with each letter, as in a `TextBox`. No row is the current one until Up or Down goes there, so Enter means the text as it is.
- **Keys:** a letter, Up, Down or the arrow opens the list. The keyboard stays in the field, so Left and Right go through the text. Alt with Down opens the list, and closes it again.
- **Pointer:** a press beside the list closes it, and also does what it does there.
- **Event:** `Chosen` comes after the list has closed.

## A number in a range

```csharp
var gain = new State<double>(-6);

var fader = new Slider(gain)
{
    Name = "Gain",
    Minimum = -60,
    Maximum = 12,
    Step = .5,
    DefaultValue = 0,
    Format = static value => $"{value:0.0} dB",
};
fader.Committed += (_, _) => Save(gain.Value);
```

- **Value and event:** `Value` changes while the cap moves. `Committed` comes once at the end: when the button or the key goes up, or after a value of a screen reader. Do there what takes long.
- **Pointer:** a press on the track brings the cap. Escape while the hand holds it goes back to the value before. A double click goes to the `DefaultValue`, which has a mark.
- **A finger** moves the cap. When it goes in the other direction, it scrolls what is around, and the value stays.
- **Keys:** the arrows go one `Step`, Page Up and Page Down ten, Home and End to the ends. Without a `Step`, an arrow goes a hundredth of the range, and with Shift a tenth of that.
- **Marks:** `MarkDistance` has a mark for each such step, and `Marks` has [chosen ones](#scales-and-marks).
- **Range:** it goes from 0 to 1 until you set `Minimum` and `Maximum`. With a value outside of it, the cap stands at the end, and a warning in the output of the debugger says so once for each `Slider`, `Dial` and `ProgressBar`. An agent reads it with [`ui_messages`](agents.md).
- **Color:** `Color` is the one of the track up to the cap.
- **Direction:** `IsVertical` has the largest value at the top. From right to left, it is at the left.
- **Room:** it takes all that there is in its direction. Set `Width` or `Height` for a fixed length.
- **Text:** `Format` is what a screen reader says for a value.

A `Dial` is the round one, for a gain, a balance or an angle. It needs less room, and has the same values, keys and events:

```csharp
var balance = new State<double>(0);
var angle = new State<double>(45);

var knobs = new HStack(
    new Dial(gain) { Name = "Gain", Minimum = -60, Maximum = 12, Step = .5, DefaultValue = 0 },
    new Dial(balance) { Name = "Balance", Minimum = -100, Maximum = 100, Step = 1, FillFrom = 0, DefaultValue = 0 },
    new Dial(angle) { Name = "Angle", Maximum = 360, Step = 1, IsEndless = true }) { Spacing = 16 };
```

- **Pointer:** a drag up or to the right is more, and it can begin anywhere on the dial. 200 units of the hand are the whole range, for each size of the dial. With Shift it is ten times as far.
- **Without an end:** with `IsEndless` the mark follows the pointer around the center, and after the largest value comes the smallest.
- **From the middle:** `FillFrom` is the value from which its track is filled.
- **`Kind`:** `Cap` is a knob in a track. `Ring` is only the track with a handle. `Lights` has small lights around the knob.
- **Number:** `ShowsValue` writes the value on a dial that is large enough, with `Format`. `Content` puts something else there.
- **Colors:** `Color` is the one of the track, and `Colors` has [several](live-values.md#several-colors).
- **The wheel** scrolls the page, and does not turn it.

### Scales and marks

A frequency from 20 Hz to 20 kHz needs as much room from 20 to 200 as from 2,000 to 20,000. `Scale` does this, the same for a `Slider`, a `Dial`, a `Meter` and a `Gauge`:

```csharp
var cutoff = new State<double>(640);
var wave = new State<double>(1);
var depth = new State<double>(.3);

var filter = new HStack(
    new Dial(cutoff) { Name = "Cutoff", Minimum = 20, Maximum = 20_000, Scale = ValueScale.Logarithmic, Marks = ValueMarks.At(20, 200, 2_000, 20_000), Format = static value => $"{value:0} Hz" }.Modulation(depth),
    new Dial(wave) { Name = "Wave", Maximum = 2, Step = 1, Marks = ValueMarks.Named((0, "Sine"), (1, "Saw"), (2, "Square")) }) { Spacing = 16 };
```

| `ValueScale` | For |
| :--- | :--- |
| `Linear` | Most values. This is the default. |
| `Logarithmic` | A frequency, a time or a factor. The smallest value is more than 0. |
| `Decibels` | A level, as on a mixing desk: the loud part has the most room. |
| `Power(2)` | A time from 0 on: small values have more room. |

- **The hand** goes evenly over the scale.
- **Keys** go one `Step`. Without one they go a hundredth of the way, to a number that is easy to read: from 640 to 690, and not to 685.8.
- **Your own scale** derives from `ValueScale`, with one method for each direction.
- **`ValueMarks.At`** has marks at some values, and **`Named`** gives each one a name. A `Dial` with names writes them around the knob, and is as large as they need. With a `Width` that is too small it has none. A screen reader says the name of the value.
- **`Modulation`** is how far something else moves the value of a `Dial`, such as an oscillator: a part of the whole way, from -1 to 1. A thin arc shows it. `LiveValue` is where the value is right now, as a dot.

## A number that is written

```csharp
var memory = new State<int>(512);

var box = new NumberBox<int>(memory) { Name = "Memory", Unit = "MiB", Minimum = 64, Maximum = 65536, Step = 64 };
```

- **Type:** each number of .NET, such as `int`, `double` and `decimal`. Without a `Minimum` and a `Maximum`, the type is the limit.
- **Text:** a number in the [culture](languages.md#numbers-and-dates) of the app, with or without its groups and its `Unit`. In an English text, `1,5` is no number, and not 15.
- **Formula:** `1024/3` and `(2+3)*4`. It counts with 28 digits, so `0.1+0.2` is 0.3. For a type without decimals, the result is rounded.
- **A wrong text** does not change the `Value`: one that is no number, is outside of the range, or divides by zero. `Error` says which numbers work. `Validate` adds a rule of your own, such as only even numbers. `ShowValue()` puts the `Value` in the place of a wrong text, for a form that discards what somebody has written.
- **Keys:** the arrows go one `Step`, Page Up and Page Down ten. With a `Step` of 0 somebody can only write.
- **Pointer:** a click selects the number. Who drags it to the side while it does not have the keyboard changes it, with Shift ten times as fast, and Escape goes back. With the keyboard, the wheel and the two arrows at its end change it.
- **Event:** `Committed` comes when a change has ended: with Enter, when the keyboard goes, or when the key or the button of a step goes up.
- **`Format`** is a format of .NET, such as `0.00` or `N0`. A step keeps the digits that it hides.
- **Room:** 112 units, or what the layout gives it. A number that is longer shows its start. Set a `Width` for long ones.

## Many values

A `PropertyGrid` has a row for each value, with the editor that fits its type. For a form that people fill in, with help and errors in sight, use a [`Form`](text.md#forms).

```csharp
var (memory, restarts, level) = (new State<int>(80), new State<bool>(true), new State<string>("Info"));

var limits = new PropertyGrid(
    new NumberProperty<int>("Memory", memory) { Group = "Limits", Unit = "MiB", Default = 64 },
    new SwitchProperty("Restart", restarts) { Group = "Start", Default = true },
    new ChoiceProperty<string>("Log level", level, "Error", "Info", "Debug") { Group = "Start" });
```

- **Rows:** `NumberProperty<T>`, `TextProperty`, `SwitchProperty` and `ChoiceProperty<T>`. A `Property<T>` has any control, such as `new Property<double>("Share", share, static share => new Slider(share))` or a [picker](pickers.md): `new Property<Color>("Accent", accent, static accent => new ColorPicker(accent))`.
- **Color:** `NameColor` gives a name a color, such as one for where the value comes from. Say the same in the `Group` or the `Help`, for whoever does not see it.
- **Default:** a dot says that the value is another one than its `Default`. A press on the dot brings it back.
- **Read-only:** a value that follows a function is shown as a text. `Format` makes it. No value is shown as "Not set".
- **Groups** stand in the order of their first property, and what has no `Group` comes first. `ClosedGroups` has the names of the closed ones, so that an app can save it.
- **Search:** `ShowsSearch` has a field for the names. While somebody searches, all groups are open.
- **Line:** the user moves the line between names and values. `NameShare` is its place.
- **Another list:** `Properties` can be a `BindableList<Property>`. A row stays while its `Property` is in the list.

`PropertyList.Of` has the public properties of a visual, in a group for each class. Dates, times and colors have their pickers:

```csharp
var button = new Button("Save");
var grid = new PropertyGrid(PropertyList.Of(button)) { ShowsSearch = true };
```

It needs no reflection, but an app that calls it contains the editors of all types. A visual with a secret, such as a `PasswordBox`, has no properties there.

A `RemoteProperty` is for a value in another process. It reads a text, and writes it when somebody has finished it. A value that comes while somebody writes does not take their text away. The answer says what is wrong, or `null`:

```csharp
var width = new RemoteProperty("Width", () => values.Value["Width"], text => WriteAsync("Width", text)) { Default = "100" };
```

With `Choices`, the row has a list of these texts and not a field. The dot writes the `Default` again, and the row says why when the other side refuses. `ResetAsync()` does the same from code, and waits for the answer. When the way back is more than a write, such as the end of an override, `GoBack` is this way and `ChangedWhen` says when the dot is there.

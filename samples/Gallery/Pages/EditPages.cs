// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Samples;
using Gallery.Shell;
using XenoAtom.Drawing;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Pages;

/// <summary>What the person fills in.</summary>
internal static class EditPages
{
    private const string Group = "Edit";

    private static readonly string[] s_cities = ["Aachen", "Bergen", "Bern", "Cork", "Genève", "Kyoto", "Lisboa", "New Delhi", "New York", "Oslo", "Porto", "Riga", "Seoul", "Turin", "Wien", "York", "Zürich"];

    public static GalleryPage[] All { get; } =
    [
        new("Text box", Group, PageIcons.TextBox, "One line of text to type. With a check, it says right away what is wrong and what would work.")
        {
            Stage = static () =>
            {
                var box = new TextBox { Name = "Host", Text = "melody.local", Placeholder = "A name or an address", Width = 260 };
                return new Stage(
                    box,
                    Knob.Text("Text", box.Bind.Text),
                    Knob.Switch("IsReadOnly", box.Bind.IsReadOnly),
                    Knob.Switch("IsEnabled", box.Bind.IsEnabled),
                    Knob.Number("Width", box.Bind.Width, 40, 600));
            },
            Examples =
            [
                new("Forms", null, static () => new WrapStack(
                    new TextBox { Name = "Empty", Placeholder = "Empty", Width = 180 },
                    new TextBox { Name = "Clearable", IsClearable = true, Text = "network", Width = 180 },
                    new TextBox { Name = "Wrong", Text = "melody local", Width = 180 }.Validate(static text => text.Contains(' ') ? "A name has no space." : null),
                    new TextBox { Name = "Fixed", Text = "Only to read", IsReadOnly = true, Width = 180 },
                    new TextBox { Name = "Off", Text = "Off", IsEnabled = false, Width = 180 }) { Spacing = 12, LineSpacing = 12 }),
                new("Other types", "Any type that can be read from a text. A wrong text never becomes a value.", static () => TextBox.For<DateOnly>().Name("A date").Width(180).Value(new DateOnly(2027, 1, 7))),
            ],
            Sample = ("TextBoxSample.cs", TextBoxSample.Create),
            Keys = [("Enter", "Takes the text"), ("Esc", "Brings the last one back"), ("Shift + arrows", "Selects"), ("Double click", "Selects a word"), ("Right button, Menu key", "Undo, copy, paste and the rest")],
            Guide = Guide.TextFields,
        },
        new("Text area", Group, PageIcons.TextArea, "Several lines of text, such as a description or a message. It grows with the text up to a limit, then scrolls.")
        {
            Stage = static () =>
            {
                var area = new TextArea { Name = "Note", Text = "Water the plants on Monday.\nThe key is at the neighbours, on the second floor.", Placeholder = "What has to be known", Width = 320 };
                return new Stage(
                    area,
                    Knob.Choice("MinRows", area.Bind.MinRows, ("1", 1), ("3", 3), ("6", 6)),
                    Knob.Choice("MaxRows", area.Bind.MaxRows, ("4", 4), ("8", 8), ("20", 20)),
                    Knob.Choice("MaxLength", area.Bind.MaxLength, (Knob.NotSet, 0), ("120", 120)),
                    Knob.Switch("EnterCommits", area.Bind.EnterCommits),
                    Knob.Switch("IsReadOnly", area.Bind.IsReadOnly),
                    Knob.Switch("IsEnabled", area.Bind.IsEnabled),
                    Knob.Number("Width", area.Bind.Width, 80, 600));
            },
            Examples =
            [
                new("Forms", null, static () => new WrapStack(
                    new TextArea { Name = "Empty", Placeholder = "What the next person has to know", Width = 220 },
                    new TextArea { Name = "Wrong", Text = "Call me", Width = 220 }.Validate(static text => text.Contains('@') ? null : "Add an address."),
                    new TextArea { Name = "Fixed", Text = "Only to read.\nIt can be selected and copied.", IsReadOnly = true, Width = 220 },
                    new TextArea { Name = "Off", Text = "Nobody can write here now.", IsEnabled = false, Width = 220 }) { Spacing = 12, LineSpacing = 12 }),
            ],
            Sample = ("TextAreaSample.cs", TextAreaSample.Create),
            Keys = [("Enter", "Begins a new line"), ("Tab", "Goes to the next control"), ("Ctrl+Enter", "Takes the text"), ("Shift + arrows", "Selects"), ("Triple click", "Selects a line"), ("Right button, Menu key", "Undo, copy, paste and the rest")],
            Guide = Guide.TextFields,
        },
        new("Search box", Group, Icons.Search, "A field to search in. The results are in a list of the app. The field waits a moment after the last key, and shows how many there are.")
        {
            Stage = static () =>
            {
                var box = new SearchBox { Name = "Search", Placeholder = "Find a city", Width = 260 };
                var cities = new BindableList<string>(s_cities);
                var list = new ListView<string, string>(cities, static city => city)
                {
                    ItemContent = static (city, _) => new TextBlock(() => city.Value),
                    Name = "Cities",
                    Height = 150,
                    EmptyContent = static () => new TextBlock("No city has this in its name").Color(ThemeColor.InkSoft),
                }.Filter(() =>
                {
                    var term = box.Term;
                    return city => city.Contains(term, StringComparison.CurrentCultureIgnoreCase);
                });

                box.ResultCount(() => list.ItemCount).TotalCount(() => cities.Count).Results = list;
                return new Stage(
                    box,
                    Knob.Value("Term", () => box.Term),
                    Knob.Text("Text", box.Bind.Text),
                    Knob.Value("ResultCount", () => $"{box.ResultCount}"),
                    Knob.Switch("IsEnabled", box.Bind.IsEnabled),
                    Knob.Number("Width", box.Bind.Width, 40, 600)) { Below = list };
            },
            Examples =
            [
                new("With a drop-down", "To take one of the results as the value, use a combo box. It opens its list under the field.", static () => new ComboBox<string>("", s_cities) { Name = "City", Placeholder = "Choose a city", Width = 260 }),
            ],
            Sample = ("SearchBoxSample.cs", SearchBoxSample.Create),
            Keys = [("Esc", "Empties the field, and then goes to the results"), ("Down", "Goes to the results"), ("Enter", "Searches at once")],
            Guide = Guide.FilterAndGroup,
        },
        new("Number box", Group, Icons.Calculator, "A number to type, drag or change in steps. It calculates 1024/3, and invalid text never becomes a value.")
        {
            Stage = static () =>
            {
                var box = new NumberBox<int> { Name = "Port", Value = 8080, Minimum = 1, Maximum = 65535 };
                return new Stage(
                    box,
                    Knob.Value("Value", () => $"{box.Value}"),
                    Knob.Choice("Step", box.Bind.Step, ("0", 0), ("1", 1), ("10", 10)),
                    Knob.Switch("IsReadOnly", box.Bind.IsReadOnly),
                    Knob.Switch("IsEnabled", box.Bind.IsEnabled));
            },
            Examples =
            [
                new("Forms", null, static () => new WrapStack(
                    new NumberBox<int> { Name = "Rate", Value = 48, Unit = "kHz" },
                    new NumberBox<double> { Name = "Mix", Value = .5, Minimum = 0, Maximum = 1, Step = .05, Format = "0.00" },
                    new NumberBox<int> { Name = "Too large", Value = 70000, Minimum = 1, Maximum = 65535 },
                    new NumberBox<int> { Name = "Off", Value = 14, IsEnabled = false }) { Spacing = 12, LineSpacing = 12 }),
            ],
            Sample = ("NumberSample.cs", NumberSample.Create),
            Keys = [("Up, Down", "One step"), ("Page Up, Page Down", "Ten steps"), ("Drag", "Changes the number, with Shift ten times as fast"), ("Wheel", "Changes the number that has the keyboard"), ("Esc", "Goes back while the hand holds it")],
            Guide = Guide.Buttons,
        },
        new("Date picker", Group, Icons.Calendar, "A date to type, change in steps, or pick from a month. The order, the names and the calendar follow the culture of the user.")
        {
            Stage = static () =>
            {
                var picker = new DatePicker { Name = "Start", Value = new DateOnly(2027, 1, 7) };
                return new Stage(
                    picker,
                    Knob.Value("Value", () => picker.Value is { } date ? $"{date:yyyy-MM-dd}" : "None"),
                    Knob.Choice("Minimum", picker.Bind.Minimum, (Knob.NotSet, DateOnly.MinValue), ("2027-01-04", new DateOnly(2027, 1, 4))),
                    Knob.Choice("Maximum", picker.Bind.Maximum, (Knob.NotSet, DateOnly.MaxValue), ("2027-01-22", new DateOnly(2027, 1, 22))),
                    Knob.Switch("IsOptional", picker.Bind.IsOptional),
                    Knob.Switch("IsReadOnly", picker.Bind.IsReadOnly),
                    Knob.Switch("IsEnabled", picker.Bind.IsEnabled));
            },
            Examples =
            [
                new("States", null, static () => new WrapStack(
                    new DatePicker { Name = "None", IsOptional = true, Placeholder = "No end" },
                    new DatePicker { Name = "Too early", Value = new DateOnly(2026, 12, 31), Minimum = new DateOnly(2027, 1, 1) },
                    new DatePicker { Name = "Off", Value = new DateOnly(2027, 1, 7), IsEnabled = false }) { Spacing = 12, LineSpacing = 12 }),
            ],
            Sample = ("DateSample.cs", DateSample.Create),
            Keys = [("Up, Down", "Changes the day, the month or the year with the caret"), ("Alt+Down", "Opens the month"), ("Arrows", "Another day in the month"), ("Page Up, Page Down", "Another month, with Shift another year"), ("Home, End", "The ends of the week"), ("Enter, Space", "Chooses the day"), ("Esc", "Closes the month")],
            Guide = Guide.Pickers,
        },
        new("Time picker", Group, Icons.Clock, "A time to type, change in steps, or pick from a list. Short forms such as 9 and 905 work too.")
        {
            Stage = static () =>
            {
                var picker = new TimePicker { Name = "Start", Value = new TimeOnly(9, 30) };
                return new Stage(
                    picker,
                    Knob.Value("Value", () => picker.Value is { } time ? $"{time:HH:mm:ss}" : "None"),
                    Knob.Choice("Step", picker.Bind.Step, ("5 minutes", TimeSpan.FromMinutes(5)), ("15 minutes", TimeSpan.FromMinutes(15)), ("30 minutes", TimeSpan.FromMinutes(30))),
                    Knob.Choice("Minimum", picker.Bind.Minimum, (Knob.NotSet, TimeOnly.MinValue), ("08:00", new TimeOnly(8, 0))),
                    Knob.Choice("Maximum", picker.Bind.Maximum, (Knob.NotSet, TimeOnly.MaxValue), ("18:00", new TimeOnly(18, 0))),
                    Knob.Switch("IsOptional", picker.Bind.IsOptional),
                    Knob.Switch("IsEnabled", picker.Bind.IsEnabled));
            },
            Examples =
            [
                new("States", null, static () => new WrapStack(
                    new TimePicker { Name = "None", IsOptional = true, Placeholder = "All day" },
                    new TimePicker { Name = "Seconds", Value = new TimeOnly(23, 59, 30) },
                    new TimePicker { Name = "Too late", Value = new TimeOnly(19, 0), Maximum = new TimeOnly(18, 0) },
                    new TimePicker { Name = "Off", Value = new TimeOnly(9, 30), IsEnabled = false }) { Spacing = 12, LineSpacing = 12 }),
            ],
            Sample = ("TimeSample.cs", TimeSample.Create),
            Keys = [("Up, Down", "Changes the hour or the minute with the caret"), ("Alt+Down", "Opens the list"), ("Digits", "Go to a time in the list"), ("Enter", "Chooses the time"), ("Esc", "Closes the list")],
            Guide = Guide.Pickers,
        },
        new("Color picker", Group, Icons.Palette, "A color from an area, sliders, numbers or text, in RGB, HSL, HSV and OKLCH. Paste a web color such as #4BB6FF with Ctrl+V, even while the panel is closed.")
        {
            Stage = static () =>
            {
                var picker = new ColorPicker { Name = "Accent", Value = Color.FromSrgb(0x4B, 0xB6, 0xFF, 0xCC) };
                return new Stage(
                    picker,
                    Knob.Value("Value", () => $"{picker.Value}"),
                    Knob.Choice("Model", picker.Bind.Model, ("RGB", ColorModel.Rgb), ("HSL", ColorModel.Hsl), ("HSV", ColorModel.Hsv), ("OKLCH", ColorModel.Oklch)),
                    Knob.Choice("TextFormat", picker.Bind.TextFormat),
                    Knob.Switch("HasAlpha", picker.Bind.HasAlpha),
                    Knob.Value("IsOpen", () => picker.IsOpen),
                    Knob.Switch("IsEnabled", picker.Bind.IsEnabled));
            },
            Examples =
            [
                new("Panel", "The same without the button, for a window with room. The app gives it colors that are one press away.", static () => new ColorPanel
                {
                    Name = "Ground",
                    Value = Color.FromSrgb(0xC2, 0x5B, 0x3F),
                    Swatches = [Color.FromSrgb(0xC2, 0x5B, 0x3F), Color.FromSrgb(0xE0, 0xA0, 0x30), Color.FromSrgb(0x3F, 0x8F, 0x5B), Color.FromSrgb(0x4B, 0xB6, 0xFF), Color.FromSrgb(0x7A, 0x5C, 0xC8)],
                }),
                new("Opaque", "Without alpha, and with one model only. A text with an alpha is taken without it.", static () => new ColorPicker
                {
                    Name = "Opaque",
                    Value = Color.FromSrgb(0x3F, 0x8F, 0x5B),
                    HasAlpha = false,
                    Models = [ColorModel.Oklch],
                }),
            ],
            Sample = ("ColorSample.cs", ColorSample.Create),
            Keys = [("Enter, Space, Down", "Opens the panel"), ("Ctrl+V, Ctrl+C", "Pastes a color such as #4BB6FF, and copies it"), ("Tab", "Goes from the text to the area, the faders and the numbers"), ("Arrows", "Move the handle or the fader a little"), ("Page Up, Page Down", "Move it ten times as far"), ("Esc", "Takes a drag back, else closes the panel")],
            Guide = Guide.Pickers,
        },
        new("Field", Group, PageIcons.Field, "A label, a control, and a line below for help or an error. In a form, all labels have the same width.")
        {
            Stage = static () =>
            {
                var field = new Field("Host", new TextBox { Text = "melody.local" }) { Help = "A name or an address", Width = 280 };
                return new Stage(
                    field,
                    Knob.Text("Label", field.Bind.Label!),
                    Knob.Choice("Help", field.Bind.Help, (Knob.NotSet, null), ("A name or an address", "A name or an address")),
                    Knob.Choice("Error", field.Bind.Error, (Knob.NotSet, null), ("Nobody answers there.", "Nobody answers there.")),
                    Knob.Switch("IsRequired", field.Bind.IsRequired),
                    Knob.Number("Width", field.Bind.Width, 100, 600),
                    Knob.Switch("IsEnabled", field.Bind.IsEnabled));
            },
            Examples =
            [
                new("In a narrow form", "The labels stand above their controls.", static () => new Form(
                    new Field("Name", new TextBox { Text = "cedar" }),
                    new Field("Password", new PasswordBox())) { Width = 180 }),
            ],
            Sample = ("FieldSample.cs", FieldSample.Create),
            Guide = Guide.Forms,
        },
        new("Property grid", Group, Icons.Settings, "Names and values, each with an editor that fits its type. Click the dot to go back to the default.")
        {
            Stage = static () =>
            {
                var (memory, processor, restarts, level) = (new State<int>(80), new State<int>(62), new State<bool>(true), new State<string>("Info"));
                var control = new PropertyGrid(
                    new TextProperty("Title", new State<string>("Mixer")) { Default = "Mixer" },
                    new NumberProperty<int>("Memory", memory) { Group = "Limits", Unit = "MiB", Minimum = 16, Default = 64, Help = "Above it the service ends." },
                    new NumberProperty<int>("Processor", processor) { Group = "Limits", Unit = "%", Minimum = 1, Maximum = 100, Default = 62 },
                    new SwitchProperty("Restart", restarts) { Group = "Start", Default = true },
                    new ChoiceProperty<string>("Log level", level, "Error", "Info", "Debug") { Group = "Start", Default = "Info" },
                    new Property<string>("Process", new Computed<string>(() => restarts.Value ? "4182" : "None"), static _ => new TextBlock()) { Group = "Start" }) { Width = 300, Height = 300 };
                return new Stage(
                    control,
                    Knob.Switch("ShowsSearch", control.Bind.ShowsSearch),
                    Knob.Value("NameShare", () => $"{control.NameShare:P0}"),
                    Knob.Switch("IsEnabled", control.Bind.IsEnabled));
            },
            Examples =
            [
                new("Of a control", "PropertyList.Of has the public properties of any visual, in a group for each class. The button changes while you write.", static () =>
                {
                    var button = new Button("Save") { Kind = ButtonKind.Primary };
                    return new VStack(button, new PropertyGrid(PropertyList.Of(button)) { ShowsSearch = true, Width = 320, Height = 320 }) { Spacing = 12 };
                }),
            ],
            Sample = ("PropertyGridSample.cs", PropertyGridSample.Create),
            Keys = [("Tab", "Goes to the next value, and to the dot of a changed one"), ("Enter, Space", "Open and close a group. On a dot, they bring the default back"), ("Left, Right", "On the line between names and values, move it")],
            Guide = Guide.Forms,
        },
        new("Masked input", Group, PageIcons.MaskedInput, "Text in a fixed format, such as a serial number. The separators are filled in, and pasting keeps what fits.")
        {
            Stage = static () =>
            {
                var field = new MaskedInput(">AAAA-AAAA-AAAA") { Name = "Serial number", Width = 220 };
                return new Stage(
                    field,
                    Knob.Value("Text", () => field.Text is { Length: > 0 } text ? text : "Not set"),
                    Knob.Value("IsComplete", () => field.IsComplete),
                    Knob.Switch("IsReadOnly", field.Bind.IsReadOnly),
                    Knob.Switch("IsEnabled", field.Bind.IsEnabled));
            },
            Sample = ("MaskedSample.cs", MaskedSample.Create),
            Guide = Guide.TextFields,
        },
        new("Password box", Group, Icons.Key, "Text that nobody sees, and that is never a string in memory. Screen readers and tools only learn that it is a password.")
        {
            Stage = static () =>
            {
                var box = new PasswordBox { Name = "Password", Placeholder = "Password", Width = 220 };
                return new Stage(box, Knob.Value("Length", () => $"{box.Length}"), Knob.Switch("IsEnabled", box.Bind.IsEnabled));
            },
            Sample = ("PasswordSample.cs", PasswordSample.Create),
            Guide = Guide.TextFields,
        },
    ];
}

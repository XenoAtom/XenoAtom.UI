// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Samples;
using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Pages;

/// <summary>What is on or off, or one of a few.</summary>
internal static class ChoosePages
{
    private static readonly ValueMarks s_waves = ValueMarks.Named((0, "Sine"), (1, "Triangle"), (2, "Saw"), (3, "Square"), (4, "Noise"));
    private static readonly ValueMarks s_frequencies = ValueMarks.Named((20, "20"), (200, "200"), (2_000, "2k"), (20_000, "20k"));
    private static readonly ColorScale s_blend = ColorScale.Blend((0, ThemeColor.Chart1), (.5, ThemeColor.Chart5), (1, ThemeColor.Chart3));

    private const string Group = "Choose";

    private static readonly WebPage s_guide = Guide.Buttons;

    public static GalleryPage[] All { get; } =
    [
        new("Check box", Group, PageIcons.CheckBox, "An option in a form that is on or off. It takes effect when the form is applied.")
        {
            Stage = static () =>
            {
                var box = new CheckBox("Keep a full log") { IsOn = true };
                return new Stage(box, Knob.Switch("IsOn", box.Bind.IsOn), Knob.Switch("IsMixed", box.Bind.IsMixed), Knob.Switch("IsEnabled", box.Bind.IsEnabled));
            },
            Examples =
            [
                new("States", null, static () => new WrapStack(
                    new CheckBox("Off"),
                    new CheckBox("On") { IsOn = true },
                    new CheckBox("Some") { IsMixed = true },
                    new CheckBox("Not now") { IsOn = true, IsEnabled = false }) { Spacing = 20, LineSpacing = 8 }),
            ],
            Sample = ("CheckBoxSample.cs", CheckBoxSample.Create),
            Keys = [("Space", "Turns it on or off")],
            Guide = s_guide,
        },
        new("Switch", Group, PageIcons.Switch, "A setting that is on or off. It takes effect at once, without another button to press.")
        {
            Stage = static () =>
            {
                var control = new Switch("Share with this network") { IsOn = true };
                return new Stage(control, Knob.Switch("IsOn", control.Bind.IsOn), Knob.Switch("IsEnabled", control.Bind.IsEnabled));
            },
            Examples =
            [
                new("States", null, static () => new WrapStack(
                    new Switch("Off"),
                    new Switch("On") { IsOn = true },
                    new Switch("Not now") { IsEnabled = false }) { Spacing = 20, LineSpacing = 8 }),
            ],
            Sample = ("SwitchSample.cs", SwitchSample.Create),
            Keys = [("Space", "Turns it on or off")],
            Guide = s_guide,
        },
        new("Toggle button", Group, PageIcons.ToggleButton, "A button that stays pressed. It shows a state of the view, often in a tool bar.")
        {
            Stage = static () =>
            {
                var button = new ToggleButton("Follow") { IsOn = true };
                return new Stage(button, Knob.Switch("IsOn", button.Bind.IsOn), Knob.Switch("IsEnabled", button.Bind.IsEnabled));
            },
            Examples =
            [
                new("Only the icon", "It needs a name for a screen reader.", static () => new HStack(
                    new ToggleButton(new Icon(Icons.Bold)) { Name = "Bold", IsOn = true },
                    new ToggleButton(new Icon(Icons.Italic)) { Name = "Italic" },
                    new ToggleButton(new Icon(Icons.Underline)) { Name = "Underline" }).Spacing(2)),
            ],
            Sample = ("ToggleSample.cs", ToggleSample.Create),
            Keys = [("Space", "Turns it on or off")],
            Guide = s_guide,
        },
        new("Radio group", Group, Icons.Target, "One choice out of two to five. All of them stay visible, each with room for a line of explanation.")
        {
            Stage = static () =>
            {
                var group = new RadioGroup<int>(new RadioButton<int>(1, "Mono"), new RadioButton<int>(2, "Stereo"), new RadioButton<int>(6, "Surround")) { Name = "Channels", Value = 2, Spacing = 8 };
                return new Stage(group, Knob.Value("Value", () => $"{group.Value}"), Knob.Number("Spacing", group.Bind.Spacing, 0, 40), Knob.Switch("IsEnabled", group.Bind.IsEnabled));
            },
            Sample = ("RadioSample.cs", RadioSample.Create),
            Keys = [("Arrows", "Choose the next one"), ("Tab", "Goes to the one that is chosen"), ("Space", "Chooses, when none is chosen yet")],
            Guide = s_guide,
        },
        new("Segmented control", Group, PageIcons.Segments, "One choice out of two to five words or icons, such as how a list is shown. It takes effect at once.")
        {
            Stage = static () =>
            {
                var control = new SegmentedControl<string>("Day", "Day", "Week", "Month") { Name = "Range" };
                return new Stage(control, Knob.Value("Value", () => control.Value), Knob.Index("ChosenIndex", () => control.ChosenIndex), Knob.Switch("IsEnabled", control.Bind.IsEnabled));
            },
            Examples =
            [
                new("Only icons", "Each one needs a name for a screen reader.", static () => new SegmentedControl<int>(1, static view => view == 1 ? new Icon(Icons.List) { Name = "List" } : new Icon(Icons.Grid) { Name = "Grid" }, 1, 2) { Name = "View" }),
            ],
            Sample = ("SegmentedSample.cs", SegmentedSample.Create),
            Keys = [("Arrows", "Choose the next one"), ("Home, End", "Choose the first and the last one")],
            Guide = s_guide,
        },
        new("Select", Group, Icons.UpDown, "One choice out of many. The list opens over the control, so the current choice stays where it is.")
        {
            Stage = static () =>
            {
                var control = new Select<string>("48 kHz", "44.1 kHz", "48 kHz", "88.2 kHz", "96 kHz", "192 kHz") { Name = "Sample rate", Placeholder = "No choice" };
                return new Stage(control, Knob.Value("Value", () => control.Value), Knob.Index("ChosenIndex", () => control.ChosenIndex), Knob.Switch("IsEnabled", control.Bind.IsEnabled));
            },
            Examples =
            [
                new("Forms", null, static () => new WrapStack(
                    new Select<string>("", "Built-in speakers", "Headphones") { Name = "Nothing chosen", Placeholder = "Choose an output" },
                    new Select<int>(24, static bits => $"{bits} bits", 16, 24, 32) { Name = "One is off", Filter = static bits => bits != 32 },
                    new Select<string>("Off", "Off") { Name = "Off", IsEnabled = false }) { Spacing = 12, LineSpacing = 12 }),
                new("Many", "It shows twelve rows, and scrolls. Letters go to a row.", static () => new Select<int>(120, static tempo => $"{tempo} bpm") { Name = "Tempo", Choices = [.. Enumerable.Range(40, 201)] }),
            ],
            Sample = ("SelectSample.cs", SelectSample.Create),
            Keys = [("Enter, Space, Up, Down", "Open the list"), ("Arrows, Page Up, Page Down, Home, End", "Go to a row"), ("Letters", "Go to the next row that begins with them"), ("Enter, Space", "Choose"), ("Esc", "Closes the list")],
            Guide = s_guide,
        },
        new("Combo box", Group, PageIcons.ComboBox, "One choice out of very many, found by typing part of it. It can also take any text and offer common ones.")
        {
            Stage = static () =>
            {
                var control = new ComboBox<string>("New York", "Aachen", "Bergen", "Genève", "Kyoto", "New Delhi", "New York", "Old New Town", "Oslo", "York", "Zürich") { Name = "City", Placeholder = "Choose a city", Width = 220 };
                return new Stage(
                    control,
                    Knob.Value("Value", () => control.Value),
                    Knob.Index("ChosenIndex", () => control.ChosenIndex),
                    Knob.Value("IsOpen", () => control.IsOpen),
                    Knob.Switch("IsReadOnly", control.Bind.IsReadOnly),
                    Knob.Switch("IsEnabled", control.Bind.IsEnabled));
            },
            Examples =
            [
                new("Any text", "The list only helps. Enter takes the text as it is, until somebody goes to a row.", static () => new ComboBox("", "studio.local", "stage.local", "render.local") { Name = "Host", Placeholder = "Any host", Width = 220 }),
                new("Many", "Write \"12\": first those that begin with it, then those that have it somewhere.", static () => new ComboBox<int>(120, static tempo => $"{tempo} bpm") { Name = "Tempo", Choices = [.. Enumerable.Range(40, 201)], Width = 160 }),
            ],
            Sample = ("ComboBoxSample.cs", ComboBoxSample.Create),
            Keys = [("Letters", "Open the list with what fits"), ("Up, Down", "Open the list, and go to a row"), ("Page Up, Page Down", "Go further"), ("Enter, Tab", "Take the row"), ("Esc", "Closes the list, and brings the value back")],
            Guide = s_guide,
        },
        new("Slider", Group, Icons.Faders, "A number set by position, for when people judge it by eye or ear and not by its digits.")
        {
            Stage = static () =>
            {
                var slider = new Slider { Name = "Mix", Value = .62, DefaultValue = .5, Width = 240 };
                return new Stage(
                    slider,
                    Knob.Number("Value", slider.Bind.Value, 0, 1),
                    Knob.Number("Step", slider.Bind.Step, 0, 1),
                    Knob.Number("MarkDistance", slider.Bind.MarkDistance, 0, 1),
                    Knob.Choice("Color", slider.Bind.Color, ("Accent", ThemeColor.Accent), ("Chart2", ThemeColor.Chart2), ("Chart5", ThemeColor.Chart5)),
                    Knob.Switch("IsEnabled", slider.Bind.IsEnabled));
            },
            Examples =
            [
                new("Upright", "The largest value is at the top. A longer mark is the usual one.", static () => new HStack(
                    new Slider { Name = "Bass", Value = .4, IsVertical = true, DefaultValue = .5, Height = 104 },
                    new Slider { Name = "Middle", Value = .5, IsVertical = true, DefaultValue = .5, Height = 104 },
                    new Slider { Name = "Treble", Value = .7, IsVertical = true, MarkDistance = .25, Height = 104 }).Spacing(16)),
                new("A scale", "A time from 1 ms to 10 s: each factor of ten has the same room.", static () => new Slider { Name = "Decay", Minimum = 1, Maximum = 10_000, Value = 420, Scale = ValueScale.Logarithmic, Marks = ValueMarks.At(1, 10, 100, 1_000, 10_000), Format = static value => $"{value:#,0.##} ms", Color = ThemeColor.Chart6, Width = 240 }),
            ],
            Sample = ("SliderSample.cs", SliderSample.Create),
            Keys = [("Arrows", "One step"), ("Shift with an arrow", "A tenth of one, where there is no step"), ("Page Up, Page Down", "Ten steps"), ("Home, End", "To the ends"), ("Esc", "Goes back while the hand holds it"), ("Double click", "Goes to the usual value")],
            Guide = s_guide,
        },
        new("Dial", Group, PageIcons.Dial, "A number set by turning a knob, up or to the right for more. It takes less room than a slider, so a panel can hold many.")
        {
            Stage = static () =>
            {
                var dial = new Dial { Name = "Mix", Value = .62, DefaultValue = .5, Width = 96 };
                return new Stage(
                    dial,
                    Knob.Choice("Kind", dial.Bind.Kind),
                    Knob.Number("Value", dial.Bind.Value, 0, 1),
                    Knob.Number("Step", dial.Bind.Step, 0, 1),
                    Knob.Number("MarkDistance", dial.Bind.MarkDistance, 0, 1),
                    Knob.Choice("FillFrom", dial.Bind.FillFrom, (Knob.NotSet, double.NaN), ("0.5", .5)),
                    Knob.Choice("Color", dial.Bind.Color, ("Accent", ThemeColor.Accent), ("Chart2", ThemeColor.Chart2), ("Chart5", ThemeColor.Chart5)),
                    Knob.Choice("Colors", dial.Bind.Colors, (Knob.NotSet, null), ("Blend", s_blend)),
                    Knob.Choice("Width", dial.Bind.Width, ("24", 24), ("40", 40), ("96", 96), ("160", 160)),
                    Knob.Switch("ShowsValue", dial.Bind.ShowsValue),
                    Knob.Switch("IsEndless", dial.Bind.IsEndless),
                    Knob.Switch("IsEnabled", dial.Bind.IsEnabled));
            },
            Examples =
            [
                new("Zero in the middle", "The track is filled from a value of its own, so a balance shows to which side it is.", static () => new HStack(
                    new Dial { Name = "Balance", Minimum = -100, Maximum = 100, FillFrom = 0, DefaultValue = 0, Value = -35, Width = 56 },
                    new Dial { Name = "Middle", Minimum = -12, Maximum = 12, Step = .5, FillFrom = 0, DefaultValue = 0, Value = 4.5, Width = 56, Color = ThemeColor.Chart5 }) { Spacing = 16 }),
                new("Without an end", "An angle goes around. The hand turns this one around its center, because the direction is the value.", static () => new Dial { Name = "Angle", Maximum = 360, Step = 1, Value = 45, IsEndless = true, MarkDistance = 45, ShowsValue = true, Width = 88 }),
                new("Names around it", "Each value has its name around the knob, and the one that is chosen is bright.", static () => new Dial { Name = "Wave", Maximum = 4, Step = 1, Value = 2, Marks = s_waves, Color = ThemeColor.Chart2 }),
                new("Moved by something else", "The thin arc is how far an oscillator can move the value, and the dot is where it is now. The scale gives each factor of ten the same room.", static () => new Dial { Name = "Cutoff", Minimum = 20, Maximum = 20_000, Scale = ValueScale.Logarithmic, Marks = s_frequencies, Value = 640, Modulation = .28, LiveValue = 1_600, Format = static value => $"{value:#,0} Hz", Width = 130 }),
                new("Lights around it", "With steps, each value has a light. Without a knob, the number has the room.", static () => new HStack(
                    new Dial { Name = "Voices", Minimum = 1, Maximum = 8, Step = 1, Value = 5, Kind = DialKind.Lights, Color = ThemeColor.Chart6, Width = 72 },
                    new Dial { Name = "Drive", Value = .72, Kind = DialKind.Lights, Colors = s_blend, Width = 72 },
                    new Dial { Name = "Volume", Value = .64, Kind = DialKind.Ring, ShowsValue = true, Format = static value => $"{value:P0}", Colors = s_blend, Width = 80 }) { Spacing = 16 }),
            ],
            Sample = ("DialSample.cs", DialSample.Create),
            Keys = [("Arrows", "One step"), ("Shift", "Ten times finer, with the arrows and with the hand"), ("Page Up, Page Down", "Ten steps"), ("Home, End", "To the ends"), ("Esc", "Goes back while the hand holds it"), ("Double click", "Goes to the usual value")],
            Guide = s_guide,
        },
    ];
}

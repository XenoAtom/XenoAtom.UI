// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Samples;
using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Pages;

/// <summary>What the person fills in.</summary>
internal static class EditPages
{
    private const string Group = "Edit";

    private const string Doc = "doc/values.md";

    public static GalleryPage[] All { get; } =
    [
        new("Text box", Group, Icons.Edit, "One line of text. It says at once what is wrong and what works.")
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
            Doc = "doc/text.md",
        },
        new("Search box", Group, Icons.Search, "A field for what somebody searches. It waits a moment after the last key, and says how many results there are.")
        {
            Stage = static () =>
            {
                var box = new SearchBox { Name = "Search", ResultCount = 2, TotalCount = 48, Width = 260 };
                return new Stage(
                    box,
                    Knob.Value("Term", () => box.Term),
                    Knob.Text("Text", box.Bind.Text),
                    Knob.Switch("IsEnabled", box.Bind.IsEnabled),
                    Knob.Number("Width", box.Bind.Width, 40, 600));
            },
            Sample = ("SearchBoxSample.cs", SearchBoxSample.Create),
            Keys = [("Esc", "Empties the field, and then goes to the results"), ("Down", "Goes to the results"), ("Enter", "Searches at once")],
            Doc = "doc/lists.md",
        },
        new("Number box", Group, Icons.Calculator, "A number that is written, dragged or changed by steps. It calculates 1024/3, and a wrong text never becomes a value.")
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
            Doc = Doc,
        },
        new("Field", Group, Icons.List, "A label, a control, and below it what helps or what is wrong. In a form all labels have one width.")
        {
            Stage = static () =>
            {
                var field = new Field("Host", new TextBox { Text = "melody.local" }) { Help = "A name or an address", Width = 280 };
                return new Stage(
                    field,
                    Knob.Text("Label", field.Bind.Label!),
                    Knob.Choice("Help", field.Bind.Help, (Knob.NotSet, null), ("A name or an address", "A name or an address")),
                    Knob.Choice("Error", field.Bind.Error, (Knob.NotSet, null), ("Nobody answers there.", "Nobody answers there.")),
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
            Doc = "doc/text.md",
        },
        new("Property grid", Group, Icons.Settings, "Names and values, each with the editor that fits its type. A dot brings the default back.")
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
                    new Property<string>("Process", new Computed<string>(() => restarts.Value ? "4182" : "None"), static _ => new TextBlock()) { Group = "Start" }) { Width = 340, Height = 300 };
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
                    return new VStack(button, new PropertyGrid(PropertyList.Of(button)) { ShowsSearch = true, Width = 340, Height = 320 }) { Spacing = 12 };
                }),
            ],
            Sample = ("PropertyGridSample.cs", PropertyGridSample.Create),
            Keys = [("Tab", "Goes to the next value, and to the dot of a changed one"), ("Enter, Space", "Open and close a group. On a dot, they bring the default back"), ("Left, Right", "On the line between names and values, move it")],
            Doc = Doc,
        },
        new("Password box", Group, Icons.Key, "A text that nobody sees, and that is never a string in memory. Screen readers and tools hear only that it is a password.")
        {
            Stage = static () =>
            {
                var box = new PasswordBox { Name = "Password", Placeholder = "Password", Width = 220 };
                return new Stage(box, Knob.Value("Length", () => $"{box.Length}"), Knob.Switch("IsEnabled", box.Bind.IsEnabled));
            },
            Sample = ("PasswordSample.cs", PasswordSample.Create),
            Doc = "doc/text.md",
        },
    ];
}

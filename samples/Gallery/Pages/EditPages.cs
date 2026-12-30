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
                    new TextBox { Name = "Search", Placeholder = "Search", Prefix = new Icon(Icons.Search), IsClearable = true, Text = "network", Width = 180 },
                    new TextBox { Name = "Wrong", Text = "melody local", Width = 180 }.Validate(static text => text.Contains(' ') ? "A name has no space." : null),
                    new TextBox { Name = "Fixed", Text = "Only to read", IsReadOnly = true, Width = 180 },
                    new TextBox { Name = "Off", Text = "Off", IsEnabled = false, Width = 180 }) { Spacing = 12, LineSpacing = 12 }),
            ],
            Sample = ("TextBoxSample.cs", TextBoxSample.Create),
            Keys = [("Enter", "Takes the text"), ("Esc", "Brings the last one back"), ("Shift + arrows", "Selects"), ("Double click", "Selects a word"), ("Right button, Menu key", "Undo, copy, paste and the rest")],
            Doc = "doc/text.md",
        },
        new("Number box", Group, Icons.Calculator, "A text box for a number, or for any type that can be read from a text. A wrong text never becomes a value.")
        {
            Examples =
            [
                new("Types", null, static () => new WrapStack(
                    TextBox.For<int>().Name("A whole number").Width(140).Value(42),
                    TextBox.For<double>().Name("A number").Width(140).Value(0.75),
                    TextBox.For<DateOnly>().Name("A date").Width(140).Value(new DateOnly(2027, 1, 7))) { Spacing = 12, LineSpacing = 12 }),
            ],
            Sample = ("NumberSample.cs", NumberSample.Create),
            Doc = "doc/text.md",
        },
        new("Field", Group, Icons.List, "A label, a control, and below it what helps or what is wrong. In a form all labels have one width.")
        {
            Stage = static () =>
            {
                var field = new Field("Host", new TextBox { Text = "melody.local" }) { Help = "A name or an address", Width = 360 };
                return new Stage(
                    field,
                    Knob.Text("Label", field.Bind.Label!),
                    Knob.Choice("Help", field.Bind.Help, ("null", null), ("A name or an address", "A name or an address")),
                    Knob.Choice("Error", field.Bind.Error, ("null", null), ("Nobody answers there.", "Nobody answers there.")),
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

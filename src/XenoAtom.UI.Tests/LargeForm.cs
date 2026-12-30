// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Tests;

/// <summary>A form with many fields, of all kinds of controls that a person changes. The benchmark opens it, and a test fills it in, once with the keyboard and once with the actions of a tool.</summary>
internal sealed class LargeForm
{
    /// <summary>How many kinds of fields follow each other.</summary>
    public const int Kinds = 10;

    private static readonly string[] s_rates = ["44.1 kHz", "48 kHz", "88.2 kHz", "96 kHz"];

    private readonly List<(string Name, Func<string> GetValue, Func<string?> GetError)> _fields = [];

    /// <summary>Creates a form.</summary>
    /// <param name="count">How many fields it has.</param>
    public LargeForm(int count)
    {
        var form = new Form();
        for (var i = 0; i < count; i++)
        {
            form.Add(CreateField(i));
        }

        Save = new Button("Save").Primary().Click(Submit);
        Content = new VStack(
            new ScrollViewer(form.Padding(12)).Grow(1),
            new HStack(Save, new TextBlock(() => Result.Value)) { Spacing = 8, Padding = new InsetsF64(12) }) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
    }

    public Visual Content { get; }

    public Button Save { get; }

    /// <summary>Gets what is below the form after a press on <see cref="Save"/>.</summary>
    public State<string> Result { get; } = new("");

    /// <summary>Gets the values that were saved. It is empty until all of them are right.</summary>
    public IReadOnlyList<string> Saved { get; private set; } = [];

    /// <summary>Gets what was wrong at the last press on <see cref="Save"/>.</summary>
    public IReadOnlyList<string> Errors { get; private set; } = [];

    private void Submit()
    {
        Errors = [.. _fields.Where(static field => field.GetError() is not null).Select(static field => $"{field.Name}: {field.GetError()}")];
        if (Errors.Count == 0)
        {
            Saved = [.. _fields.Select(static field => $"{field.Name} = {field.GetValue()}")];
        }

        Result.Value = Errors.Count == 0 ? "Saved" : $"{Errors.Count} to correct";
    }

    private Field CreateField(int index)
    {
        var (group, name) = ((index / Kinds) + 1, "");
        switch (index % Kinds)
        {
            case 0:
                name = $"Name {group}";
                var text = new State<string>("");
                var box = new TextBox().Text(text).Validate(static text => text.Length == 0 ? "Write a name." : null);
                return Add(box, () => text.Value, () => box.Error, "Other machines see it");
            case 1:
                name = $"Port {group}";
                var port = new State<int>(0);
                var portBox = TextBox.For<int>().Value(port).Validate(static port => port is < 1 or > 65535 ? "Use a number from 1 to 65535." : null);
                return Add(portBox, () => Format(port.Value), () => portBox.Error, "The server listens here");
            case 2:
                name = $"Threads {group}";
                var threads = new State<int>(4);
                var number = new NumberBox<int>(threads) { Minimum = 1, Maximum = 64 };
                return Add(number, () => Format(threads.Value), () => number.Error);
            case 3:
                name = $"Password {group}";
                var password = new PasswordBox().Validate(static text => text.Length < 4 ? "Use four letters or more." : null);
                var length = 0;
                return Add(password, () =>
                {
                    password.Use(characters => length = characters.Length);
                    return $"{length} letters";
                }, () => password.Error);
            case 4:
                name = $"Backup {group}";
                var backup = new State<bool>(false);
                return Add(new CheckBox("Each night").IsOn(backup), () => $"{backup.Value}", static () => null);
            case 5:
                name = $"Network {group}";
                var network = new State<bool>(true);
                return Add(new Switch().IsOn(network), () => $"{network.Value}", static () => null);
            case 6:
                name = $"Level {group}";
                var level = new State<double>(.5);
                return Add(new Slider(level) { Step = .1 }, () => level.Value.ToString("0.00", CultureInfo.InvariantCulture), static () => null);
            case 7:
                name = $"Density {group}";
                var density = new State<Density>(Density.Regular);
                return Add(new SegmentedControl<Density>(density, Density.Compact, Density.Regular, Density.Touch), () => $"{density.Value}", static () => null);
            case 8:
                name = $"Mode {group}";
                var mode = new State<int>(0);
                return Add(new RadioGroup<int>(mode, new RadioButton<int>(0, "Quiet"), new RadioButton<int>(1, "Loud")), () => Format(mode.Value), static () => null);
            default:
                name = $"Rate {group}";
                var rate = new State<string>("48 kHz");
                return Add(new Select<string>(rate, s_rates), () => rate.Value, static () => null);
        }

        Field Add(Visual control, Func<string> getValue, Func<string?> getError, string? help = null)
        {
            _fields.Add((name, getValue, getError));
            return new Field(name, control) { Help = help };
        }

        static string Format(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}

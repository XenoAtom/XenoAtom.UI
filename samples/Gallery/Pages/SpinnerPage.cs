// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Gallery.Looks;
using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace Gallery.Pages;

/// <summary>All looks of a spinner. The chosen one is large, and at work in the places where an app has one.</summary>
internal static class SpinnerPage
{
    private const double TileWidth = 88;

    /// <summary>All looks, in the order of the wall. An app names only the ones that it uses, and contains no other.</summary>
    public static SpinnerChoice[] Choices { get; } =
    [
        new("Sweep", SpinnerLooks.Sweep, "The one of Timbre, when an app says nothing. Good in each size."),
        new("Comet", SpinnerLooks.Comet, "Calm and even. Good in each size."),
        new("Dots", SpinnerLooks.Dots, "A light goes round, and each dot fades after it."),
        new("Spokes", SpinnerLooks.Spokes, "The one that everybody knows. The skin Draft has it."),
        new("Duet", SpinnerLooks.Duet, "Two pairs that go against each other. Best from 24 on."),
        new("Orbit", SpinnerLooks.Orbit, "For a connection to something far away. Best from 24 on."),
        new("Segments", SpinnerLooks.Segments, "Fits beside gauges."),
        new("Bounce", SpinnerLooks.Bounce, "Somebody writes an answer."),
        new("Swell", SpinnerLooks.Swell, "As quiet as Bounce is lively."),
        new("Grid", SpinnerLooks.Grid, "For blocks and tables that are computed."),
        new("Equalizer", SpinnerLooks.Equalizer, "Sound is made or read. Sharp in each size."),
        new("Wave", SpinnerLooks.Wave, "A signal comes in."),
        new("Voice", SpinnerLooks.Voice, "Somebody speaks, or something listens. Below 24 it has one line."),
        new("Fold", SpinnerLooks.Fold, "Files are packed or put together."),
        new("Ripple", SpinnerLooks.Ripple, "Something is searched nearby. Best from 24 on."),
        new("Metronome", SpinnerLooks.Metronome, "It keeps the time. Below 24 it has only the arm."),
    ];

    public static Stage CreateStage()
    {
        var (chosen, size, speed, color) = (new State<SpinnerChoice>(Choices[0]), new State<double>(64), new State<double>(1), new State<ThemeColor>(default));
        var wall = new Columns { ColumnWidth = TileWidth, IsTiled = true, Spacing = 4, LineSpacing = 4 }.FocusScope(FocusScope.Group);
        foreach (var choice in Choices)
        {
            wall.Add(new Button(new VStack(
                new Spinner { Look = choice.Look, Height = 32, HorizontalAlignment = HorizontalAlignment.Center, Margin = new InsetsF64(0, 8) },
                new TextBlock(choice.Name) { HorizontalAlignment = HorizontalAlignment.Center }).Spacing(4).HorizontalAlignment(HorizontalAlignment.Stretch))
                .Kind(ButtonKind.Quiet)
                .Name(choice.Name)
                .IsChecked(() => chosen.Value == choice)
                .Click(() => chosen.Value = choice)
                .Use(PictureButton.Default));
        }

        // As high as the largest one, so nothing below it moves with the size.
        var large = new VStack(
            new ZStack(Create("The chosen look").Height(size).HorizontalAlignment(HorizontalAlignment.Center).VerticalAlignment(VerticalAlignment.Center)) { Height = 112, HorizontalAlignment = HorizontalAlignment.Stretch },
            new TextBlock(() => chosen.Value.Text) { Color = ThemeColor.InkSoft, HorizontalAlignment = HorizontalAlignment.Center }).Spacing(8).HorizontalAlignment(HorizontalAlignment.Stretch);

        // On the button it always has the color of the text.
        var isInstalling = new State<bool>(true);
        var button = new Button(new HStack(
            new If(() => isInstalling.Value, () => new Spinner().Look(() => chosen.Value.Look).Speed(speed)),
            new TextBlock(() => isInstalling.Value ? "Installing" : "Install")) { Spacing = 8 }).Primary().Click(() => isInstalling.Value = !isInstalling.Value);
        var list = new Plate(new ZStack(
            new VStack("XenoAtom.Drawing", "XenoAtom.Reactive", "XenoAtom.Terminal", "XenoAtom.Logging").Spacing(6).Opacity(.3),
            Create("Reading the list").Height(32).HorizontalAlignment(HorizontalAlignment.Center).VerticalAlignment(VerticalAlignment.Center)) { HorizontalAlignment = HorizontalAlignment.Stretch }) { HorizontalAlignment = HorizontalAlignment.Stretch };

        // A look with less motion stands at the same place as one without speed.
        var still = new HStack(
            new Spinner { Name = "The look with less motion", Speed = 0, Height = 24 }.Look(() => chosen.Value.Look).Color(color),
            new TextBlock("Stands like this, and fades slowly") { Color = ThemeColor.InkSoft }) { Spacing = 8 };

        var uses = new Columns { ColumnWidth = 260, Spacing = 24, LineSpacing = 24 };
        uses.Add(large);
        uses.Add(new VStack(
            new WrapStack(new HStack(Create(), "Reading 214 packages") { Spacing = 8, VerticalAlignment = VerticalAlignment.Center }, button) { Spacing = 20, LineSpacing = 12 },
            list).Spacing(12).HorizontalAlignment(HorizontalAlignment.Stretch));
        return new Stage(
            new VStack(wall, uses).Spacing(20),
            Slide("Height", size, 16, 96, 8, 64, static value => value.ToString("0", CultureInfo.CurrentCulture)),
            Slide("Speed", speed, 0, 3, .25, 1, static value => value.ToString("0.##", CultureInfo.CurrentCulture)),
            Knob.Choice("Color", color, ("Its own", default), ("Accent", ThemeColor.Accent), ("Ok", ThemeColor.Ok), ("Text", ThemeColor.Ink)),
            new("Less motion", still)) { FillsWidth = true };

        Spinner Create(string? name = null) => new Spinner { Name = name }.Look(() => chosen.Value.Look).Speed(speed).Color(color);
    }

    private static Knob Slide(string name, State<double> value, double minimum, double maximum, double step, double normal, Func<double, string> format)
        => new(name, new HStack(
            new Slider(value) { Name = name, Minimum = minimum, Maximum = maximum, Step = step, DefaultValue = normal, Width = 160, Format = format },
            new TextBlock(() => format(value.Value)).Kind(TextKind.Numeric)).Spacing(12));
}

/// <summary>A look on the wall.</summary>
/// <param name="Name">Its name in <see cref="SpinnerLooks"/>.</param>
/// <param name="Look">The look.</param>
/// <param name="Text">What it is good for.</param>
internal sealed record SpinnerChoice(string Name, SpinnerLook Look, string Text);

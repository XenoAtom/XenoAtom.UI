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

/// <summary>All looks of a meter at the same level. The chosen one is large. Below it are meters as an app has them.</summary>
internal static class MeterPage
{
    private static readonly ColorScale s_zones = ColorScale.Zones((0, ThemeColor.Ok), (.7, ThemeColor.Caution), (.9, ThemeColor.Fault));
    private static readonly ColorScale s_blend = ColorScale.Blend((0, ThemeColor.Chart1), (.5, ThemeColor.Chart5), (1, ThemeColor.Chart3));
    private static readonly MeterPart[] s_parts = [new("Photos", .34), new("Apps", .18), new("System", .09)];

    /// <summary>All looks, in the order of the wall. An app names only the ones that it uses, and contains no other.</summary>
    public static MeterChoice[] Choices { get; } =
    [
        new("Marks", MeterLooks.Marks, "The one of Timbre, when an app says nothing. The light ends exactly at the value."),
        new("Solid", MeterLooks.Solid, "Calm. There is a space where a limit begins."),
        new("Line", MeterLooks.Line, "For a row of a list, below its name."),
        new("Blocks", MeterLooks.Blocks, "Large steps that can be read from far away."),
        new("Dots", MeterLooks.Dots, "As Blocks, but quieter."),
        new("Leaning", MeterLooks.Leaning, "Leans as the logo of Timbre does."),
        new("Marker", MeterLooks.Marker, "All zones stay in sight. For a value that belongs into one of them, such as a temperature."),
        new("Parts", MeterLooks.Parts, "Several values in one bar, with their names."),
        new("Battery", MeterLooks.Battery, "It changes its color when little is left, and has a bolt while the value rises."),
        new("Signal", MeterLooks.Signal, "How strong a connection is, beside its name."),
        new("Channel", MeterLooks.Channel, "Sound. The lamp at the end stays lit after a moment that was too loud."),
    ];

    public static Stage CreateStage()
    {
        var (chosen, value, runs, step) = (new State<MeterChoice>(Choices[1]), new State<double>(.62), new State<bool>(true), 0);
        var (colors, hasLimits, holdsPeak, fromMiddle, target, isVertical, color) = (new State<ColorScale?>(null), new State<bool>(true), new State<bool>(false), new State<bool>(false), new State<bool>(false), new State<bool>(false), new State<ThemeColor>(default));
        var wall = new Columns { ColumnWidth = 150, IsTiled = true, Spacing = 4, LineSpacing = 4 }.FocusScope(FocusScope.Group);
        foreach (var choice in Choices)
        {
            wall.Add(new Button(new VStack(
                new ZStack(Create(choice.Name, () => choice).HorizontalAlignment(choice.IsSmall ? HorizontalAlignment.Center : HorizontalAlignment.Stretch).VerticalAlignment(VerticalAlignment.Center)) { Height = 48, HorizontalAlignment = HorizontalAlignment.Stretch },
                new TextBlock(choice.Name) { HorizontalAlignment = HorizontalAlignment.Center }).Spacing(2).HorizontalAlignment(HorizontalAlignment.Stretch))
                .Kind(ButtonKind.Quiet)
                .Name(choice.Name)
                .IsChecked(() => chosen.Value == choice)
                .Click(() => chosen.Value = choice)
                .Use(PictureButton.Default));
        }

        // As high as a vertical one, so nothing below it moves.
        var large = new VStack(
            new ZStack(Create("The chosen look", () => chosen.Value)
                .IsVertical(isVertical)
                .Height(() => isVertical.Value ? 140 : chosen.Value.IsSmall ? 48 : double.NaN)
                .HorizontalAlignment(() => isVertical.Value || chosen.Value.IsSmall ? HorizontalAlignment.Center : HorizontalAlignment.Stretch)
                .VerticalAlignment(VerticalAlignment.Center)) { Height = 148, HorizontalAlignment = HorizontalAlignment.Stretch },
            new TextBlock(() => chosen.Value.Text) { Color = ThemeColor.InkSoft, HorizontalAlignment = HorizontalAlignment.Center }).Spacing(8).HorizontalAlignment(HorizontalAlignment.Stretch);

        var uses = new Columns { ColumnWidth = 280, Spacing = 24, LineSpacing = 24 };
        uses.Add(large);
        uses.Add(new VStack(CreateDisk(), CreateSound(), CreateDevice()).Spacing(12).HorizontalAlignment(HorizontalAlignment.Stretch));
        return new Stage(
            new Measuring(TimeSpan.FromMilliseconds(100), Go, new VStack(wall, uses).Spacing(20)),
            Knob.Switch("Runs by itself", runs),
            Slide("Value", value, 0, 1, .01, .62),
            Knob.Switch("Limits", hasLimits),
            Knob.Choice("Colors", colors, (Knob.NotSet, null), ("Zones", s_zones), ("Blend", s_blend)),
            Knob.Choice("Color", color, ("Its own", default), ("Accent", ThemeColor.Accent), ("Violet", ThemeColor.Chart5)),
            Knob.Switch("FillFrom the middle", fromMiddle),
            Knob.Switch("Target", target),
            Knob.Switch("HoldsPeak", holdsPeak),
            Knob.Switch("IsVertical", isVertical)) { FillsWidth = true };

        void Go()
        {
            if (runs.Value)
            {
                value.Value = Math.Clamp(Math.Round(.58 + (.24 * Math.Sin(++step / 9d)) + (.2 * Math.Sin(step / 2.3)), 2), 0, 1);
            }
        }

        Meter Create(string name, Func<MeterChoice> look) => new Meter { Name = name }
            .Look(() => look().Look)
            .Parts(() => look().Look is PartMeterLook ? s_parts : null)
            .Value(() => look().Look is PartMeterLook ? double.NaN : value.Value)
            .CautionFrom(() => HasLimits(look()) ? .7 : double.NaN)
            .FaultFrom(() => HasLimits(look()) ? .9 : double.NaN)
            .FillFrom(() => fromMiddle.Value ? .5 : double.NaN)
            .Target(() => target.Value ? .8 : double.NaN)
            .Colors(colors)
            .HoldsPeak(holdsPeak)
            .Color(color);

        // For a battery and a signal much is good.
        bool HasLimits(MeterChoice choice) => hasLimits.Value && !choice.IsSmall;
    }

    private static Plate CreateDisk() => Card(new VStack(
        new HStack(new TextBlock("Studio").Grow(1), new TextBlock("669 of 1,000 GB") { Color = ThemeColor.InkSoft }) { HorizontalAlignment = HorizontalAlignment.Stretch },
        new Meter { Name = "Studio", Look = MeterLooks.Parts, Maximum = 1000, Unit = "GB", Parts = [new("Recordings", 412), new("Samples", 168), new("Projects", 89)] }));

    private static Plate CreateSound()
    {
        // Now and then it is too loud for a moment.
        var (left, right, step) = (new State<double>(-20), new State<double>(-22), 0);
        var colors = ColorScale.Zones((-60, ThemeColor.Ok), (-12, ThemeColor.Caution), (-3, ThemeColor.Fault));
        return Card(new Measuring(TimeSpan.FromMilliseconds(80), Go, new VStack(Channel("Left", left), Channel("Right", right)) { Spacing = 6 }));

        void Go()
        {
            var beat = Math.Exp(-(step % 8) / 3d);
            var loud = step % 96 == 48 ? 5 : 0;
            left.Value = -26 + (17 * beat) + (5 * Math.Sin(step * 1.7)) + (loud * 6);
            right.Value = -27 + (15 * beat) + (6 * Math.Sin(step * 2.3));
            step++;
        }

        Visual Channel(string name, State<double> level) => new HStack(
            new TextBlock(name) { MinWidth = 40, Color = ThemeColor.InkSoft },
            new Meter { Name = name, Look = MeterLooks.Channel, Minimum = -60, Maximum = 0, Unit = "dB", Colors = colors, HoldsPeak = true, VerticalAlignment = VerticalAlignment.Center }.Value(() => level.Value).Grow(1)) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private static Plate CreateDevice() => Card(new VStack(
        new HStack(
            new TextBlock("Stage microphone").Grow(1),
            new Meter { Name = "Connection", Look = MeterLooks.Signal, Value = .7 },
            new Meter { Name = "Battery", Look = MeterLooks.Battery, Value = .64, Trend = ValueTrend.Rising }) { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch },
        new HStack(
            new TextBlock("Guitar").Grow(1),
            new Meter { Name = "Connection", Look = MeterLooks.Signal, Value = .3 },
            new Meter { Name = "Battery", Look = MeterLooks.Battery, Value = .12 }) { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch },
        new HStack(
            new TextBlock("Temperature of the amplifier").Grow(1),
            new Meter { Name = "Temperature", Look = MeterLooks.Marker, Minimum = 20, Maximum = 100, CautionFrom = 70, FaultFrom = 85, Value = 61, Unit = "°C", Width = 90, VerticalAlignment = VerticalAlignment.Center }) { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch }));

    private static Plate Card(Visual content)
    {
        content.HorizontalAlignment = HorizontalAlignment.Stretch;
        if (content is VStack stack)
        {
            stack.Spacing = 10;
        }

        return new Plate(content) { HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private static Knob Slide(string name, State<double> value, double minimum, double maximum, double step, double normal)
        => new(name, new HStack(
            new Slider(value) { Name = name, Minimum = minimum, Maximum = maximum, Step = step, DefaultValue = normal, Width = 160 },
            new TextBlock(() => value.Value.ToString("P0", CultureInfo.CurrentCulture)).Kind(TextKind.Numeric)).Spacing(12));
}

/// <summary>A look on the wall.</summary>
/// <param name="Name">Its name in <see cref="MeterLooks"/>.</param>
/// <param name="Look">The look.</param>
/// <param name="Text">What it is good for.</param>
internal sealed record MeterChoice(string Name, ControlRenderer<Meter> Look, string Text)
{
    /// <summary>Gets whether it keeps its proportions.</summary>
    public bool IsSmall => Look is BatteryMeterLook or SignalMeterLook;
}

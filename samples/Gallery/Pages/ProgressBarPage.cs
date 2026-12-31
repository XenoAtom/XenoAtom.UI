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

/// <summary>All looks of a progress bar at the same work. The chosen one is large, and in the places where an app has one.</summary>
internal static class ProgressBarPage
{
    private const double Megabytes = 214;
    private static readonly TimeSpan s_step = TimeSpan.FromMilliseconds(100);
    private static readonly string[] s_steps = ["Download", "Check", "Install"];
    private static readonly string[] s_files = ["Lisbon at night.jpg", "The bridge.jpg", "Market.jpg", "Tram 28.mp4", "Harbor.jpg", "Roofs.jpg", "Notes of the trip.txt", "Sunrise.mp4"];

    /// <summary>All looks, in the order of the wall. An app names only the ones that it uses, and contains no other.</summary>
    public static ProgressBarChoice[] Choices { get; } =
    [
        new("Leaning", ProgressBarLooks.Leaning, "The one of Timbre, when an app says nothing."),
        new("Solid", ProgressBarLooks.Solid, "Calm, with a soft light at its front. Good everywhere."),
        new("Line", ProgressBarLooks.Line, "For the edge of a pane or a tab."),
        new("Percent", ProgressBarLooks.Percent, "The number is in the bar, so it needs no text beside it."),
        new("Stripes", ProgressBarLooks.Stripes, "One sees that it is at work also when the value stands still for a while."),
        new("Blocks", ProgressBarLooks.Blocks, "For work that has parts, such as files."),
        new("Dots", ProgressBarLooks.Dots, "As Blocks, but quieter."),
        new("Wave", ProgressBarLooks.Wave, "Something flows: sound, a stream, a transfer."),
        new("Gradient", ProgressBarLooks.Gradient, "For the one bar that somebody looks at."),
        new("Steps", ProgressBarLooks.Steps, "Each step of the work has its name."),
        new("Ring", ProgressBarLooks.Ring, "For a tile, a picture that loads, or a line of text."),
    ];

    public static Stage CreateStage()
    {
        var (chosen, value, work, runs) = (new State<ProgressBarChoice>(Choices[1]), new State<double>(.42), new State<Work>(Work.Runs), new State<bool>(true));
        var (height, speed, color, hasSecond) = (new State<double>(double.NaN), new State<double>(1), new State<ThemeColor>(default), new State<bool>(false));
        var wall = new Columns { ColumnWidth = 150, IsTiled = true, Spacing = 4, LineSpacing = 4 }.FocusScope(FocusScope.Group);
        foreach (var choice in Choices)
        {
            wall.Add(new Button(new VStack(
                new ZStack(Create(choice.Name, () => choice.Look).HorizontalAlignment(choice.IsRing ? HorizontalAlignment.Center : HorizontalAlignment.Stretch).VerticalAlignment(VerticalAlignment.Center)) { Height = 48, HorizontalAlignment = HorizontalAlignment.Stretch },
                new TextBlock(choice.Name) { HorizontalAlignment = HorizontalAlignment.Center }).Spacing(2).HorizontalAlignment(HorizontalAlignment.Stretch))
                .Kind(ButtonKind.Quiet)
                .Name(choice.Name)
                .IsChecked(() => chosen.Value == choice)
                .Click(() => chosen.Value = choice)
                .Use(PictureButton.Default));
        }

        // As high as the highest one, so nothing below it moves.
        var large = new VStack(
            new ZStack(Create("The chosen look", () => chosen.Value.Look)
                .Height(() => chosen.Value.IsRing ? 88 : height.Value)
                .HorizontalAlignment(() => chosen.Value.IsRing ? HorizontalAlignment.Center : HorizontalAlignment.Stretch)
                .VerticalAlignment(VerticalAlignment.Center)) { Height = 96, HorizontalAlignment = HorizontalAlignment.Stretch },
            new TextBlock(() => chosen.Value.Text) { Color = ThemeColor.InkSoft, HorizontalAlignment = HorizontalAlignment.Center }).Spacing(8).HorizontalAlignment(HorizontalAlignment.Stretch);

        var download = Card(
            "Nocturne samples.zip",
            GetDownload,
            Create("Download", () => chosen.Value.Look),
            new Button(new TextBlock(() => work.Value == Work.Paused ? "Go on" : "Pause")).Kind(ButtonKind.Quiet).Click(() => work.Value = work.Value == Work.Paused ? Work.Runs : Work.Paused));
        var copy = Card(
            "Copy to Backup",
            () => work.Value == Work.Failed ? "The disk is full." : value.Value >= 1 ? $"{s_files.Length} files are copied" : s_files[Math.Min(s_files.Length - 1, (int)(value.Value * s_files.Length))],
            Create("Copy", () => chosen.Value.Look),
            null);

        var uses = new Columns { ColumnWidth = 280, Spacing = 24, LineSpacing = 24 };
        uses.Add(large);
        uses.Add(new VStack(download, copy).Spacing(12).HorizontalAlignment(HorizontalAlignment.Stretch));

        // Half a second at the end, so that somebody sees it.
        var pause = 0;
        return new Stage(
            new Measuring(s_step, Go, new VStack(wall, uses).Spacing(20)),
            Knob.Choice("State", work, ("At work", Work.Runs), ("Paused", Work.Paused), ("Failed", Work.Failed), ("Nobody knows", Work.Unknown)),
            Knob.Switch("Runs by itself", runs),
            Slide("Value", value, 0, 1, .01, .42, static number => number.ToString("P0", CultureInfo.CurrentCulture)),
            Knob.Switch("SecondValue", hasSecond),
            Knob.Choice("Height", height, (Knob.NotSet, double.NaN), ("4", 4), ("8", 8), ("16", 16), ("28", 28)),
            Knob.Choice("Color", color, ("Its own", default), ("Accent", ThemeColor.Accent), ("Violet", ThemeColor.Chart5), ("Text", ThemeColor.Ink)),
            Slide("Speed", speed, 0, 3, .25, 1, static number => number.ToString("0.##", CultureInfo.CurrentCulture))) { FillsWidth = true };

        void Go()
        {
            if (!runs.Value || work.Value != Work.Runs)
            {
                return;
            }

            if (value.Value < 1)
            {
                (value.Value, pause) = (Math.Min(1, Math.Round(value.Value + .01, 2)), 0);
            }
            else if (++pause == 25)
            {
                value.Value = 0;
            }
        }

        string GetDownload()
        {
            var done = value.Value * Megabytes;
            var perSecond = .01 * Megabytes / s_step.TotalSeconds;
            return work.Value switch
            {
                Work.Failed => "The server does not answer.",
                Work.Unknown => "Waiting for the server",
                Work.Paused => $"{done:0} of {Megabytes:0} MB, paused",
                _ when value.Value >= 1 => $"{Megabytes:0} MB are here",
                _ => $"{done:0} of {Megabytes:0} MB, {perSecond:0} MB/s, {Math.Ceiling((Megabytes - done) / perSecond):0} s left",
            };
        }

        ProgressBar Create(string name, Func<ControlRenderer<ProgressBar>> look) => new ProgressBar { Name = name, Steps = s_steps }
            .Look(() => look())
            .Value(() => work.Value == Work.Unknown ? null : value.Value)
            .SecondValue(() => hasSecond.Value ? Math.Min(1, value.Value + .2) : null)
            .IsPaused(() => work.Value == Work.Paused)
            .IsFailed(() => work.Value == Work.Failed)
            .Speed(speed)
            .Color(color);
    }

    private static Plate Card(string title, Func<string> text, ProgressBar bar, Button? action)
    {
        var head = new HStack(new TextBlock(title).Grow(1)) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
        if (action is not null)
        {
            head.Add(action);
        }

        return new Plate(new VStack(head, bar, new TextBlock(() => text()) { Color = ThemeColor.InkSoft }).Spacing(8).HorizontalAlignment(HorizontalAlignment.Stretch)) { HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private static Knob Slide(string name, State<double> value, double minimum, double maximum, double step, double normal, Func<double, string> format)
        => new(name, new HStack(
            new Slider(value) { Name = name, Minimum = minimum, Maximum = maximum, Step = step, DefaultValue = normal, Width = 160, Format = format },
            new TextBlock(() => format(value.Value)).Kind(TextKind.Numeric)).Spacing(12));

    private enum Work
    {
        Runs,
        Paused,
        Failed,
        Unknown,
    }
}

/// <summary>A look on the wall.</summary>
/// <param name="Name">Its name in <see cref="ProgressBarLooks"/>.</param>
/// <param name="Look">The look.</param>
/// <param name="Text">What it is good for.</param>
internal sealed record ProgressBarChoice(string Name, ControlRenderer<ProgressBar> Look, string Text)
{
    public bool IsRing => Look is RingProgressLook;
}

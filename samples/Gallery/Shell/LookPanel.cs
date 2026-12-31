// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Gallery.Looks;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Gallery.Shell;

/// <summary>The panel at the right: theme, accent and the rest. What the person chooses counts at once for the whole window.</summary>
internal static class LookPanel
{
    // Each time of the settings, with what a person sees of it.
    private static readonly (string Name, string Hint, Func<MotionSettings, Motion> Get, Func<MotionSettings, Motion, MotionSettings> Set)[] s_times =
    [
        ("Opens", "MotionSettings.Open: a menu, a list, a hint, a message", static times => times.Open, static (times, motion) => times with { Open = motion }),
        ("Closes", "MotionSettings.Close: the same when it goes", static times => times.Close, static (times, motion) => times with { Close = motion }),
        ("Dialog", "MotionSettings.Dialog", static times => times.Dialog, static (times, motion) => times with { Dialog = motion }),
        ("Makes room", "MotionSettings.Room: what stands below something that opens", static times => times.Room, static (times, motion) => times with { Room = motion }),
        ("Glides", "MotionSettings.Glide: the thumb of a switch, a tick, a mark", static times => times.Glide, static (times, motion) => times with { Glide = motion }),
        ("Pointer leaves", "MotionSettings.State: the light on a button", static times => times.State, static (times, motion) => times with { State = motion }),
        ("Colors", "MotionSettings.Look: another theme or accent", static times => times.Look, static (times, motion) => times with { Look = motion }),
        ("Wheel and keys", "MotionSettings.Scroll", static times => times.Scroll, static (times, motion) => times with { Scroll = motion }),
    ];

    public static Visual Create(GalleryLook look)
    {
        return new VStack(
            new TextBlock("Look").Kind(TextKind.Title),
            Row("Theme", new VStack(
                new HStack(
                    Picture(look, ThemeChoice.Nocturne, Theme.Nocturne),
                    Picture(look, ThemeChoice.Aubade, Theme.Aubade),
                    Picture(look, ThemeChoice.Marcato, Theme.Marcato)).FocusScope(FocusScope.Group),
                new Button("As the system").IsChecked(() => look.Theme.Value == ThemeChoice.System).Click(() => Set(look, look.Theme, ThemeChoice.System)).HorizontalAlignment(HorizontalAlignment.Stretch)).Spacing(6)),
            Row("Accent", CreateAccents(look)),
            Row("Density", Choices(look, look.Density, Density.Compact, Density.Regular, Density.Touch)),
            Row("Text size", Choices(look, look.TextSize, 100, 125, 150, 200)),
            Row("Skin", Choices(look, look.Skin, SkinChoice.Timbre, SkinChoice.Draft)),
            Row("Direction", Choices(look, new SegmentedControl<bool>(look.IsRightToLeft, static value => value ? "Right to left" : "Left to right", false, true))),
            new TextBlock("Motion").Kind(TextKind.Title),
            Row("All motion", Choices(look, look.Motion, MotionChoice.System, MotionChoice.Full, MotionChoice.Less)),
            Row("Speed", Choices(look, new SegmentedControl<int>(look.Speed, static value => $"{value} %", 10, 50, 100, 200))),
            new Collapsible("Times", () => CreateTimes(look)) { IndentsContent = false }.Summary(() => s_times.Count(time => time.Get(look.Times.Value) != time.Get(MotionSettings.Default)) is > 0 and var count ? $"{count} changed" : null))
        {
            Spacing = 16,
            Padding = new InsetsF64(16),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
    }

    private static Visual Row(string title, Visual editor)
        => new VStack(new TextBlock(title).Kind(TextKind.Overline).Color(ThemeColor.InkFaint), editor).Spacing(6).HorizontalAlignment(HorizontalAlignment.Stretch);

    private static Visual Choices<T>(GalleryLook look, State<T> state, params ReadOnlySpan<T> values) => Choices(look, new SegmentedControl<T>(state, values));

    private static Visual Choices<T>(GalleryLook look, SegmentedControl<T> choices) => choices.OnChosen(_ => look.Apply()).HorizontalAlignment(HorizontalAlignment.Stretch);

    private static Visual Picture(GalleryLook look, ThemeChoice choice, Theme theme)
        => new Button(new VStack(new ThemePicture().Use(theme), new TextBlock(theme.Name)).Spacing(4))
            .Kind(ButtonKind.Quiet)
            .Name(theme.Name)
            .IsChecked(() => look.Theme.Value == choice)
            .Click(() => Set(look, look.Theme, choice))
            .Grow(1)
            .Use(PictureButton.Default);

    private static Visual CreateAccents(GalleryLook look)
    {
        var row = new HStack().FocusScope(FocusScope.Group);
        foreach (var (name, color) in GalleryLook.Accents)
        {
            row.Add(new Button { Kind = ButtonKind.Quiet }
                .Name(name)
                .Tooltip(name)
                .IsChecked(() => look.Accent.Value == name)
                .Click(() => Set(look, look.Accent, name))
                .Use(new SwatchButton(color is { } value ? value : null)));
        }

        return row;
    }

    private static Visual CreateTimes(GalleryLook look)
    {
        var rows = new VStack { Spacing = 6, HorizontalAlignment = HorizontalAlignment.Stretch }.IsEnabled(() => look.Motion.Value != MotionChoice.Less);
        foreach (var time in s_times)
        {
            var choice = new Select<Motion>(default, GetText, Motion.None, Motion.Grace, Motion.Sixteenth, Motion.DottedSixteenth, Motion.Eighth, Motion.Quarter) { Name = time.Name }
                .Value(() => time.Get(look.Times.Value))
                .OnChosen(e => Set(look, look.Times, time.Set(look.Times.Value, e.Value)))
                .Width(() => 104 * look.TextScale);
            rows.Add(new EdgeLayout().Right(choice).Center(new TextBlock(time.Name) { Color = ThemeColor.InkSoft, VerticalAlignment = VerticalAlignment.Center }).HorizontalAlignment(HorizontalAlignment.Stretch).Tooltip(time.Hint));
        }

        rows.Add(new WrapStack(
            new Button("Reset").Tooltip("The times that an app has when it says nothing").Click(() => Set(look, look.Times, MotionSettings.Default)).IsEnabled(() => look.Times.Value != MotionSettings.Default).Grow(1),
            new Button("All at once").Tooltip("MotionSettings.None: no control moves by itself").Click(() => Set(look, look.Times, MotionSettings.None)).IsEnabled(() => look.Times.Value != MotionSettings.None).Grow(1)).Spacing(6).HorizontalAlignment(HorizontalAlignment.Stretch));
        return rows;

        static string GetText(Motion motion) => motion == Motion.None ? "At once" : string.Create(CultureInfo.CurrentCulture, $"{motion.Duration.TotalMilliseconds:0} ms");
    }

    private static void Set<T>(GalleryLook look, State<T> state, T value)
    {
        state.Value = value;
        look.Apply();
    }
}

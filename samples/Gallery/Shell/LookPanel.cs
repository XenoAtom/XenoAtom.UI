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
            Row("Speed", Choices(look, new SegmentedControl<int>(look.Speed, static value => $"{value} %", 10, 50, 100, 200))),
            Row("Times", CreateTimes(look)),
            Row("All motion", Choices(look, look.Motion, MotionChoice.System, MotionChoice.Full, MotionChoice.Less)))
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
            row.Add(new Button()
                .Name(name)
                .Tooltip(name)
                .IsChecked(() => look.Accent.Value == name)
                .Click(() => Set(look, look.Accent, name))
                .Use(new SwatchButton(color is { } value ? value : null)));
        }

        return row;
    }

    // Each time of the settings, with what a person sees of it.
    private static Visual CreateTimes(GalleryLook look)
    {
        return new VStack(
            Time("Opens", "MotionSettings.Open: a menu, a list, a hint, a message", static times => times.Open, static (times, motion) => times with { Open = motion }),
            Time("Closes", "MotionSettings.Close: the same when it goes", static times => times.Close, static (times, motion) => times with { Close = motion }),
            Time("Dialog", "MotionSettings.Dialog", static times => times.Dialog, static (times, motion) => times with { Dialog = motion }),
            Time("Makes room", "MotionSettings.Room: what stands below something that opens", static times => times.Room, static (times, motion) => times with { Room = motion }),
            Time("Glides", "MotionSettings.Glide: the thumb of a switch, a tick, a mark", static times => times.Glide, static (times, motion) => times with { Glide = motion }),
            Time("Pointer leaves", "MotionSettings.State: the light on a button", static times => times.State, static (times, motion) => times with { State = motion }),
            Time("Colors", "MotionSettings.Look: another theme or accent", static times => times.Look, static (times, motion) => times with { Look = motion }),
            Time("Wheel and keys", "MotionSettings.Scroll", static times => times.Scroll, static (times, motion) => times with { Scroll = motion }),
            new WrapStack(
                new Button("Reset").Tooltip("The times that an app has when it says nothing").Click(() => Set(look, look.Times, MotionSettings.Default)).IsEnabled(() => look.Times.Value != MotionSettings.Default).Grow(1),
                new Button("All at once").Tooltip("MotionSettings.None: no control moves by itself").Click(() => Set(look, look.Times, MotionSettings.None)).IsEnabled(() => look.Times.Value != MotionSettings.None).Grow(1)).Spacing(6).HorizontalAlignment(HorizontalAlignment.Stretch))
            .Spacing(6)
            .HorizontalAlignment(HorizontalAlignment.Stretch)
            .IsEnabled(() => look.Motion.Value != MotionChoice.Less);

        Visual Time(string name, string hint, Func<MotionSettings, Motion> get, Func<MotionSettings, Motion, MotionSettings> set)
        {
            var choice = new Select<Motion>(default, GetText, Motion.None, Motion.Grace, Motion.Sixteenth, Motion.DottedSixteenth, Motion.Eighth, Motion.Quarter) { Name = name }
                .Value(() => get(look.Times.Value))
                .OnChosen(e => Set(look, look.Times, set(look.Times.Value, e.Value)))
                .Width(() => 104 * look.TextScale);
            return new EdgeLayout().Right(choice).Center(new TextBlock(name) { Color = ThemeColor.InkSoft, VerticalAlignment = VerticalAlignment.Center }).HorizontalAlignment(HorizontalAlignment.Stretch).Tooltip(hint);
        }

        static string GetText(Motion motion) => motion == Motion.None ? "At once" : string.Create(CultureInfo.CurrentCulture, $"{motion.Duration.TotalMilliseconds:0} ms");
    }

    private static void Set<T>(GalleryLook look, State<T> state, T value)
    {
        state.Value = value;
        look.Apply();
    }
}

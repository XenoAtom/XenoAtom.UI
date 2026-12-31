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
            Row("Speed of motion", Choices(look, new SegmentedControl<int>(look.Speed, static value => $"{value} %", 10, 50, 100, 200))),
            Row("Controls", Choices(look, new SegmentedControl<bool>(look.MovesControls, static value => value ? "Move" : "At once", true, false))),
            Row("Wheel and keys", Choices(look, new SegmentedControl<bool>(look.HasSoftScrolling, static value => value ? "Soft" : "At once", false, true))),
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

    private static void Set<T>(GalleryLook look, State<T> state, T value)
    {
        state.Value = value;
        look.Apply();
    }
}

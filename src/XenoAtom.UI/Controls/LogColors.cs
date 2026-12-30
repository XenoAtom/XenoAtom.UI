// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;

namespace XenoAtom.UI.Controls;

/// <summary>Finds the colors in which a line of a program is shown. All of them can be read on the ground of the theme, whatever the program wants.</summary>
internal static class LogColors
{
    private const double Contrast = 4.55;
    private const int BoldWeight = 700;

    /// <summary>Gets whether a theme shows the colors of programs. In high contrast only those of the theme are there.</summary>
    private static bool AreShown(Theme theme) => theme.Mode != ThemeMode.HighContrast;

    /// <summary>Makes a span of a text from the style of a program.</summary>
    public static TextSpan CreateSpan(int start, int length, in LogStyle style, Theme theme, bool hasColors)
    {
        var decorations = ((style.Marks & LogMarks.Underline) != 0 ? TextDecorations.Underline : 0) | ((style.Marks & LogMarks.Strikethrough) != 0 ? TextDecorations.Strikethrough : 0);
        return new TextSpan(start, length)
        {
            Color = hasColors && AreShown(theme) ? GetInk(style, theme) : default,
            Weight = (style.Marks & LogMarks.Bold) != 0 ? BoldWeight : 0,
            Decorations = decorations,
        };
    }

    /// <summary>Gets what is behind the letters, or nothing special.</summary>
    public static ThemeColor? GetGround(in LogStyle style, Theme theme)
    {
        if (!AreShown(theme))
        {
            return null;
        }

        if ((style.Marks & LogMarks.Inverse) != 0)
        {
            return style.Ink == 0 ? ThemeColor.Ink : LogStyle.GetColor(style.Ink);
        }

        return style.Ground == 0 ? null : LogStyle.GetColor(style.Ground);
    }

    private static ThemeColor GetInk(in LogStyle style, Theme theme)
    {
        if (GetGround(style, theme) is { } ground)
        {
            var wanted = (style.Marks & LogMarks.Inverse) != 0 ? style.Ground : style.Ink;
            return GetReadable(wanted == 0 ? theme[ThemeColor.Plate] : LogStyle.GetColor(wanted), theme[ground]);
        }

        var isFaint = (style.Marks & LogMarks.Faint) != 0;
        return style.Ink == 0
            ? isFaint ? ThemeColor.InkFaint : default
            : LogStyle.GetIndex(style.Ink) switch
            {
                // The names of these colors are what counts, and a theme has the same ones.
                1 or 9 => ThemeColor.FaultInk,
                2 or 10 => ThemeColor.OkInk,
                3 or 11 => ThemeColor.CautionInk,
                4 or 12 => ThemeColor.AccentInk,
                7 or 15 => isFaint ? ThemeColor.InkFaint : ThemeColor.Ink,
                0 or 8 => ThemeColor.InkFaint,
                _ => GetReadable(LogStyle.GetColor(style.Ink), theme[ThemeColor.Plate]),
            };
    }

    /// <summary>Gets the nearest color between the wanted one and white or black that can be read.</summary>
    private static Color GetReadable(Color color, Color ground)
    {
        if (ThemeColors.GetContrast(color, ground) >= Contrast)
        {
            return color;
        }

        var (white, black) = (Color.FromSrgb(255, 255, 255), Color.FromSrgb(0, 0, 0));
        var end = ThemeColors.GetContrast(white, ground) > ThemeColors.GetContrast(black, ground) ? white : black;
        var (least, most) = (0.0, 1.0);
        for (var i = 0; i < 6; i++)
        {
            var middle = (least + most) / 2;
            (least, most) = ThemeColors.GetContrast(Color.Lerp(color, end, middle), ground) >= Contrast ? (least, middle) : (middle, most);
        }

        return Color.Lerp(color, end, most);
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>
/// The sizes and the text of a theme. The layout sees only them, so a theme that differs only in its colors needs no layout.
/// </summary>
public sealed record ThemeSizes
{
    private static readonly ThemeSizes s_compact = new() { Control = 24, Row = 24, MenuRow = 22, TextScale = 12 / 13d };
    private static readonly ThemeSizes s_regular = new() { Control = 28, Row = 28, MenuRow = 26, TextScale = 1 };
    private static readonly ThemeSizes s_touch = new() { Control = 40, Row = 44, MenuRow = 40, TextScale = 15 / 13d, Icon = 18, SmallIcon = 16 };

    private ThemeSizes()
    {
    }

    /// <summary>Gets the height of a control.</summary>
    public double Control { get; internal init; }

    /// <summary>Gets the height of a row in a list.</summary>
    public double Row { get; internal init; }

    /// <summary>Gets the height of a row in a menu.</summary>
    public double MenuRow { get; internal init; }

    /// <summary>Gets the factor for the size of each text.</summary>
    public double TextScale { get; internal init; }

    /// <summary>Gets the space at the left and right side inside of a control.</summary>
    public double ControlPadding { get; internal init; } = 12;

    /// <summary>Gets the radius of the corners of a control.</summary>
    public double ControlRadius { get; internal init; } = 6;

    /// <summary>Gets the radius of the corners of a row that is chosen in a menu or in a list.</summary>
    public double ChoiceRadius { get; internal init; } = 5;

    /// <summary>Gets the radius of the corners of what moves in a control, such as the thumb of a slider.</summary>
    public double CapRadius { get; internal init; } = 3;

    /// <summary>Gets the size of an icon that stands alone.</summary>
    public double Icon { get; internal init; } = 16;

    /// <summary>Gets the size of an icon beside a text, such as in a button or in a menu.</summary>
    public double SmallIcon { get; internal init; } = 14;

    /// <summary>Gets the size of a lamp that shows a state.</summary>
    public double Lamp { get; internal init; } = 7;

    /// <summary>Gets the radius of the corners of a window.</summary>
    public double WindowRadius { get; internal init; } = 12;

    /// <summary>Gets the distance between two plates.</summary>
    public double Seam { get; internal init; } = 3;

    /// <summary>Gets the radius of a plate. Its corners have the same center as those of the window.</summary>
    public double PlateRadius => WindowRadius - Seam;

    /// <summary>Gets the fonts of each text, or <see langword="null"/> for those of <see cref="ThemeFonts.Default"/>.</summary>
    internal ThemeFonts? Fonts { get; init; }

    /// <summary>Gets the sizes of a density.</summary>
    /// <param name="density">The density.</param>
    /// <returns>The sizes.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="density"/> is not one of the densities.</exception>
    public static ThemeSizes Get(Density density) => density switch
    {
        Density.Compact => s_compact,
        Density.Regular => s_regular,
        Density.Touch => s_touch,
        _ => throw new ArgumentOutOfRangeException(nameof(density), density, "This density does not exist."),
    };

    /// <summary>Gets the sizes of a density for a user who wants larger texts.</summary>
    /// <param name="density">The density.</param>
    /// <param name="textScale">The factor for each text.</param>
    /// <returns>The sizes. A control grows as much as the line of text in it, and an icon as much as the text beside it. The space around them stays.</returns>
    internal static ThemeSizes Get(Density density, double textScale)
    {
        var sizes = Get(density);
        if (textScale == 1)
        {
            return sizes;
        }

        var scaled = sizes with { TextScale = sizes.TextScale * textScale };
        var growth = scaled.GetText(TextKind.Body).LineHeight - sizes.GetText(TextKind.Body).LineHeight;
        return scaled with
        {
            Control = sizes.Control + growth,
            Row = sizes.Row + growth,
            MenuRow = sizes.MenuRow + growth,
            Icon = Math.Round(sizes.Icon * textScale),
            SmallIcon = Math.Round(sizes.SmallIcon * textScale),
            Lamp = Math.Round(sizes.Lamp * textScale),
        };
    }

    /// <summary>Gets how a kind of text looks.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The size, the weight and the voice.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not one of the kinds.</exception>
    public ThemeText GetText(TextKind kind)
    {
        ThemeText text = kind switch
        {
            TextKind.Display => new(34, 40, 700, false) { LetterSpacing = -.68 },
            TextKind.Headline => new(26, 32, 650, false) { LetterSpacing = -.39 },
            TextKind.Title => new(20, 26, 650, false) { LetterSpacing = -.2 },
            TextKind.Heading => new(16, 20, 650, false) { LetterSpacing = -.08 },
            TextKind.Subheading => new(13, 18, 600, false),
            TextKind.BodyLarge => new(15, 24, 400, false),
            TextKind.Body => new(13, 18, 400, false),
            TextKind.BodySmall => new(12, 16, 400, false),
            TextKind.Label => new(13, 18, 500, false),
            TextKind.LabelStrong => new(13, 18, 600, false),
            TextKind.Caption => new(11.5, 16, 400, true),
            TextKind.Overline => new(10.5, 16, 500, true) { LetterSpacing = .63, IsCapitals = true },
            TextKind.Code => new(12.5, 18, 400, true),
            TextKind.Numeric => new(12.5, 18, 500, true),
            TextKind.Readout => new(20, 24, 600, true) { LetterSpacing = -.2 },
            TextKind.Inherited => new(13, 18, 400, false),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "This kind of text does not exist."),
        };
        text = text with { Fonts = Fonts };
        return TextScale == 1
            ? text
            : text with { Size = text.Size * TextScale, LineHeight = Math.Round(text.LineHeight * TextScale), LetterSpacing = text.LetterSpacing * TextScale };
    }
}

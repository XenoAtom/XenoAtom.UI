// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>
/// Colors by role, sizes, fonts and a tempo. It knows no control: a renderer asks for <see cref="ThemeColor.Accent"/>, and not for the color of a button.
/// </summary>
/// <remarks>
/// <code>
/// app.Use(Theme.Nocturne.WithAccent(Color.FromOklch(.74, .15, 152)));
/// app.Use(app.Theme with { Density = Density.Compact, Tempo = 144 });
/// </code>
/// </remarks>
public sealed record Theme
{
    private Theme(string name, ThemeMode mode, ThemeColors colors)
    {
        Name = name;
        Mode = mode;
        Colors = colors;
    }

    /// <summary>Gets the dark theme of Timbre.</summary>
    public static Theme Nocturne { get; } = new("Nocturne", ThemeMode.Dark, ThemeColors.Create(isDark: true, null, null));

    /// <summary>Gets the light theme of Timbre.</summary>
    public static Theme Aubade { get; } = new("Aubade", ThemeMode.Light, ThemeColors.Create(isDark: false, null, null));

    /// <summary>Gets the theme of Timbre with a high contrast.</summary>
    public static Theme Marcato { get; } = new("Marcato", ThemeMode.HighContrast, ThemeColors.HighContrast);

    /// <summary>Gets the name.</summary>
    public string Name { get; init; }

    /// <summary>Gets the kind of light.</summary>
    public ThemeMode Mode { get; }

    /// <summary>Gets how much room controls take.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not one of the densities.</exception>
    public Density Density
    {
        get;
        init => (field, Sizes) = (value, CreateSizes(value, Fonts));
    } = Density.Regular;

    /// <summary>Gets the fonts. By default <see cref="ThemeFonts.Default"/>.</summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    public ThemeFonts Fonts
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            (field, Sizes) = (value, CreateSizes(Density, value));
        }
    } = ThemeFonts.Default;

    /// <summary>Gets the beats per minute that all motions follow.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a positive number.</exception>
    public double Tempo
    {
        get;
        init => field = value > 0 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "A tempo is a positive number.");
    } = 120;

    /// <summary>Gets the sizes of <see cref="Density"/>, and the texts with the <see cref="Fonts"/>.</summary>
    public ThemeSizes Sizes { get; private init; } = ThemeSizes.Get(Density.Regular);

    /// <summary>Gets the width of the lines around controls. Only a theme with a high contrast has them.</summary>
    public double Outline => Mode == ThemeMode.HighContrast ? 1 : 0;

    /// <summary>Gets the shade below a key. It is transparent in a theme without light.</summary>
    public Color KeyShade => Mode switch
    {
        ThemeMode.Dark => Drawing.Colors.Black.WithAlpha(.35),
        ThemeMode.Light => Color.FromOklch(.34, .05, 258, .17),
        _ => Drawing.Colors.Transparent,
    };

    /// <summary>Gets the shade below the upper edge of a well, such as a field for text. It is transparent in a theme without light.</summary>
    public Color WellShade => Mode switch
    {
        ThemeMode.Dark => Drawing.Colors.Black.WithAlpha(.55),
        ThemeMode.Light => Color.FromOklch(.34, .05, 258, .2),
        _ => Drawing.Colors.Transparent,
    };

    /// <summary>Gets the light on the plate below a well. It is transparent in a theme without light.</summary>
    public Color WellLight => Mode switch
    {
        ThemeMode.Dark => Color.FromSrgb(0x26, 0x2C, 0x38),
        ThemeMode.Light => Drawing.Colors.White,
        _ => Drawing.Colors.Transparent,
    };

    /// <summary>Gets the shadow of what floats above the plates, such as a menu. It is transparent in a theme without light.</summary>
    public Shadow FloatShadow => Mode == ThemeMode.HighContrast ? default : new Shadow { Color = FloatColor(.55, .26), Offset = new SizeF64(0, 14), Blur = 38 };

    /// <summary>Gets the smaller shadow close to what floats. It is transparent in a theme without light.</summary>
    public Shadow FloatContact => Mode == ThemeMode.HighContrast ? default : new Shadow { Color = FloatColor(.4, .16), Offset = new SizeF64(0, 3), Blur = 9 };

    /// <summary>Gets the color of the line around what floats. It is transparent in a theme without light, which has <see cref="Outline"/>.</summary>
    public Color FloatEdge => Mode == ThemeMode.HighContrast ? Drawing.Colors.Transparent : FloatColor(.45, .2);

    /// <summary>Gets the color over all that is behind a dialog.</summary>
    public Color Scrim => Mode == ThemeMode.HighContrast ? Drawing.Colors.Black.WithAlpha(.75) : FloatColor(.55, .34);

    private ThemeColors Colors { get; init; }

    /// <summary>Gets the color of a role.</summary>
    /// <param name="color">The role, or a color, which comes back as it is.</param>
    /// <returns>The color. For <see cref="ThemeColor.Inherited"/> it is the one of <see cref="ThemeColor.Ink"/>.</returns>
    public Color this[ThemeColor color] => color.Role switch
    {
        ColorRole.None => color.Color,
        ColorRole.Inherited => Colors[ColorRole.Ink],
        _ => Colors[color.Role],
    };

    /// <summary>Creates a theme from two colors.</summary>
    /// <param name="accent">What the user does: focus, the main action, a value that is set.</param>
    /// <param name="signal">What the machine does: progress, live curves.</param>
    /// <param name="isDark">Whether the theme is dark.</param>
    /// <returns>The theme. Only the hue and the strength of the two colors count, so each text can be read as in Timbre.</returns>
    public static Theme FromSeed(Color accent, Color signal, bool isDark)
        => new("Seed", isDark ? ThemeMode.Dark : ThemeMode.Light, ThemeColors.Create(isDark, accent, signal));

    /// <summary>Creates the same theme with another accent. The colors that depend on it follow, and keep their contrast.</summary>
    /// <param name="accent">The color. Only its hue and its strength count.</param>
    /// <returns>The new theme. The one with a high contrast stays as it is.</returns>
    public Theme WithAccent(Color accent)
        => Mode == ThemeMode.HighContrast ? this : this with { Colors = ThemeColors.Create(Mode == ThemeMode.Dark, accent, Colors[ColorRole.Signal]) };

    private static ThemeSizes CreateSizes(Density density, ThemeFonts fonts)
    {
        var sizes = ThemeSizes.Get(density);
        return fonts == ThemeFonts.Default ? sizes : sizes with { Fonts = fonts };
    }

    private Color FloatColor(double dark, double light) => Mode == ThemeMode.Dark ? Drawing.Colors.Black.WithAlpha(dark) : Color.FromSrgb(0x27, 0x39, 0x52).WithAlpha(light);
}

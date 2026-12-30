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
    /// <summary>The most layers that an edge has.</summary>
    internal const int MaxReliefLayers = 3;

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
        init => (field, Sizes) = (value, CreateSizes(value, TextScale, Fonts));
    } = Density.Regular;

    /// <summary>
    /// Gets the factor for the size of each text, for a user who wants to read larger ones. Controls grow with their text. By default 1; Timbre is made for up to 2.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not from 0.5 to 3.</exception>
    public double TextScale
    {
        get;
        init
        {
            field = value is >= .5 and <= 3 ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The scale of the text is from 0.5 to 3.");
            Sizes = CreateSizes(Density, value, Fonts);
        }
    } = 1;

    /// <summary>Gets the fonts. By default <see cref="ThemeFonts.Default"/>.</summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    public ThemeFonts Fonts
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            (field, Sizes) = (value, CreateSizes(Density, TextScale, value));
        }
    } = ThemeFonts.Default;

    /// <summary>Gets the beats per minute that all motions follow.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a positive number.</exception>
    public double Tempo
    {
        get;
        init => field = value > 0 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "A tempo is a positive number.");
    } = 120;

    /// <summary>
    /// Gets whether controls move and fade by themselves. By default <see langword="false"/>: what the user does is there in the next frame.
    /// </summary>
    /// <remarks>
    /// <para>
    /// With <see langword="true"/> a hover fades away, the thumb of a switch glides, a step of the wheel has a short way, what floats comes and goes softly, and so does
    /// another theme. All of it follows <see cref="Tempo"/>.
    /// </para>
    /// <para>
    /// It does not count for what the app itself gives a <see cref="Motion"/>, for what the machine does, such as a <see cref="Controls.Spinner"/> or the steps of a
    /// <see cref="Controls.ProgressBar"/>, or for a finger that throws something. <see cref="Application.ReducesMotion"/> does.
    /// </para>
    /// <code>
    /// app.Use(app.Theme with { AnimatesControls = true });
    /// </code>
    /// </remarks>
    public bool AnimatesControls { get; init; }

    /// <summary>Gets the sizes of <see cref="Density"/>, with texts of <see cref="TextScale"/> and the <see cref="Fonts"/>.</summary>
    public ThemeSizes Sizes { get; private init; } = ThemeSizes.Get(Density.Regular);

    /// <summary>
    /// Gets the large shadow of what floats above the plates, such as a menu. It lies on what is behind, so it does not belong to <see cref="Relief.Float"/>. In a high
    /// contrast it is transparent, and takes the same room.
    /// </summary>
    public Shadow FloatShadow => (Mode == ThemeMode.HighContrast ? new Shadow { Color = Drawing.Colors.Transparent } : Shade(.55, .26)) with { Offset = new SizeF64(0, 14), Blur = 38 };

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
    /// <returns>The theme. Only the hue and the strength of the two colors count, and not how light or translucent they are, so each text can be read as in Timbre.</returns>
    /// <exception cref="ArgumentException">A color has a number that is not finite.</exception>
    public static Theme FromSeed(Color accent, Color signal, bool isDark)
        => new("Seed", isDark ? ThemeMode.Dark : ThemeMode.Light, ThemeColors.Create(isDark, accent, signal));

    /// <summary>
    /// Creates the same theme with another accent. The colors that depend on it follow, and keep a contrast in which each text can be read. When the accent looks like the
    /// color of what the machine does, that one becomes azure.
    /// </summary>
    /// <param name="accent">The color. Only its hue and its strength count, and not how light or translucent it is.</param>
    /// <returns>The new theme. The one with a high contrast stays as it is.</returns>
    /// <exception cref="ArgumentException">The color has a number that is not finite.</exception>
    public Theme WithAccent(Color accent)
    {
        ThemeColors.VerifyIsFinite(accent);
        return Mode == ThemeMode.HighContrast ? this : this with { Colors = Colors.WithAccent(Mode == ThemeMode.Dark, accent) };
    }

    /// <summary>
    /// Gets the ground of something with a color of its own, such as the head of a folder that the user has made orange: <see cref="ThemeColor.Plate"/> with a part of the color. The part gets smaller
    /// until the faintest ink of the theme can be read on it, so a text there needs no other color.
    /// </summary>
    /// <param name="color">The color, or its role.</param>
    /// <returns>The color of the ground. With a high contrast it is the plate itself.</returns>
    public Color GetTint(ThemeColor color)
    {
        const double Step = .02;
        var (plate, full) = (Colors[ColorRole.Plate], this[color].WithAlpha(1));
        for (var part = Mode switch { ThemeMode.Dark => .3, ThemeMode.Light => .2, _ => 0 }; part > 0; part -= Step)
        {
            var tint = Color.Lerp(plate, full, part, ColorSpace.Oklab);
            if (ThemeColors.GetContrast(Colors[ColorRole.InkFaint], tint) >= ThemeColors.Text)
            {
                return tint;
            }
        }

        return plate;
    }

    /// <summary>
    /// Gets how the edges of a shape look: lights, shades and lines. The inner ones lie on the shape, and the others are behind it.
    /// </summary>
    /// <param name="relief">The kind of edge.</param>
    /// <param name="layers">Gets the layers, those behind first. There are at most <see cref="MaxReliefLayers"/>.</param>
    /// <returns>The number of layers.</returns>
    internal int GetRelief(Relief relief, Span<Shadow> layers)
    {
        var count = 0;
        if (Mode == ThemeMode.HighContrast)
        {
            // Lines do what light does in the other themes.
            Shadow? line = relief switch
            {
                Relief.Plate or Relief.Key or Relief.KeyDown or Relief.Well or Relief.Choice or Relief.Float => Line(ColorRole.LineStrong, isInner: true, 1),
                Relief.Selection => Line(ColorRole.Accent, isInner: true, 1),
                Relief.Lit => Line(ColorRole.Accent, isInner: false, 2),
                Relief.Window => Line(ColorRole.LineStrong, isInner: false, 1),
                _ => null,
            };
            if (line is { } only)
            {
                layers[count++] = only;
            }

            return count;
        }

        switch (relief)
        {
            case Relief.Plate:
                layers[count++] = TopLight(ColorRole.Edge);
                break;
            case Relief.Lit:
                if (Mode == ThemeMode.Dark)
                {
                    layers[count++] = Line(ColorRole.GlowAccent, isInner: false, 2) with { Blur = 16 };
                }

                layers[count++] = Line(ColorRole.Accent, isInner: false, 2);
                layers[count++] = TopLight(ColorRole.Edge);
                break;
            case Relief.Key:
                layers[count++] = Line(ColorRole.Shade, isInner: false, .5);
                layers[count++] = Below(Colors[ColorRole.Shade], 1.5);
                layers[count++] = TopLight(ColorRole.KeyEdge);
                break;
            case Relief.MainKey:
                if (Mode == ThemeMode.Dark)
                {
                    layers[count++] = new Shadow { Color = Colors[ColorRole.Accent].WithAlpha(.13), Blur = 14 };
                }

                layers[count++] = Below(Colors[ColorRole.Shade], 1.5);
                layers[count++] = TopLight(ColorRole.AccentEdge);
                break;
            case Relief.KeyDown:
                layers[count++] = Below(Shade(.45, .22).Color, 2) with { IsInner = true };
                break;
            case Relief.Well:
                layers[count++] = Below(Colors[ColorRole.Edge], 0);
                layers[count++] = Below(Shade(.55, .2).Color, 2.5) with { IsInner = true };
                break;
            case Relief.Cap:
                if (Mode == ThemeMode.Dark)
                {
                    layers[count++] = Below(Shade(.5, 0).Color, 3);
                    layers[count++] = TopLight(ColorRole.CapEdge);
                }
                else
                {
                    layers[count++] = Line(ColorRole.Shade, isInner: false, .5);
                    layers[count++] = Below(Shade(0, .36).Color, 3);
                }

                break;
            case Relief.Float:
                layers[count++] = Below(Shade(.4, .16).Color, 9) with { Offset = new SizeF64(0, 3) };
                layers[count++] = Shade(.45, .2) with { Spread = 1 };
                layers[count++] = TopLight(ColorRole.KeyEdge);
                break;
            case Relief.Window:
                layers[count++] = Shade(.5, .22) with { Offset = new SizeF64(0, 6), Blur = 18 };
                layers[count++] = Shade(.6, .34) with { Offset = new SizeF64(0, 30), Blur = 80, Spread = -10 };
                layers[count++] = Shade(.6, .3) with { Spread = 1 };
                break;
            case Relief.Live:
                if (Mode == ThemeMode.Dark)
                {
                    layers[count++] = new Shadow { Color = Colors[ColorRole.GlowSignal], Blur = 10 };
                }

                break;
        }

        return count;

        Shadow Line(ColorRole role, bool isInner, double width) => new() { Color = Colors[role], Spread = width, IsInner = isInner };

        Shadow TopLight(ColorRole role) => new() { Color = Colors[role], Offset = new SizeF64(0, 1), IsInner = true };

        static Shadow Below(Color color, double blur) => new() { Color = color, Offset = new SizeF64(0, 1), Blur = blur };
    }

    /// <summary>Gets the motion of something that a control does by itself: none, unless <see cref="AnimatesControls"/> is on. Every such motion comes from here.</summary>
    internal Motion GetControlMotion(Motion motion) => AnimatesControls ? motion : Motion.None;

    private Shadow Shade(double dark, double light) => new() { Color = Colors[ColorRole.Shade].WithAlpha(Mode == ThemeMode.Dark ? dark : light) };

    private static ThemeSizes CreateSizes(Density density, double textScale, ThemeFonts fonts)
    {
        var sizes = ThemeSizes.Get(density, textScale);
        return fonts == ThemeFonts.Default ? sizes : sizes with { Fonts = fonts };
    }
}

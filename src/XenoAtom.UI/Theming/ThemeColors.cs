// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Numerics;

namespace XenoAtom.UI;

/// <summary>The colors of a theme, by role.</summary>
internal sealed class ThemeColors : IEquatable<ThemeColors>
{
    private const int FirstRole = (int)ColorRole.Chassis;
    private const double DarkAccentHue = 242;
    private const double LightAccentHue = 258;
    private const double DarkSignalHue = 67;
    private const double LightSignalHue = 46;
    private const double TypeHue = 300;
    private const double DarkNameHue = 190;
    private const double LightNameHue = 205;

    // In degrees. The user and the machine must stay apart.
    private const double SmallestDistance = 40;

    // A little above what WCAG asks for, because a display rounds each color.
    internal const double Text = 4.55;
    private const double Shape = 3.03;

    // OKLCH for the dark theme and for the light one. The palette of the design system Timbre, see artifacts/timbre.
    private static readonly Tone[] s_tones =
    [
        new(ColorRole.Chassis, 0.14, 0.018, 266, 0.838, 0.014, 256),
        new(ColorRole.Plate, 0.212, 0.021, 264, 0.958, 0.005, 256),
        new(ColorRole.PlateLow, 0.184, 0.02, 265, 0.925, 0.008, 256),
        new(ColorRole.Key, 0.305, 0.029, 262, 0.993, 0.002, 256),
        new(ColorRole.KeyHover, 0.355, 0.032, 262, 1.0, 0.0, 0),
        new(ColorRole.KeyDown, 0.25, 0.026, 263, 0.89, 0.013, 256),
        new(ColorRole.Well, 0.13, 0.017, 266, 0.905, 0.01, 256),
        new(ColorRole.Float, 0.262, 0.026, 263, 0.985, 0.003, 256),
        new(ColorRole.Edge, 0.292, 0.024, 263, 1.0, 0.0, 0),
        new(ColorRole.KeyEdge, 0.43, 0.034, 262, 1.0, 0.0, 0),
        new(ColorRole.AccentEdge, 0.86, 0.085, 235, 0.69, 0.15, 252),
        new(ColorRole.Choice, 0.285, 0.028, 262, 0.85, 0.014, 256),
        new(ColorRole.Line, 0.285, 0.026, 263, 0.88, 0.011, 256),
        new(ColorRole.LineStrong, 0.548, 0.036, 262, 0.572, 0.034, 258),
        new(ColorRole.Ink, 0.955, 0.008, 258, 0.225, 0.03, 263),
        new(ColorRole.InkSoft, 0.832, 0.02, 259, 0.415, 0.035, 261),
        new(ColorRole.InkFaint, 0.777, 0.025, 260, 0.488, 0.036, 261),
        new(ColorRole.InkOff, 0.52, 0.028, 261, 0.68, 0.022, 259),
        new(ColorRole.Accent, 0.747, 0.145, 242, 0.545, 0.2, 258),
        new(ColorRole.AccentHover, 0.795, 0.122, 237, 0.49, 0.195, 259),
        new(ColorRole.AccentDown, 0.64, 0.16, 248, 0.435, 0.18, 260),
        new(ColorRole.AccentSoft, 0.365, 0.092, 254, 0.88, 0.055, 247),
        new(ColorRole.OnAccent, 0.11, 0.03, 262, 1.0, 0.0, 0),
        new(ColorRole.AccentInk, 0.815, 0.11, 238, 0.472, 0.188, 259),
        new(ColorRole.Signal, 0.794, 0.16, 67, 0.603, 0.18, 46),
        new(ColorRole.SignalSoft, 0.35, 0.07, 60, 0.915, 0.055, 72),
        new(ColorRole.SignalInk, 0.84, 0.135, 71, 0.505, 0.145, 46),
        new(ColorRole.Ok, 0.8, 0.155, 160, 0.56, 0.13, 158),
        new(ColorRole.OkInk, 0.83, 0.14, 160, 0.47, 0.11, 158),
        new(ColorRole.Caution, 0.88, 0.155, 100, 0.625, 0.128, 86),
        new(ColorRole.CautionInk, 0.89, 0.145, 100, 0.5, 0.105, 82),
        new(ColorRole.Fault, 0.67, 0.205, 18, 0.56, 0.21, 20),
        new(ColorRole.FaultInk, 0.802, 0.12, 18, 0.505, 0.2, 21),
        // Quieter than a choice on each ground. Light is mixed, so a little of a bright color is much on a dark ground.
        new(ColorRole.Hover, 0.799, 0.031, 263, 0.341, 0.05, 257, 0.02, 0.086),
        new(ColorRole.Shade, 0.0, 0.0, 0, 0.341, 0.05, 257, 0.349, 0.169),
        new(ColorRole.Rest, 0.13, 0.017, 268, 0.88, 0.011, 257),
        new(ColorRole.GlowAccent, 0.746, 0.143, 242, 0.545, 0.2, 258, 0.2, 0.0),
        new(ColorRole.GlowSignal, 0.794, 0.16, 67, 0.604, 0.169, 46, 0.502, 0.0),
        new(ColorRole.OkSoft, 0.315, 0.054, 160, 0.925, 0.049, 158),
        new(ColorRole.CautionSoft, 0.335, 0.06, 95, 0.935, 0.075, 95),
        new(ColorRole.FaultSoft, 0.3, 0.07, 18, 0.926, 0.038, 18),
        new(ColorRole.OnFault, 0.128, 0.031, 16, 1.0, 0.0, 0),
        new(ColorRole.OnSignal, 0.14, 0.029, 56, 1.0, 0.0, 0),
        new(ColorRole.Scrim, 0.0, 0.0, 0, 0.341, 0.05, 257, 0.549, 0.341),
        new(ColorRole.Cap, 0.441, 0.036, 262, 1.0, 0.0, 0),
        new(ColorRole.CapEdge, 0.601, 0.035, 262, 1.0, 0.0, 0),
        new(ColorRole.CapLine, 0.777, 0.025, 260, 0.487, 0.037, 262),
        new(ColorRole.CapValue, 0.746, 0.143, 242, 0.545, 0.2, 258),
        new(ColorRole.Chart1, 0.66, 0.164, 247, 0.545, 0.2, 258),
        new(ColorRole.Chart2, 0.695, 0.165, 58, 0.626, 0.165, 50),
        new(ColorRole.Chart3, 0.6, 0.201, 5, 0.55, 0.205, 8),
        new(ColorRole.Chart4, 0.695, 0.135, 102, 0.606, 0.118, 92),
        new(ColorRole.Chart5, 0.62, 0.189, 300, 0.519, 0.201, 300),
        new(ColorRole.Chart6, 0.64, 0.13, 162, 0.554, 0.114, 162),
        new(ColorRole.CodeType, 0.815, 0.11, 300, 0.5, 0.18, 300),
        new(ColorRole.CodeName, 0.85, 0.11, 190, 0.48, 0.082, 205),
    ];

    private readonly Color[] _colors;

    // What the app wants for the machine, also while another color stands in for it.
    private readonly Color? _signal;

    private ThemeColors(Color[] colors, Color? signal = null) => (_colors, _signal) = (colors, signal);

    /// <summary>Gets the colors of high contrast: black, white, two colors and lines.</summary>
    public static ThemeColors HighContrast { get; } = new(
    [
        Color.FromSrgb(0x00, 0x00, 0x00), // Chassis
        Color.FromSrgb(0x00, 0x00, 0x00), // Plate
        Color.FromSrgb(0x00, 0x00, 0x00), // PlateLow
        Color.FromSrgb(0x14, 0x1A, 0x24), // Key
        Color.FromSrgb(0x23, 0x2C, 0x3B), // KeyHover
        Color.FromSrgb(0x34, 0x3F, 0x53), // KeyDown
        Color.FromSrgb(0x00, 0x00, 0x00), // Well
        Color.FromSrgb(0x00, 0x00, 0x00), // Float
        Color.FromSrgb(0x00, 0x00, 0x00), // Edge
        Color.FromSrgb(0x14, 0x1A, 0x24), // KeyEdge
        Color.FromSrgb(0x6C, 0xC4, 0xFF), // AccentEdge
        Color.FromSrgb(0x2A, 0x34, 0x46), // Choice
        Color.FromSrgb(0x5C, 0x68, 0x7C), // Line
        Color.FromSrgb(0xC9, 0xD2, 0xE0), // LineStrong
        Color.FromSrgb(0xFF, 0xFF, 0xFF), // Ink
        Color.FromSrgb(0xE6, 0xEB, 0xF3), // InkSoft
        Color.FromSrgb(0xCB, 0xD4, 0xE1), // InkFaint
        Color.FromSrgb(0x98, 0xA3, 0xB6), // InkOff
        Color.FromSrgb(0x6C, 0xC4, 0xFF), // Accent
        Color.FromSrgb(0xA0, 0xD9, 0xFF), // AccentHover
        Color.FromSrgb(0x3F, 0xAE, 0xFA), // AccentDown
        Color.FromSrgb(0x00, 0x3D, 0x6B), // AccentSoft
        Color.FromSrgb(0x00, 0x00, 0x00), // OnAccent
        Color.FromSrgb(0x9A, 0xD7, 0xFF), // AccentInk
        Color.FromSrgb(0xFF, 0xB8, 0x4D), // Signal
        Color.FromSrgb(0x4D, 0x2C, 0x00), // SignalSoft
        Color.FromSrgb(0xFF, 0xCB, 0x7D), // SignalInk
        Color.FromSrgb(0x5F, 0xF0, 0xB0), // Ok
        Color.FromSrgb(0x8C, 0xF7, 0xC8), // OkInk
        Color.FromSrgb(0xFF, 0xE1, 0x4D), // Caution
        Color.FromSrgb(0xFF, 0xEA, 0x85), // CautionInk
        Color.FromSrgb(0xFF, 0x7A, 0x88), // Fault
        Color.FromSrgb(0xFF, 0xA6, 0xAF), // FaultInk
        Color.FromSrgb(0x1C, 0x24, 0x33), // Hover
        Color.FromSrgb(0x00, 0x00, 0x00).WithAlpha(0), // Shade
        Color.FromSrgb(0x5C, 0x68, 0x7C), // Rest
        Color.FromSrgb(0x6C, 0xC4, 0xFF).WithAlpha(0), // GlowAccent
        Color.FromSrgb(0xFF, 0xB8, 0x4D).WithAlpha(0), // GlowSignal
        Color.FromSrgb(0x00, 0x33, 0x1F), // OkSoft
        Color.FromSrgb(0x3A, 0x30, 0x00), // CautionSoft
        Color.FromSrgb(0x4A, 0x0A, 0x12), // FaultSoft
        Color.FromSrgb(0x00, 0x00, 0x00), // OnFault
        Color.FromSrgb(0x00, 0x00, 0x00), // OnSignal
        Color.FromSrgb(0x00, 0x00, 0x00).WithAlpha(0.749), // Scrim
        Color.FromSrgb(0xFF, 0xFF, 0xFF), // Cap
        Color.FromSrgb(0xFF, 0xFF, 0xFF), // CapEdge
        Color.FromSrgb(0x00, 0x00, 0x00), // CapLine
        Color.FromSrgb(0x00, 0x00, 0x00), // CapValue
        Color.FromSrgb(0x6C, 0xC4, 0xFF), // Chart1
        Color.FromSrgb(0xFF, 0xB8, 0x4D), // Chart2
        Color.FromSrgb(0xFF, 0x7F, 0xA8), // Chart3
        Color.FromSrgb(0xF3, 0xE5, 0x6B), // Chart4
        Color.FromSrgb(0xB7, 0x9B, 0xFF), // Chart5
        Color.FromSrgb(0x4F, 0xD6, 0x9B), // Chart6
        Color.FromSrgb(0xD0, 0xBC, 0xFF), // CodeType
        Color.FromSrgb(0x7F, 0xEC, 0xF0), // CodeName
    ]);

    public Color this[ColorRole role] => _colors[(int)role - FirstRole];

    /// <summary>
    /// Creates the colors of a dark or light theme. Another hue keeps the lightness of each role, and with it nearly the contrast. Where this is not enough, the role
    /// becomes darker on a light ground, or lighter on a dark one.
    /// </summary>
    /// <param name="isDark">Whether the theme is dark.</param>
    /// <param name="accent">The color of what the user does, or <see langword="null"/> for azure.</param>
    /// <param name="signal">The color of what the machine does, or <see langword="null"/> for ember.</param>
    public static ThemeColors Create(bool isDark, Color? accent, Color? signal)
        => Create(isDark, GetSeed(accent, isDark ? DarkAccentHue : LightAccentHue), GetSeed(signal, isDark ? DarkSignalHue : LightSignalHue), signal);

    /// <summary>Gets whether all colors are the same. So a theme that is made again for the same settings is not another one.</summary>
    public bool Equals(ThemeColors? other) => other is not null && _signal == other._signal && _colors.AsSpan().SequenceEqual(other._colors);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as ThemeColors);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(this[ColorRole.Plate], this[ColorRole.Accent], this[ColorRole.Signal]);

    /// <summary>Creates the same colors with another accent. What the machine does stays apart from it.</summary>
    public ThemeColors WithAccent(bool isDark, Color accent)
    {
        var (azure, ember) = isDark ? (DarkAccentHue, DarkSignalHue) : (LightAccentHue, LightSignalHue);
        var seed = GetSeed(accent, azure);
        var signal = GetSeed(_signal, ember);
        if (IsClose(signal))
        {
            signal = new Seed(azure, 1);
            if (IsClose(signal))
            {
                // The app has given a signal that is azure too.
                signal = new Seed(ember, 1);
            }
        }

        return Create(isDark, seed, signal, _signal);

        // A gray has no hue that could be close to another one.
        bool IsClose(Seed other) => seed.Strength > 0 && other.Strength > 0 && GetDistance(seed.Hue, other.Hue) < SmallestDistance;
    }

    private static ThemeColors Create(bool isDark, Seed accent, Seed signal, Color? signalOfApp)
    {
        var colors = new Color[s_tones.Length];
        foreach (var tone in s_tones)
        {
            colors[(int)tone.Role - FirstRole] = tone.GetColor(isDark, GetSeedOf(tone.Role), 0);
        }

        // All blues move together, so that a key still looks different below the pointer.
        Move([ColorRole.Accent, ColorRole.AccentHover, ColorRole.AccentDown, ColorRole.CapValue], [(ColorRole.OnAccent, Text), (ColorRole.Plate, Shape), (ColorRole.Well, Shape), (ColorRole.Chassis, Shape)]);
        Move([ColorRole.AccentInk], [(ColorRole.Plate, Text), (ColorRole.PlateLow, Text), (ColorRole.Float, Text), (ColorRole.AccentSoft, Text)]);
        Move([ColorRole.Signal], [(ColorRole.Plate, Shape), (ColorRole.Well, Shape)]);
        Move([ColorRole.SignalInk], [(ColorRole.Plate, Text), (ColorRole.PlateLow, Text), (ColorRole.Float, Text), (ColorRole.SignalSoft, Text), (ColorRole.OnSignal, Text)]);
        return new ThemeColors(colors, signalOfApp);

        // The first role is the one that has to be seen on all these, or below them.
        void Move(ReadOnlySpan<ColorRole> roles, ReadOnlySpan<(ColorRole Role, double Contrast)> others)
        {
            const double Step = .004;
            for (var move = 0.0; !IsSeen(roles[0], others) && move < .5; )
            {
                move += Step;
                foreach (var tone in s_tones)
                {
                    if (roles.Contains(tone.Role))
                    {
                        colors[(int)tone.Role - FirstRole] = tone.GetColor(isDark, GetSeedOf(tone.Role), isDark ? move : -move);
                    }
                }
            }
        }

        bool IsSeen(ColorRole role, ReadOnlySpan<(ColorRole Role, double Contrast)> others)
        {
            var hover = colors[(int)ColorRole.Hover - FirstRole];
            foreach (var (other, contrast) in others)
            {
                var (color, ground) = (colors[(int)role - FirstRole], colors[(int)other - FirstRole]);

                // A row can have the pointer over it. A chosen one has only the text of the accent.
                var isRow = role == ColorRole.AccentInk || (role == ColorRole.SignalInk && other is ColorRole.Plate or ColorRole.PlateLow or ColorRole.Float);
                if (GetContrast(color, ground) < contrast || (isRow && GetContrast(color, Over(hover, ground)) < contrast))
                {
                    return false;
                }
            }

            return true;
        }

        Seed GetSeedOf(ColorRole role) => role switch
        {
            ColorRole.Accent or ColorRole.AccentHover or ColorRole.AccentDown or ColorRole.AccentSoft or ColorRole.AccentInk or ColorRole.AccentEdge or ColorRole.OnAccent
                or ColorRole.GlowAccent or ColorRole.CapValue => new Seed(accent.Hue - (isDark ? DarkAccentHue : LightAccentHue), accent.Strength),
            ColorRole.Signal or ColorRole.SignalSoft or ColorRole.SignalInk or ColorRole.OnSignal or ColorRole.GlowSignal => new Seed(signal.Hue - (isDark ? DarkSignalHue : LightSignalHue), signal.Strength),
            ColorRole.CodeType => GetSeedOfCode(TypeHue),
            ColorRole.CodeName => GetSeedOfCode(isDark ? DarkNameHue : LightNameHue),
            _ => new Seed(0, 1),
        };

        // The words of a language have the accent. A name that would look like them gets the azure that is free then.
        Seed GetSeedOfCode(double hue)
        {
            var azure = isDark ? DarkAccentHue : LightAccentHue;
            var isTaken = accent.Strength > 0 && GetDistance(accent.Hue, hue) < Math.Min(SmallestDistance, GetDistance(accent.Hue, azure));
            return new Seed(isTaken ? azure - hue : 0, 1);
        }
    }

    private static double GetDistance(double hue, double other) => Math.Abs(Math.IEEERemainder(hue - other, 360));

    /// <summary>Gets the nearest color between the wanted one and white or black that can be read. It is opaque: what shows through a translucent one is in it.</summary>
    internal static Color GetReadable(Color color, Color ground)
    {
        if (color.A < 1)
        {
            color = Over(color, ground);
        }

        if (GetContrast(color, ground) >= Text)
        {
            return color;
        }

        var (white, black) = (Color.FromSrgb(255, 255, 255), Color.FromSrgb(0, 0, 0));
        var end = GetContrast(white, ground) > GetContrast(black, ground) ? white : black;
        var (least, most) = (0.0, 1.0);
        for (var i = 0; i < 6; i++)
        {
            var middle = (least + most) / 2;
            (least, most) = GetContrast(Color.Lerp(color, end, middle), ground) >= Text ? (least, middle) : (middle, most);
        }

        return Color.Lerp(color, end, most);
    }

    /// <summary>Gets the contrast of two opaque colors, as WCAG defines it.</summary>
    internal static double GetContrast(Color first, Color second)
    {
        var (a, b) = (GetLuminance(first), GetLuminance(second));
        return (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05);

        static double GetLuminance(Color color)
        {
            var linear = color.ToLinear();
            return (.2126 * linear.X) + (.7152 * linear.Y) + (.0722 * linear.Z);
        }
    }

    /// <summary>Gets what is seen when a translucent color lies on an opaque one.</summary>
    private static Color Over(Color color, Color ground) => Color.Lerp(ground, color.WithAlpha(1), color.A);

    // A gray accent has no hue, so all its roles are gray.
    private static Seed GetSeed(Color? color, double hue)
    {
        if (color is not { } value)
        {
            return new Seed(hue, 1);
        }

        VerifyIsFinite(value);
        var (_, chroma, newHue) = value.ToOklch();
        return new Seed(newHue, chroma < .005 ? 0 : Math.Min(1, chroma / 0.1));
    }

    /// <summary>Gets whether a color has only finite numbers.</summary>
    public static bool IsFinite(Color color) => Vector4.AllWhereAllBitsSet(Vector4.IsFinite(color.ToLinear()));

    /// <summary>Refuses a color that is none.</summary>
    /// <exception cref="ArgumentException">The color has a number that is not finite.</exception>
    public static void VerifyIsFinite(Color color)
    {
        if (!IsFinite(color))
        {
            throw new ArgumentException("A color of a theme has only finite numbers.", nameof(color));
        }
    }

    /// <summary>What counts of a color that an app gives.</summary>
    private readonly record struct Seed(double Hue, double Strength);

    private readonly struct Tone(ColorRole role, double darkLightness, double darkChroma, double darkHue, double lightLightness, double lightChroma, double lightHue, double darkAlpha = 1, double lightAlpha = 1)
    {
        public ColorRole Role { get; } = role;

        public (double Lightness, double Chroma, double Hue, double Alpha) Dark { get; } = (darkLightness, darkChroma, darkHue, darkAlpha);

        public (double Lightness, double Chroma, double Hue, double Alpha) Light { get; } = (lightLightness, lightChroma, lightHue, lightAlpha);

        public Color GetColor(bool isDark, Seed seed, double move)
        {
            var (lightness, chroma, hue, alpha) = isDark ? Dark : Light;
            return Color.FromOklch(Math.Clamp(lightness + move, 0, 1), chroma * seed.Strength, hue + seed.Hue, alpha).FitTo(ColorSpace.EncodedSrgb);
        }
    }
}

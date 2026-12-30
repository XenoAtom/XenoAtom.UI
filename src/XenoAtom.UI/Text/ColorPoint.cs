// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Numerics;

namespace XenoAtom.UI.Text;

/// <summary>A color with its place in OKLCH. The place can be one that no screen shows, and the color is the nearest one of sRGB then.</summary>
/// <param name="Lightness">The lightness, from 0 to 1.</param>
/// <param name="Chroma">The strength: 0 is gray, and sRGB ends at about 0.32.</param>
/// <param name="Hue">The hue in degrees, from 0 to 360. A gray has the one from before.</param>
/// <param name="Alpha">The alpha, from 0 to 1.</param>
/// <param name="Color">The color.</param>
internal readonly record struct ColorPoint(double Lightness, double Chroma, double Hue, double Alpha, Color Color)
{
    // The hue of what is nearer to gray is only made of rounding errors.
    private const double LeastChroma = .001;

    // Linear light that is less than half a step of 8 bits outside of sRGB, at the dark and at the light end.
    private static readonly Vector3 s_least = new(-.00015f);
    private static readonly Vector3 s_most = new(1.0045f);

    /// <summary>Gets the color with 8 bits for each part, as its text has it.</summary>
    public ColorRgba8 Rgba => (ColorRgba8)Color.FitTo(ColorSpace.EncodedSrgb);

    /// <summary>Gets the place of a color that is there.</summary>
    /// <param name="color">The color.</param>
    /// <param name="hue">The hue for a gray, which has none.</param>
    public static ColorPoint Of(Color color, double hue)
    {
        var (lightness, chroma, own) = color.ToOklch();
        return chroma < LeastChroma ? new ColorPoint(lightness, 0, hue, color.A, color) : new ColorPoint(lightness, chroma, own, color.A, color);
    }

    /// <summary>Gets the color of a place. It has 8 bits for each part, so that its text says all of it.</summary>
    public static ColorPoint At(double lightness, double chroma, double hue, double alpha)
    {
        TryGetColor(lightness, chroma, hue, out var color);
        return new ColorPoint(lightness, chroma, hue, alpha, (ColorRgba8)color.WithAlpha(alpha));
    }

    /// <summary>Gets the opaque color of a place, or the nearest one that sRGB has.</summary>
    /// <returns>Whether sRGB has the color itself.</returns>
    public static bool TryGetColor(double lightness, double chroma, double hue, out Color color)
    {
        color = Color.FromOklch(lightness, chroma, hue);
        var light = color.ToLinear().AsVector3();
        if (Vector3.GreaterThanOrEqualAll(light, s_least) && Vector3.LessThanOrEqualAll(light, s_most))
        {
            return true;
        }

        color = color.FitTo(ColorSpace.EncodedSrgb);
        return false;
    }

    /// <summary>Gets whether another color has the same place.</summary>
    public bool IsAt(in ColorPoint other) => Lightness == other.Lightness && Chroma == other.Chroma && Hue == other.Hue && Alpha == other.Alpha;
}

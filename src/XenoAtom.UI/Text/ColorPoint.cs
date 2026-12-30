// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Numerics;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Text;

/// <summary>A color with its place in a model. The place can be one that no screen shows, and the color is the nearest one of sRGB then.</summary>
/// <param name="Model">The model.</param>
/// <param name="First">Red from 0 to 255, the hue of HSL and HSV in degrees, or the lightness of OKLCH from 0 to 1.</param>
/// <param name="Second">Green from 0 to 255, the saturation in percent, or the chroma: sRGB ends at about 0.32.</param>
/// <param name="Third">Blue from 0 to 255, the lightness of HSL or the brightness of HSV in percent, or the hue of OKLCH in degrees.</param>
/// <param name="Alpha">The alpha in percent.</param>
/// <param name="Color">The color.</param>
internal readonly record struct ColorPoint(ColorModel Model, double First, double Second, double Third, double Alpha, Color Color)
{
    /// <summary>The end of the faders for the chroma. The strongest color of sRGB has 0.323.</summary>
    public const double MostChroma = .33;

    // The hue of what is nearer to gray is only made of rounding errors.
    private const double LeastChroma = .001;

    // A color of which each hue is one of sRGB, for the hue of a gray in the other models.
    private const double VividLightness = .72;
    private const double VividChroma = .1;

    // Linear light that is less than half a step of 8 bits outside of sRGB, at the dark and at the light end.
    private static readonly Vector3 s_least = new(-.00015f);
    private static readonly Vector3 s_most = new(1.0045f);

    /// <summary>Gets the color with 8 bits for each part, as its text has it.</summary>
    public ColorRgba8 Rgba => (ColorRgba8)Color.FitTo(ColorSpace.EncodedSrgb);

    /// <summary>Gets whether the color is a gray, black or white with 8 bits for each part. It has no hue of its own.</summary>
    public bool IsGray => Rgba is var (red, green, blue, _) && red == green && green == blue;

    /// <summary>Gets the hue, or <see cref="double.NaN"/> for RGB.</summary>
    public double Hue => Model switch { ColorModel.Rgb => double.NaN, ColorModel.Oklch => Third, _ => First };

    /// <summary>Gets the place of a color that is there. The color stays as it is.</summary>
    /// <param name="color">The color.</param>
    /// <param name="model">The model.</param>
    /// <param name="hues">The hues for a gray, which has none.</param>
    public static ColorPoint Of(Color color, ColorModel model, in ColorHues hues)
    {
        var alpha = Math.Clamp(color.A * 100d, 0, 100);
        if (model == ColorModel.Oklch)
        {
            var (lightness, chroma, own) = color.ToOklch();
            return chroma < LeastChroma ? new ColorPoint(model, lightness, 0, hues.Oklch, alpha, color) : new ColorPoint(model, lightness, chroma, own, alpha, color);
        }

        var (red, green, blue, _) = (ColorRgba8)color.FitTo(ColorSpace.EncodedSrgb);
        if (model == ColorModel.Rgb)
        {
            return new ColorPoint(model, red, green, blue, alpha, color);
        }

        var (hue, saturation, brightness) = GetHsv(red, green, blue, hues.Srgb);
        var point = new ColorPoint(ColorModel.Hsv, hue, saturation, brightness, alpha, color);
        return model == ColorModel.Hsv ? point : point.ToOther();
    }

    /// <summary>Gets the color of a place. It has 8 bits for each part, so that its text says all of it.</summary>
    public static ColorPoint At(ColorModel model, double first, double second, double third, double alpha)
    {
        if (model == ColorModel.Rgb)
        {
            (first, second, third) = (Math.Round(first), Math.Round(second), Math.Round(third));
        }

        TryGetColor(model, first, second, third, out var color);
        return new ColorPoint(model, first, second, third, alpha, (ColorRgba8)color.WithAlpha(alpha / 100));
    }

    /// <summary>Gets the opaque color of a place, or the nearest one that sRGB has.</summary>
    /// <returns>Whether sRGB has the color itself.</returns>
    public static bool TryGetColor(ColorModel model, double first, double second, double third, out Color color)
    {
        switch (model)
        {
            case ColorModel.Rgb:
                color = Color.FromSrgb(GetByte(first), GetByte(second), GetByte(third));
                return true;
            case ColorModel.Hsv:
                (second, third) = ToHsl(second, third);
                goto case ColorModel.Hsl;
            case ColorModel.Hsl:
                color = Color.FromHsl(first, second / 100, third / 100);
                return true;
        }

        color = Color.FromOklch(first, second, third);
        if (IsShown(color))
        {
            return true;
        }

        color = color.FitTo(ColorSpace.EncodedSrgb);
        return false;
    }

    /// <summary>Gets whether sRGB has a color, but for less than half a step of 8 bits.</summary>
    public static bool IsShown(Color color)
    {
        var light = color.ToLinear().AsVector3();
        return Vector3.GreaterThanOrEqualAll(light, s_least) && Vector3.LessThanOrEqualAll(light, s_most);
    }

    /// <summary>Gets a strong color of a hue.</summary>
    public static Color GetVivid(ColorModel model, double hue) => model == ColorModel.Oklch ? Color.FromOklch(VividLightness, VividChroma, hue) : Color.FromHsl(hue, 1, .5);

    /// <summary>Gets whether another point is at the same place of the same model.</summary>
    public bool IsAt(in ColorPoint other)
        => Model == other.Model && First == other.First && Second == other.Second && Third == other.Third && Alpha == other.Alpha;

    /// <summary>Gets the place of the color in a model.</summary>
    /// <param name="model">The model.</param>
    /// <param name="hues">The hues for a gray, which has none.</param>
    public ColorPoint In(ColorModel model, in ColorHues hues)
        => model == Model ? this
            // HSL and HSV say the same with other numbers, so nothing is lost between them, also not in black.
            : (Model, model) is (ColorModel.Hsl, ColorModel.Hsv) or (ColorModel.Hsv, ColorModel.Hsl) ? ToOther()
            : Of(Color, model, hues);

    /// <summary>Gets the same color with exactly the alpha of another one.</summary>
    public ColorPoint WithAlphaOf(in ColorPoint other) => this with { Alpha = other.Alpha, Color = Color.WithAlpha(other.Color.A) };

    /// <summary>Gets the same place of HSL in HSV, or the other way around. Black and white keep the saturation that they come from.</summary>
    public ColorPoint ToOther()
    {
        var (saturation, end) = Model == ColorModel.Hsv ? ToHsl(Second, Third) : ToHsv(Second, Third);
        return this with { Model = Model == ColorModel.Hsv ? ColorModel.Hsl : ColorModel.Hsv, Second = saturation, Third = end };
    }

    /// <summary>Gets the point with another value of one part, and its color.</summary>
    /// <param name="part">The number of the part: 3 is the alpha.</param>
    /// <param name="value">The value.</param>
    public ColorPoint With(int part, double value)
        => At(Model, part == 0 ? value : First, part == 1 ? value : Second, part == 2 ? value : Third, part == 3 ? value : Alpha);

    /// <summary>Gets a part. The number 3 is the alpha.</summary>
    public double Get(int part) => part switch { 0 => First, 1 => Second, 2 => Third, _ => Alpha };

    /// <summary>Gets the hues that a gray has after this point.</summary>
    /// <param name="hues">Those from before.</param>
    /// <param name="wasGray">Whether they were those of a gray.</param>
    public ColorHues GetHues(in ColorHues hues, bool wasGray)
    {
        var (red, green, blue, _) = Rgba;
        var isGray = IsGray;

        // Between two grays of one hue nothing changes. Making one hue of the other again would move it, because the circles are not the same.
        if (isGray && (Model == ColorModel.Rgb || (wasGray && Hue == (Model == ColorModel.Oklch ? hues.Oklch : hues.Srgb))))
        {
            return hues;
        }

        if (Model == ColorModel.Oklch)
        {
            return new ColorHues(isGray ? GetSrgbHue(GetVivid(Model, Third)) : GetHsv(red, green, blue, 0).Hue, Third);
        }

        var hue = Model == ColorModel.Rgb ? GetHsv(red, green, blue, 0).Hue : First;
        return new ColorHues(hue, (isGray ? GetVivid(ColorModel.Hsl, hue) : Color).ToOklch().HueDegrees);

        static double GetSrgbHue(Color color)
        {
            var (red, green, blue, _) = (ColorRgba8)color;
            return GetHsv(red, green, blue, 0).Hue;
        }
    }

    // At the dark end the brightness is 0, and the saturation is the one that a color has just above it. So nothing jumps there.
    private static (double Saturation, double Brightness) ToHsv(double saturation, double lightness)
    {
        var (s, l) = (saturation / 100, lightness / 100);
        var brightness = l + (s * Math.Min(l, 1 - l));
        return (100 * (l <= .5 ? 2 * s / (1 + s) : brightness > 0 ? 2 * (1 - (l / brightness)) : 0), 100 * brightness);
    }

    private static (double Saturation, double Lightness) ToHsl(double saturation, double brightness)
    {
        var (s, v) = (saturation / 100, brightness / 100);
        var l = v * (1 - (s / 2));
        return (100 * (l <= .5 ? s / (2 - s) : l < 1 ? (v - l) / (1 - l) : 0), 100 * l);
    }

    private static (double Hue, double Saturation, double Brightness) GetHsv(byte red, byte green, byte blue, double hueOfGray)
    {
        var most = Math.Max(red, Math.Max(green, blue));
        var range = most - Math.Min(red, Math.Min(green, blue));
        if (range == 0)
        {
            return (hueOfGray, 0, most * 100d / byte.MaxValue);
        }

        var hue = 60d * (most == red ? (double)(green - blue) / range : most == green ? 2 + ((double)(blue - red) / range) : 4 + ((double)(red - green) / range));
        return (hue < 0 ? hue + 360 : hue, range * 100d / most, most * 100d / byte.MaxValue);
    }

    private static byte GetByte(double value) => (byte)Math.Round(Math.Clamp(value, 0, byte.MaxValue), MidpointRounding.AwayFromZero);
}

/// <summary>The hues that a gray keeps. The two circles of hues are not the same.</summary>
/// <param name="Srgb">The one of HSL and HSV.</param>
/// <param name="Oklch">The one of OKLCH.</param>
internal readonly record struct ColorHues(double Srgb, double Oklch);

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;

namespace Gallery.Looks;

/// <summary>Where everything of the banner stands, before it gets its <paramref name="Scale"/>.</summary>
internal readonly record struct BannerShape(double Scale, double Width, double Height, PointF64 LogoCenter, double LogoSize, double Band, double Corner, double Level, double Turn, double TurnRadius, PointF64 Name, double NameSize, PointF64 Tagline, double TaglineSize)
{
    /// <summary>Each band, dark where it lies in the shade and light where it turns into the light.</summary>
    internal static readonly (Color Deep, Color Light)[] Bands =
    [
        (Color.Parse("#EE2560"), Color.Parse("#FF6482")),
        (Color.Parse("#FB5526"), Color.Parse("#FF8648")),
        (Color.Parse("#FFA32B"), Color.Parse("#FFD36B")),
        (Color.Parse("#2AA3FF"), Color.Parse("#7BE0FF")),
        (Color.Parse("#1454DC"), Color.Parse("#3C95FF")),
    ];

    /// <summary>How far a band goes under the next one, so that the ground does not shine through between their smooth edges.</summary>
    private const double Overlap = 2;

    /// <summary>How soft the shadow of the bands is.</summary>
    internal const double ShadowBlur = 12;

    public static BannerShape Find(double width)
    {
        if (width < 600)
        {
            var scale = Math.Clamp(width / 400, .01, 1);
            return Create(scale, width / scale, 326, new PointF64(93, 89), 130, 10, 8, 150, 80, new PointF64(26, 268), 58, new PointF64(27, 302), 26);
        }
        else
        {
            var scale = Math.Min(width / 1200, 1.1);
            return Create(scale, width / scale, 340, new PointF64(164, 142), 204, 15, 11, 300, 190, new PointF64(314, 134), 92, new PointF64(316, 180), 31);
        }
    }

    /// <summary>Finds where a band begins and ends, from the upper edge of the first one.</summary>
    public (double From, double To) FindBand(int index) => (index * Band, ((index + 1) * Band) + (index < Bands.Length - 1 ? Overlap : 0));

    /// <summary>Creates the line that all bands follow.</summary>
    /// <param name="distance">How far it is below the upper edge of the first band.</param>
    public PathBuilder CreateLine(double distance)
    {
        var x = LogoCenter.X;
        var bottom = Level + ((Corner - x) * Logo.Slope);
        return RoundBand.Create(
            [new(x - 400, bottom - (400 * Logo.Slope)), new(x, bottom), new(Corner, Level), new(Width - Turn, Level), new(Width - Turn + 300, Level - 510)],
            [LogoSize * .18, LogoSize, TurnRadius],
            distance);
    }

    /// <summary>Creates the colors of a band. It is light where it bends.</summary>
    public LinearGradient CreateBandColors(int index)
    {
        const int Steps = 6;
        var (deep, light) = Bands[index];
        var turn = Width - Turn;
        ReadOnlySpan<double> places = [0, LogoCenter.X, (LogoCenter.X + turn) / 2, turn, Width];
        var stops = new GradientStop[((places.Length - 1) * Steps) + 1];
        for (var i = 0; i < stops.Length; i++)
        {
            // The light follows a wave. With straight ways between the places, the eye would see a line where two of them meet.
            var (part, step) = Math.DivRem(Math.Min(i, stops.Length - 2), Steps);
            var way = i == stops.Length - 1 ? 1 : (double)step / Steps;
            var share = (1 - Math.Cos(Math.PI * (part % 2 == 0 ? way : 1 - way))) / 2;
            stops[i] = new((places[part] + ((places[part + 1] - places[part]) * way)) / Width, Color.Lerp(deep, light, (float)share));
        }

        return new LinearGradient(default, new(Width, 0), stops);
    }

    /// <summary>Creates the shadow of all bands together, a little below them.</summary>
    /// <param name="width">How broad it is.</param>
    public PathBuilder CreateShadow(out double width)
    {
        width = Bands.Length * Band;
        return CreateLine((width / 2) + (.7 * Band));
    }

    /// <summary>Creates the ground.</summary>
    public LinearGradient CreateGround(BannerColors colors) => new(default, new(Width * .6, Height * 1.6), colors.GroundStart, colors.GroundEnd);

    /// <summary>Creates the light behind the logo.</summary>
    public RadialGradient CreateBlueGlow(BannerColors colors) => CreateGlow(LogoCenter, LogoSize * 1.7, Color.Parse("#34AFFF"), colors.BlueGlow);

    /// <summary>Creates the light in the corner into which the bands go.</summary>
    public RadialGradient CreateRoseGlow(BannerColors colors) => CreateGlow(new PointF64(Width, 0), Math.Min(Height * 1.5, Width * .7), Color.Parse("#FF5C7A"), colors.RoseGlow);

    private static RadialGradient CreateGlow(PointF64 center, double radius, Color color, float strength)
    {
        // It fades like a bell curve, so that no edge shows where it ends.
        return new RadialGradient(center, radius, [new(0, color.WithAlpha(strength)), new(.25, color.WithAlpha(strength * .74f)), new(.5, color.WithAlpha(strength * .3f)), new(.75, color.WithAlpha(strength * .07f)), new(1, color.WithAlpha(0))]);
    }

    private static BannerShape Create(double scale, double width, double height, PointF64 center, double size, double band, double gap, double turn, double turnRadius, PointF64 name, double nameSize, PointF64 tagline, double taglineSize)
    {
        // The bands go up beside the logo as far as its own lower edges do.
        const double Way = .56;
        var bottom = center.Y + (size / 2) + gap;
        return new BannerShape(scale, width, height, center, size, band, center.X + (size * Way), bottom - (size * Way * Logo.Slope), turn, turnRadius, name, nameSize, tagline, taglineSize);
    }
}

/// <summary>The colors of the banner that depend on its ground.</summary>
internal sealed record BannerColors(Color GroundStart, Color GroundEnd, float BlueGlow, float RoseGlow, float Shadow, Color Ink, Color Tagline)
{
    public static readonly BannerColors Light = new(Color.Parse("#F8FAFF"), Color.Parse("#E3EAFB"), .24f, .14f, .16f, Color.Parse("#171A45"), Color.Parse("#2560E8"));

    public static readonly BannerColors Dark = new(Color.Parse("#0A0E26"), Color.Parse("#171F52"), .32f, .22f, .5f, Color.Parse("#F5F7FF"), Color.Parse("#8DB9FF"));

    public static readonly Color ShadowColor = Color.Parse("#040720");
}

/// <summary>A line with round corners, and lines beside it that keep their distance in the corners too.</summary>
internal static class RoundBand
{
    public static PathBuilder Create(ReadOnlySpan<PointF64> points, ReadOnlySpan<double> radii, double distance)
    {
        var path = new PathBuilder();
        var before = Direction(points[0], points[1]);
        path.MoveTo(new(points[0].X - (before.Y * distance), points[0].Y + (before.X * distance)));
        for (var i = 1; i < points.Length - 1; i++)
        {
            var after = Direction(points[i], points[i + 1]);
            var dot = (before.X * after.X) + (before.Y * after.Y);
            var isRight = (before.X * after.Y) - (before.Y * after.X) > 0;
            var corner = new PointF64(points[i].X - ((before.Y + after.Y) * distance / (1 + dot)), points[i].Y + ((before.X + after.X) * distance / (1 + dot)));
            var radius = radii[i - 1] + (isRight ? -distance : distance);
            var way = radius * Math.Sqrt((1 - dot) / (1 + dot));
            path.LineTo(new(corner.X - (before.X * way), corner.Y - (before.Y * way)));
            path.ArcTo(new SizeF64(radius, radius), 0, ArcSize.Small, isRight ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, new(corner.X + (after.X * way), corner.Y + (after.Y * way)));
            before = after;
        }

        path.LineTo(new(points[^1].X - (before.Y * distance), points[^1].Y + (before.X * distance)));
        return path;
    }

    private static PointF64 Direction(PointF64 from, PointF64 to)
    {
        var (x, y) = (to.X - from.X, to.Y - from.Y);
        var length = Math.Sqrt((x * x) + (y * y));
        return new(x / length, y / length);
    }
}

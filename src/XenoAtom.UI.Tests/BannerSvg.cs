// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Gallery.Looks;

namespace XenoAtom.UI.Tests;

/// <summary>Writes the banner of the gallery as a file that needs no font.</summary>
internal static partial class BannerSvg
{
    public static string Create(BannerColors colors)
    {
        var shape = BannerShape.Find(1200);
        var defs = new StringBuilder();
        var body = new StringBuilder();
        Rect(Define("ground", shape.CreateGround(colors)));
        Rect(Define("blue-glow", shape.CreateBlueGlow(colors)));
        Rect(Define("rose-glow", shape.CreateRoseGlow(colors)));

        // The deviation is half of what a layer calls its blur.
        defs.Append(CultureInfo.InvariantCulture, $"    <filter id=\"soft\" filterUnits=\"userSpaceOnUse\" x=\"-60\" y=\"-60\" width=\"{shape.Width + 120}\" height=\"{shape.Height + 120}\">\n      <feGaussianBlur stdDeviation=\"{BannerShape.ShadowBlur / 2}\"/>\n    </filter>\n");
        Line("    ", shape.CreateShadow(out var width).Build(), width, Hex(BannerColors.ShadowColor), $" opacity=\"{Number(colors.Shadow)}\" filter=\"url(#soft)\"");
        for (var i = 0; i < BannerShape.Bands.Length; i++)
        {
            var (from, to) = shape.FindBand(i);
            Line("    ", shape.CreateLine((from + to) / 2).Build(), to - from, Define($"band-{i + 1}", shape.CreateBandColors(i)));
        }

        var logo = Logo.GetPlace(new PointF64(shape.LogoCenter.X - (shape.LogoSize / 2), shape.LogoCenter.Y - (shape.LogoSize / 2)), shape.LogoSize);
        body.Append(CultureInfo.InvariantCulture, $"    <g transform=\"translate({Number(logo.M31)} {Number(logo.M32)}) scale({Number(logo.M11)})\">\n");
        string[] names = ["lit", "shaded", "element-lit", "element-shaded"];
        var paints = names.Select((name, i) => Define(name, Logo.Parts[i].Colors)).ToArray();
        Line("      ", Logo.Edges[0], Logo.EdgeWidth, paints[1]);
        Line("      ", Logo.Edges[1], Logo.EdgeWidth, paints[3]);
        for (var i = 0; i < names.Length; i++)
        {
            Fill("      ", Logo.Parts[i].Path, paints[i], "");
        }

        body.Append("    </g>\n");
        Letters(Logo.Name, 0, shape.Name, shape.NameSize, colors.Ink);
        Letters(Logo.Suffix, Logo.NameLength, shape.Name, shape.NameSize, colors.Ink);
        Letters(Logo.Tagline, 0, shape.Tagline, shape.TaglineSize, colors.Tagline);
        return string.Create(CultureInfo.InvariantCulture, $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <svg width="{shape.Width}" height="{shape.Height}" viewBox="0 0 {shape.Width} {shape.Height}" fill="none" xmlns="http://www.w3.org/2000/svg" role="img" aria-labelledby="title desc">
              <title id="title">XenoAtom.UI</title>
              <desc id="desc">The logo and the name, reactive desktop UI for .NET, with five bands of color that bend around the logo.</desc>
              <!-- GalleryBannerTests makes this file from the banner of the gallery, with UPDATE_BANNER=1. The letters are paths of the font Outfit, (c) 2021 The Outfit Project Authors, OFL 1.1. -->
              <defs>
                <clipPath id="edge">
                  <rect width="{shape.Width}" height="{shape.Height}" rx="16"/>
                </clipPath>

            """).ReplaceLineEndings("\n") + defs + "  </defs>\n  <g clip-path=\"url(#edge)\">\n" + body + "  </g>\n</svg>\n";

        void Rect(string paint) => body.Append(CultureInfo.InvariantCulture, $"    <rect width=\"{shape.Width}\" height=\"{shape.Height}\" fill=\"{paint}\"/>\n");

        void Fill(string indent, GeometryPath path, string paint, string more) => body.Append(CultureInfo.InvariantCulture, $"{indent}<path d=\"{Text(path)}\" fill=\"{paint}\"{more}/>\n");

        void Line(string indent, GeometryPath path, double lineWidth, string paint, string more = "") => body.Append(CultureInfo.InvariantCulture, $"{indent}<path d=\"{Text(path)}\" stroke=\"{paint}\" stroke-width=\"{Number(lineWidth)}\"{more}/>\n");

        void Letters(GeometryPath path, double start, PointF64 at, double size, Color color)
            => Fill("    ", path, Hex(color), string.Create(CultureInfo.InvariantCulture, $" transform=\"translate({Number(at.X + (start * size / 100))} {Number(at.Y)}) scale({Number(size / 100)})\""));

        string Define(string id, Gradient gradient)
        {
            var (kind, place) = gradient switch
            {
                LinearGradient linear => ("linearGradient", $"x1=\"{Number(linear.Start.X)}\" y1=\"{Number(linear.Start.Y)}\" x2=\"{Number(linear.End.X)}\" y2=\"{Number(linear.End.Y)}\""),
                RadialGradient radial => ("radialGradient", $"cx=\"{Number(radial.EndCenter.X)}\" cy=\"{Number(radial.EndCenter.Y)}\" r=\"{Number(radial.EndRadius)}\""),
                _ => throw new ArgumentException("A banner has no such gradient.", nameof(gradient)),
            };
            defs.Append(CultureInfo.InvariantCulture, $"    <{kind} id=\"{id}\" {place} gradientUnits=\"userSpaceOnUse\">\n");
            foreach (var stop in gradient.Stops)
            {
                var opacity = stop.Color.A < 1 ? $" stop-opacity=\"{Number(stop.Color.A)}\"" : "";
                defs.Append(CultureInfo.InvariantCulture, $"      <stop offset=\"{Number(stop.Offset)}\" stop-color=\"{Hex(stop.Color)}\"{opacity}/>\n");
            }

            defs.Append(CultureInfo.InvariantCulture, $"    </{kind}>\n");
            return $"url(#{id})";
        }
    }

    [GeneratedRegex(@"-?[0-9]+\.[0-9]+")]
    private static partial Regex Fraction { get; }

    private static string Number(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    private static string Text(GeometryPath path) => Fraction.Replace(path.ToSvgString(), static match => double.Parse(match.ValueSpan, CultureInfo.InvariantCulture).ToString("0.00", CultureInfo.InvariantCulture));

    private static string Hex(Color color)
    {
        var bytes = (ColorRgba8)color;
        return string.Create(CultureInfo.InvariantCulture, $"#{bytes.R:X2}{bytes.G:X2}{bytes.B:X2}");
    }
}

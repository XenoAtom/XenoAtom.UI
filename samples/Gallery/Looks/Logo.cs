// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Rendering;

namespace Gallery.Looks;

/// <summary>The logo of XenoAtom.UI, with the shapes and the colors of <c>img/XenoAtom.UI.svg</c>. It has its own colors, so it is the same in all themes.</summary>
internal static class Logo
{
    /// <summary>The side of the square around the logo in the numbers of the file.</summary>
    private const double Side = 512;

    /// <summary>What is between the logo and the square around it, at the top, the bottom and the sides.</summary>
    private const double Edge = 16;

    /// <summary>The slope of all slanted edges.</summary>
    public const double Slope = 3d / 8;

    /// <summary>The two panes, and the element between them, each with its lit and its shaded side. A test compares them with the file.</summary>
    internal static readonly (GeometryPath Path, LinearGradient Colors)[] Parts =
    [
        Part("M16 73.36A20 20 0 0 1 28.98 54.63L104.98 26.13A20 20 0 0 1 132 44.86V318.57A10 10 0 0 0 138.49 327.93L256 372V496L28.98 410.87A20 20 0 0 1 16 392.14Z", new(40, 16), new(230, 480), "#7BE6FF", "#34AFFF", "#1969F1"),
        Part("M496 73.36A20 20 0 0 0 483.02 54.63L407.02 26.13A20 20 0 0 0 380 44.86V318.57A10 10 0 0 1 373.51 327.93L256 372V496L483.02 410.87A20 20 0 0 0 496 392.14Z", new(420, 16), new(330, 480), "#2F9DFF", "#1769F0", "#0B2FA6"),
        Part("M256 16V329L184.98 302.37A20 20 0 0 1 172 283.64V61.36A20 20 0 0 1 184.98 42.63Z", new(216, 16), new(230, 329), "#FFD774", "#FFA531", "#FA6A1C"),
        Part("M256 16V329L327.02 302.37A20 20 0 0 0 340 283.64V61.36A20 20 0 0 0 327.02 42.63Z", new(296, 16), new(290, 329), "#FFB03A", "#FB7A1E", "#E03A1E"),
    ];

    /// <summary>Draws the logo so that it fills a square. The light comes from the left in each language.</summary>
    public static void Draw(DrawContext context, PointF64 position, double size)
    {
        var scale = size / (Side - (2 * Edge));
        var transform = Matrix3x2F64.CreateTranslation(-Edge, -Edge) * Matrix3x2F64.CreateScale(scale, scale) * Matrix3x2F64.CreateTranslation(position.X, position.Y) * context.Transform;
        foreach (var (path, colors) in Parts)
        {
            context.Recorder.Fill(path, colors, transform);
        }
    }

    private static (GeometryPath Path, LinearGradient Colors) Part(string path, PointF64 start, PointF64 end, string first, string second, string third)
        => (GeometryPath.Parse(path), new LinearGradient(start, end, [new(0, Color.Parse(first)), new(.45, Color.Parse(second)), new(1, Color.Parse(third))]));
}

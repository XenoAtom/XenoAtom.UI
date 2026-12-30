// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;

namespace XenoAtom.UI.Rendering;

/// <summary>The wave below a text with a problem.</summary>
internal static class WaveShape
{
    // One wave is as wide as this. A long one is made of several pieces, each with a shape that is made once.
    private const double Length = 4;
    private const int MostInPiece = 32;
    private const double Height = 2;

    // Something without a width, such as a sign that is missing, still has to be seen.
    private const int Least = 2;

    private static readonly GeometryPath?[] s_pieces = new GeometryPath?[MostInPiece + 1];

    /// <summary>Draws a wave of whole periods below a text.</summary>
    public static void Draw(DrawContext context, RectF64 place, ThemeColor color)
    {
        var count = Math.Max(Least, (int)Math.Round(place.Width / Length));
        var (x, y, ink) = (place.Left, place.Bottom - Height - 1, context.GetColor(color));
        for (; count > 0; count -= MostInPiece)
        {
            var piece = Math.Min(count, MostInPiece);
            var origin = context.Transform;
            context.Recorder.Stroke(GetPiece(piece), new Stroke(1.2) { Cap = LineCap.Round, Join = LineJoin.Round }, ink, Matrix3x2F64.CreateTranslation(origin.M31 + x, origin.M32 + y));
            x += piece * Length;
        }
    }

    private static GeometryPath GetPiece(int count)
    {
        if (s_pieces[count] is { } made)
        {
            return made;
        }

        var text = new System.Text.StringBuilder("M0 2");
        for (var i = 0; i < count; i++)
        {
            text.Append("l2-2 2 2");
        }

        return s_pieces[count] = GeometryPath.Parse(text.ToString());
    }
}

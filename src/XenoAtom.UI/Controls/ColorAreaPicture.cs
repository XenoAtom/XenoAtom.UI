// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Numerics;
using System.Runtime.InteropServices;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>The colors of a <see cref="ColorArea"/> as a small picture that is drawn larger, and the edge of what a screen can show. Both are made again only for another hue or another size.</summary>
/// <remarks>
/// The colors change so little from one pixel to the next that nobody sees the difference to a picture with all pixels. A gradient would be a new object for each step of a drag.
/// </remarks>
internal sealed class ColorAreaPicture
{
    private const int Width = 128;
    private const int Height = 96;

    // The colors of a row of OKLCH that are computed. Those between them are mixed.
    private const int Samples = 16;

    // A lightness of OKLCH below which each hue has less chroma, the darker it is.
    private const double Dark = .2;

    // Each new picture goes into the other one: so the scene has another image, and one that is drawn just now does not change.
    private readonly WritableBitmap?[] _pictures = new WritableBitmap?[2];
    private readonly PathBuilder _beyond = new();
    private int _current;
    private (ColorModel Model, double Hue, SizeF64 Size, double Handle, bool IsMirrored)? _made;

    /// <summary>Gets the picture, with the right colors.</summary>
    public WritableBitmap Get(ColorArea area)
    {
        var next = (area.Model, area.Hue, area.Size, ColorArea.GetHandleSide(area.Scope!.Sizes), area.IsRightToLeft);
        if (_made != next)
        {
            _made = next;
            _current ^= 1;
            var picture = _pictures[_current] ??= new WritableBitmap(new Size32(Width, Height), BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque);
            if (area.Model == ColorModel.Oklch)
            {
                FillOklch(area, picture);
            }
            else
            {
                FillHsv(area, picture);
            }
        }

        return _pictures[_current]!;
    }

    /// <summary>Gets the part of the area that no screen shows. It belongs to the last <see cref="Get"/>, and is empty for HSV.</summary>
    public PathBuilder Beyond => _beyond;

    private void FillHsv(ColorArea area, WritableBitmap picture)
    {
        _beyond.Clear();
        var (red, green, blue, _) = (ColorRgba8)ColorPoint.GetVivid(ColorModel.Hsv, area.Hue);
        Span<double> sides = stackalloc double[Width];
        GetSides(area, sides);
        using var writer = picture.LockWrite();
        for (var y = 0; y < Height; y++)
        {
            var row = MemoryMarshal.Cast<byte, ColorRgba8>(writer.GetRow(y));
            var up = GetUp(area, y) / 100;
            for (var x = 0; x < Width; x++)
            {
                var side = sides[x] / 100;
                row[x] = new ColorRgba8(Mix(red, side, up), Mix(green, side, up), Mix(blue, side, up));
            }
        }

        static byte Mix(byte part, double side, double up) => (byte)(((byte.MaxValue - (side * (byte.MaxValue - part))) * up) + .5);
    }

    private void FillOklch(ColorArea area, WritableBitmap picture)
    {
        _beyond.Clear();
        var hue = area.Hue;
        var most = ColorPoint.MostChroma;

        // From the top to the bottom along the edge, and back along the end of the area.
        var end = area.GetPlace(most, 1).X > area.GetPlace(0, 1).X ? area.Size.Width : 0;
        _beyond.MoveTo(new PointF64(end, 0));
        Span<double> sides = stackalloc double[Width];
        Span<Vector3> samples = stackalloc Vector3[Samples + 2];
        GetSides(area, sides);
        var edge = most;
        using var writer = picture.LockWrite();
        for (var y = 0; y < Height; y++)
        {
            var row = MemoryMarshal.Cast<byte, ColorRgba8>(writer.GetRow(y));
            var up = GetUp(area, y);
            var found = FindEdge(up, hue, most);

            // Next to black each chroma is less than half a step away from a color of the screen. The lines still go on to the bottom.
            edge = up < Dark ? Math.Min(edge, found) : found;
            var corner = new PointF64(edge >= most ? end : area.GetPlace(edge, up).X, (y + .5) * area.Size.Height / Height);
            _beyond.LineTo(y == 0 ? new PointF64(corner.X, 0) : corner);
            if (y == Height - 1)
            {
                _beyond.LineTo(new PointF64(corner.X, area.Size.Height));
            }

            // Next to the edge a part of the color comes to its end, and changes the most. So the samples are nearer to each other there.
            for (var i = 0; i <= Samples; i++)
            {
                var (red, green, blue) = Color.FromOklch(up, edge * i * ((2 * Samples) - i) / (Samples * Samples), hue).ToEncodedSrgb();
                samples[i] = Vector3.Clamp(new Vector3(red, green, blue), Vector3.Zero, Vector3.One) * byte.MaxValue;
            }

            // Beyond the edge the nearest color is about the one at the edge.
            samples[Samples + 1] = samples[Samples];
            var scale = edge > 0 ? 1 / edge : 0;
            for (var x = 0; x < Width; x++)
            {
                var place = Samples * (1 - Math.Sqrt(1 - Math.Min(1, sides[x] * scale)));
                var i = (int)place;
                var color = Vector3.Lerp(samples[i], samples[i + 1], (float)(place - i)) + new Vector3(.5f);
                row[x] = new ColorRgba8((byte)color.X, (byte)color.Y, (byte)color.Z);
            }
        }

        _beyond.LineTo(new PointF64(end, area.Size.Height));
        _beyond.Close();
    }

    /// <summary>Finds the largest chroma of sRGB for a lightness and a hue.</summary>
    private static double FindEdge(double lightness, double hue, double most)
    {
        if (ColorPoint.IsShown(Color.FromOklch(lightness, most, hue)))
        {
            return most;
        }

        var (inside, outside) = (0d, most);
        for (var i = 0; i < 10; i++)
        {
            var middle = (inside + outside) / 2;
            (inside, outside) = ColorPoint.IsShown(Color.FromOklch(lightness, middle, hue)) ? (middle, outside) : (inside, middle);
        }

        return inside;
    }

    private static void GetSides(ColorArea area, Span<double> sides)
    {
        for (var x = 0; x < sides.Length; x++)
        {
            sides[x] = area.GetValues(new PointF64((x + .5) * area.Size.Width / Width, 0)).Side;
        }
    }

    private static double GetUp(ColorArea area, int y) => area.GetValues(new PointF64(0, (y + .5) * area.Size.Height / Height)).Up;
}

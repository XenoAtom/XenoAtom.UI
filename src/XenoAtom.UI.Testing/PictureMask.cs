// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Testing;

/// <summary>Paints over the places of a picture that a comparison must not see.</summary>
internal static class PictureMask
{
    private const double Tolerance = 1e-6;

    private static readonly ColorRgba8 s_color = new(128, 128, 128);

    public static Bitmap Apply(PictureResult picture, ReadOnlySpan<RectF64> masks)
    {
        var bitmap = picture.Bitmap!;
        if (masks.IsEmpty)
        {
            return bitmap;
        }

        var parts = new Rect32[masks.Length];
        var all = new Rect32(Point32.Zero, bitmap.Size);
        for (var i = 0; i < masks.Length; i++)
        {
            // A pixel with only a part in the mask belongs to it.
            var (mask, origin, scale) = (masks[i], picture.Origin, picture.Scale);
            if (double.IsNaN(mask.Left + mask.Top + mask.Right + mask.Bottom))
            {
                throw new ArgumentException($"A mask has no place: {mask}.", nameof(masks));
            }

            if (!(mask.Width > 0 && mask.Height > 0))
            {
                continue;
            }

            var (left, top) = (Floor((mask.Left - origin.X) * scale), Floor((mask.Top - origin.Y) * scale));
            var (right, bottom) = (Ceiling((mask.Right - origin.X) * scale), Ceiling((mask.Bottom - origin.Y) * scale));
            parts[i] = Rect32.Intersect(Rect32.FromSize(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top)), all);
        }

        var source = bitmap.ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight);
        return Bitmap.Create(source.Size, BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight, (source, parts), static (bytes, state) =>
        {
            var pixels = MemoryMarshal.Cast<byte, ColorRgba8>(bytes);
            var width = state.source.Size.Width;
            for (var y = 0; y < state.source.Size.Height; y++)
            {
                var row = pixels.Slice(y * width, width);
                MemoryMarshal.Cast<byte, ColorRgba8>(state.source.GetRow(y))[..width].CopyTo(row);
                foreach (var part in state.parts)
                {
                    if (y >= part.Top && y < part.Bottom)
                    {
                        row[part.Left..part.Right].Fill(s_color);
                    }
                }
            }
        });

        // Far outside is as good as the edge, and has no number of 32 bits.
        // An edge that is on a pixel stays there, although the calculation is a little off.
        static int Floor(double value) => (int)Math.Clamp(Math.Floor(value + Tolerance), -1e8, 1e8);
        static int Ceiling(double value) => (int)Math.Clamp(Math.Ceiling(value - Tolerance), -1e8, 1e8);
    }
}

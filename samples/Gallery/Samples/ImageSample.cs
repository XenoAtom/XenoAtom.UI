// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>An image that the app has made itself. For a file, write new Image("photos/alps.jpg").</summary>
internal static class ImageSample
{
    public static Visual Create() => new HStack(
        new Image(CreateEvening()) { Name = "An evening", Width = 160, Height = 100 },
        new Image(CreateEvening()) { Name = "The same as a square", Width = 100, Height = 100, Fit = ImageFit.Cover }) { Spacing = 8 };

    /// <summary>A sun above hills, 192 by 120 pixels.</summary>
    internal static Bitmap CreateEvening()
    {
        const int Width = 192;
        const int Height = 120;
        return Bitmap.Create(new Size32(Width, Height), BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque, 0, static (pixels, _) =>
        {
            for (var i = 0; i < Width * Height; i++)
            {
                var (x, y) = (i % Width, i / Width);
                var hill = 84 + (12 * Math.Sin(x / 21d)) + (5 * Math.Sin(x / 7d));
                var isSun = ((x - 128) * (x - 128)) + ((y - 62) * (y - 62)) < 400;
                (int R, int G, int B) color = y > hill ? (24, 38, 58) : isSun ? (255, 196, 96) : (70 + y, 60 + (y / 2), 130 - (y / 3));
                (pixels[4 * i], pixels[(4 * i) + 1], pixels[(4 * i) + 2], pixels[(4 * i) + 3]) = ((byte)color.R, (byte)color.G, (byte)color.B, 255);
            }
        });
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What is known of an image file, and its pixels.</summary>
/// <param name="Path">The complete path.</param>
/// <param name="Stamp">The length and the time of the file. When one of them changes, it is another image.</param>
/// <param name="PixelSize">The size of the whole image in pixels.</param>
/// <param name="NaturalSize">The size in units.</param>
/// <param name="Divisor">How many times smaller the pixels are: 1, 2, 4 or 8.</param>
/// <param name="Bitmap">The pixels, or <see langword="null"/> when nobody has needed them yet.</param>
internal sealed record LoadedImage(string Path, (long Length, DateTime WrittenAt) Stamp, Size32 PixelSize, SizeF64 NaturalSize, int Divisor, Bitmap? Bitmap)
{
    /// <summary>Gets the memory of the pixels.</summary>
    public long ByteCount => Bitmap is null ? 0 : (long)Bitmap.Stride * Bitmap.Height;

    /// <summary>Gets how many times smaller than the image the pixels can be for a room. JPEG decodes such a size in much less time.</summary>
    public static int GetDivisor(Size32 pixels, ImageFit fit, SizeF64 room)
    {
        var size = Image.GetSize(fit, new SizeF64(pixels.Width, pixels.Height), room);
        for (var divisor = 8; divisor > 1; divisor /= 2)
        {
            if ((double)pixels.Width / divisor >= size.Width && (double)pixels.Height / divisor >= size.Height)
            {
                return divisor;
            }
        }

        return 1;
    }

    /// <summary>Gets whether the pixels are enough for a room, in pixels of the display.</summary>
    public bool IsEnoughFor(ImageFit fit, SizeF64 room) => IsEmpty(room) || (Bitmap is not null && Divisor <= GetDivisor(PixelSize, fit, room));

    /// <summary>Gets whether nothing can be seen in a room.</summary>
    public static bool IsEmpty(SizeF64 room) => !(room.Width > 0 && room.Height > 0);
}

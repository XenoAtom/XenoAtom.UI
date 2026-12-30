// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl;

/// <summary>The pixels of a window that the CPU writes, and that the window system shows.</summary>
internal abstract class WindowPixels : IDisposable
{
    /// <summary>Gets the pixels for the next frame. Without <see cref="Show"/> after it, nothing has happened.</summary>
    /// <param name="size">The size of the window in pixels.</param>
    /// <param name="image">The pixels.</param>
    /// <returns>Whether there are some. If not, the window system still reads all of them.</returns>
    public abstract bool TryGet(Size32 size, out WindowImage image);

    /// <summary>Shows the pixels of the last <see cref="TryGet"/>.</summary>
    /// <param name="changes">What differs from the frame before. The rest is the same.</param>
    public abstract void Show(in PixelArea changes);

    public abstract void Dispose();
}

/// <summary>Pixels for the next frame of a window.</summary>
/// <param name="Pixels">The first one.</param>
/// <param name="Stride">The bytes from one row to the next one.</param>
/// <param name="Size">How many there are.</param>
/// <param name="Format">Their format.</param>
/// <param name="IsTransparent">Whether the window system uses their alpha.</param>
/// <param name="Age">How many frames ago they were shown, as in <see cref="RedrawHistory.GetArea"/>.</param>
/// <param name="HasLostFrame">Whether the window does not have its last frame any more.</param>
internal readonly record struct WindowImage(nint Pixels, int Stride, Size32 Size, BitmapFormat Format, bool IsTransparent, int Age, bool HasLostFrame);

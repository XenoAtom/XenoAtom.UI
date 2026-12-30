// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl;

/// <summary>The pixels of a window that the CPU writes, and that the window system shows.</summary>
internal abstract class WindowPixels : IDisposable
{
    /// <summary>Gets how many pixels the next frame has. This is called before <see cref="TryGet"/>, which is only for a frame that differs from the last one.</summary>
    /// <param name="size">The size of the window in pixels.</param>
    /// <param name="hasLostFrame">Whether the window does not have its last frame any more.</param>
    public abstract Size32 GetSize(Size32 size, out bool hasLostFrame);

    /// <summary>Gets the pixels for the next frame. Without <see cref="Show"/> after it, nothing has happened.</summary>
    /// <param name="size">What <see cref="GetSize"/> has given.</param>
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
/// <param name="Format">Their format.</param>
/// <param name="IsTransparent">Whether the window system uses their alpha.</param>
/// <param name="Age">How many frames ago they were shown, as in <see cref="RedrawHistory.GetArea"/>.</param>
internal readonly record struct WindowImage(nint Pixels, int Stride, BitmapFormat Format, bool IsTransparent, int Age);

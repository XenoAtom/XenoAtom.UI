// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl;

/// <summary>The pixels that SDL has for a window. There is one image, and SDL keeps it until the window has another size.</summary>
/// <param name="window">The window.</param>
/// <param name="isTransparent">Whether the window has an alpha.</param>
/// <param name="tellsAlpha">Whether the format of the pixels says that they have one.</param>
internal sealed unsafe class SdlPixels(nint window, bool isTransparent, bool tellsAlpha) : WindowPixels
{
    private SDL.Surface* _surface;
    private nint _pixels;

    public override Size32 GetSize(Size32 size, out bool hasLostFrame)
    {
        _surface = (SDL.Surface*)SdlException.Check(SDL.GetWindowSurface(window));
        hasLostFrame = _surface->Pixels != _pixels;
        _pixels = _surface->Pixels;
        return new Size32(_surface->Width, _surface->Height);
    }

    public override bool TryGet(Size32 size, out WindowImage image)
    {
        ref readonly var surface = ref *_surface;
        var format = surface.Format switch
        {
            SDL.PixelFormat.XRGB8888 or SDL.PixelFormat.ARGB8888 => BitmapFormat.Bgra8Srgb,
            SDL.PixelFormat.XBGR8888 or SDL.PixelFormat.ABGR8888 => BitmapFormat.Rgba8Srgb,
            var other => throw new PlatformNotSupportedException($"The window has pixels of the format {other}."),
        };
        var hasAlpha = isTransparent && (!tellsAlpha || surface.Format is SDL.PixelFormat.ARGB8888 or SDL.PixelFormat.ABGR8888);
        image = new WindowImage(_pixels, surface.Pitch, format, hasAlpha, Age: 1);
        return true;
    }

    public override void Show(in PixelArea changes)
    {
        if (changes.IsEverything)
        {
            SdlException.Check(SDL.UpdateWindowSurface(window));
            return;
        }

        if (changes.IsEmpty)
        {
            // The same frame once more. SDL takes no rectangles for an error.
            return;
        }

        Span<SDL.Rect> rects = stackalloc SDL.Rect[changes.Count];
        for (var i = 0; i < rects.Length; i++)
        {
            var rect = changes[i];
            rects[i] = new SDL.Rect { X = rect.Left, Y = rect.Top, W = rect.Width, H = rect.Height };
        }

        SdlException.Check(SDL.UpdateWindowSurfaceRects(window, rects, rects.Length));
    }

    public override void Dispose()
    {
    }
}

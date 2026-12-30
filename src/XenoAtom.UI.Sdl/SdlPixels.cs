// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl;

/// <summary>The pixels that SDL has for a window. There is one image, and SDL keeps it until the window has another size.</summary>
/// <param name="window">The window.</param>
/// <param name="isTransparent">Whether the window has an alpha.</param>
/// <param name="tellsAlpha">Whether the format of the pixels says that they have one.</param>
internal sealed unsafe class SdlPixels(SDL_Window window, bool isTransparent, bool tellsAlpha) : WindowPixels
{
    private SDL_Surface* _surface;
    private nint _pixels;

    public override Size32 GetSize(Size32 size, out bool hasLostFrame)
    {
        _surface = SDL_GetWindowSurface(window);
        SdlException.Check(_surface is not null);
        hasLostFrame = (nint)_surface->pixels != _pixels;
        _pixels = (nint)_surface->pixels;
        return new Size32(_surface->w, _surface->h);
    }

    public override bool TryGet(Size32 size, out WindowImage image)
    {
        ref readonly var surface = ref *_surface;
        var format = surface.format switch
        {
            SDL_PixelFormat.SDL_PIXELFORMAT_XRGB8888 or SDL_PixelFormat.SDL_PIXELFORMAT_ARGB8888 => BitmapFormat.Bgra8Srgb,
            SDL_PixelFormat.SDL_PIXELFORMAT_XBGR8888 or SDL_PixelFormat.SDL_PIXELFORMAT_ABGR8888 => BitmapFormat.Rgba8Srgb,
            var other => throw new PlatformNotSupportedException($"The window has pixels of the format {other}."),
        };
        var hasAlpha = isTransparent && (!tellsAlpha || surface.format is SDL_PixelFormat.SDL_PIXELFORMAT_ARGB8888 or SDL_PixelFormat.SDL_PIXELFORMAT_ABGR8888);
        image = new WindowImage(_pixels, surface.pitch, format, hasAlpha, Age: 1);
        return true;
    }

    public override void Show(in PixelArea changes)
    {
        if (changes.IsEverything)
        {
            SdlException.Check(SDL_UpdateWindowSurface(window));
            return;
        }

        if (changes.IsEmpty)
        {
            // The same frame once more. SDL takes no rectangles for an error.
            return;
        }

        Span<SDL_Rect> rects = stackalloc SDL_Rect[changes.Count];
        for (var i = 0; i < rects.Length; i++)
        {
            var rect = changes[i];
            rects[i] = new SDL_Rect { x = rect.Left, y = rect.Top, w = rect.Width, h = rect.Height };
        }

        fixed (SDL_Rect* first = rects)
        {
            SdlException.Check(SDL_UpdateWindowSurfaceRects(window, first, rects.Length));
        }
    }

    public override void Dispose()
    {
    }
}

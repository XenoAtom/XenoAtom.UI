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
    private nint _pixels;

    public override bool TryGet(Size32 size, out WindowImage image)
    {
        ref readonly var surface = ref *(SDL.Surface*)SdlException.Check(SDL.GetWindowSurface(window));
        var isNew = surface.Pixels != _pixels;
        _pixels = surface.Pixels;
        var format = surface.Format switch
        {
            SDL.PixelFormat.XRGB8888 or SDL.PixelFormat.ARGB8888 => BitmapFormat.Bgra8Srgb,
            SDL.PixelFormat.XBGR8888 or SDL.PixelFormat.ABGR8888 => BitmapFormat.Rgba8Srgb,
            var other => throw new PlatformNotSupportedException($"The window has pixels of the format {other}."),
        };
        var hasAlpha = isTransparent && (!tellsAlpha || surface.Format is SDL.PixelFormat.ARGB8888 or SDL.PixelFormat.ABGR8888);
        image = new WindowImage(_pixels, surface.Pitch, new Size32(surface.Width, surface.Height), format, hasAlpha, Age: 1, isNew);
        return true;
    }

    public override void Show(in PixelArea changes)
    {
        if (changes.IsEverything)
        {
            SdlException.Check(SDL.UpdateWindowSurface(window));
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

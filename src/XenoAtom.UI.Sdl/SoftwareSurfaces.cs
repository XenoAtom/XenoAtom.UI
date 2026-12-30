// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>Draws the frames with the CPU, right into the pixels that SDL shows.</summary>
internal sealed class SoftwareSurfaces : WindowSurfaces
{
    private readonly BitmapRenderer _renderer = new();

    // How many windows measure their frames.
    private int _meters;

    public SoftwareSurfaces() => Graphics = new GraphicsInfo("CPU", IsCpu: true);

    public override SDL.WindowFlags WindowFlags => 0;

    public override WindowSurface Create(nint window, bool isTransparent)
    {
        // The driver of SDL for Wayland has no pixels of its own, and needs OpenGL to show ours.
        if (SDL.GetCurrentVideoDriver() == "x11")
        {
            // Otherwise SDL draws the pixels with OpenGL, which can still have the old size of a window that has just got another one. Then the picture
            // is shrunk, and stays so.
            SDL.SetHint(SDL.Hints.FramebufferAcceleration, "0");
        }

        return new Surface(this, window, isTransparent);
    }

    public override void Dispose()
    {
    }

    private sealed unsafe class Surface(SoftwareSurfaces surfaces, nint window, bool isTransparent) : WindowSurface
    {
        private readonly RedrawHistory _history = new();

        // The pixels of the last frame. SDL keeps them until the window has another size.
        private nint _pixels;

        public override bool? IsTransparent => _isTransparent;

        private bool? _isTransparent;
        private SurfaceMeter? _meter;

        public override IFrameMeter Meter => _meter ??= new SurfaceMeter(surfaces);

        public override PresentResult Present(in WindowFrame frame, in WindowMetrics metrics)
        {
            _meter?.Forget();
            if (metrics.Pixels.Width <= 0 || metrics.Pixels.Height <= 0)
            {
                return PresentResult.Hidden;
            }

            ref readonly var surface = ref *(SDL.Surface*)SdlException.Check(SDL.GetWindowSurface(window));
            if (surface.Pixels != _pixels)
            {
                _pixels = surface.Pixels;
                _history.Invalidate();
            }

            var size = new Size32(surface.Width, surface.Height);
            var options = new RenderOptions { Background = frame.Background, Transform = Matrix3x2F64.CreateScale(metrics.Scale) };
            _history.Update(frame.Picture, options);
            if (!_history.HasChanges(size) && !frame.WantsShown)
            {
                return PresentResult.Shown;
            }

            var format = surface.Format switch
            {
                SDL.PixelFormat.XRGB8888 or SDL.PixelFormat.ARGB8888 => BitmapFormat.Bgra8Srgb,
                SDL.PixelFormat.XBGR8888 or SDL.PixelFormat.ABGR8888 => BitmapFormat.Rgba8Srgb,
                var other => throw new PlatformNotSupportedException($"The window has pixels of the format {other}."),
            };
            // With X11, SDL tells the format without an alpha also for a window that has one. The platform has checked that.
            _isTransparent = isTransparent && (surface.Format is SDL.PixelFormat.ARGB8888 or SDL.PixelFormat.ABGR8888 || SDL.GetCurrentVideoDriver() == "x11");
            var area = _history.GetArea(size, age: 1);
            var target = new BitmapSpan(size, format, _isTransparent == true ? BitmapAlpha.PremultipliedEncoded : BitmapAlpha.Opaque, new Span<byte>((void*)surface.Pixels, checked(surface.Pitch * surface.Height)), surface.Pitch);
            var result = surfaces._renderer.Render(target, frame.Picture, options with { Area = area });
            _meter?.Take(area);
            Show(area, size);
            _history.EndFrame(result);
            return PresentResult.Shown;
        }

        public override void Invalidate() => _history.Invalidate();

        public override void Dispose() => _meter?.IsOn = false;

        private void Show(in PixelArea area, Size32 size)
        {
            if (area.IsEverything)
            {
                SdlException.Check(SDL.UpdateWindowSurface(window));
                return;
            }

            Span<SDL.Rect> rects = stackalloc SDL.Rect[area.Count];
            for (var i = 0; i < rects.Length; i++)
            {
                var rect = area[i];
                rects[i] = new SDL.Rect { X = rect.Left, Y = rect.Top, W = rect.Width, H = rect.Height };
            }

            SdlException.Check(SDL.UpdateWindowSurfaceRects(window, rects, rects.Length));
        }
    }

    /// <summary>Tells what the renderer did for a window. It draws one frame after the other, and only the pixels that change.</summary>
    private sealed class SurfaceMeter(SoftwareSurfaces surfaces) : IFrameMeter
    {
        public bool IsOn
        {
            get;
            set
            {
                if (field != value)
                {
                    field = value;
                    surfaces._meters += value ? 1 : -1;
                    surfaces._renderer.CollectsStatistics = surfaces._meters > 0;
                    LastFrame = null;
                }
            }
        }

        public RenderStatistics? LastFrame { get; private set; }

        public PixelArea LastChanges { get; private set; }

        public bool AwaitsGpuTimes => false;

        public int ReadGpuTimes(Span<FrameGpuTime> times) => 0;

        public void Forget() => LastFrame = null;

        public void Take(in PixelArea area)
        {
            if (IsOn)
            {
                (LastFrame, LastChanges) = (surfaces._renderer.LastStatistics, area);
            }
        }
    }
}

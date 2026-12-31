// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>Draws the frames with the CPU, right into the pixels that the window system shows.</summary>
internal sealed class SoftwareSurfaces : WindowSurfaces
{
    private readonly BitmapRenderer _renderer = new();

    // How many windows measure their frames.
    private int _meters;

    // The connection with the compositor of Wayland.
    private WaylandMemory? _wayland;

    public SoftwareSurfaces() => Graphics = new GraphicsInfo("CPU", IsCpu: true);

    public override SDL_WindowFlags WindowFlags => 0;

    public override WindowSurface Create(SDL_Window window, bool isTransparent)
    {
        var driver = SDL_GetCurrentVideoDriver();
        if (OperatingSystem.IsLinux() && driver == "wayland")
        {
            // SDL has no pixels of its own there, and shows ours with OpenGL, which can be missing.
            _wayland ??= new WaylandMemory(SdlWindow.GetPointer(window, SDL_PROP_WINDOW_WAYLAND_DISPLAY_POINTER));
            return Create(new WaylandMemory.Window(_wayland, SdlWindow.GetPointer(window, SDL_PROP_WINDOW_WAYLAND_SURFACE_POINTER), isTransparent));
        }

        if (driver == "x11")
        {
            // Otherwise SDL draws the pixels with OpenGL, which can still have the old size of a window that has just got another one. Then the picture
            // is shrunk, and stays so.
            SDL_SetHint(SDL_HINT_FRAMEBUFFER_ACCELERATION, "0");
        }

        // With X11, SDL tells the format without an alpha also for a window that has one. The platform has checked that.
        return Create(new SdlPixels(window, isTransparent, tellsAlpha: driver != "x11"));
    }

    /// <summary>Creates what shows frames in the pixels of a window.</summary>
    internal WindowSurface Create(WindowPixels pixels) => new Surface(this, pixels);

    /// <summary>Frees what the renderer keeps for the next frames. The next one takes as long as a first one.</summary>
    internal void Trim() => _renderer.Trim();

    public override void Dispose()
    {
        if (OperatingSystem.IsLinux())
        {
            _wayland?.Dispose();
            _wayland = null;
        }
    }

    private sealed unsafe class Surface(SoftwareSurfaces surfaces, WindowPixels pixels) : WindowSurface
    {
        private readonly RedrawHistory _history = new();

        public override bool? IsTransparent => _isTransparent;

        public override long FrameCount => _frameCount;

        public override TimeSpan LastWait => TimeSpan.Zero;

        public override bool TryReadShown(out long frame, out TimeSpan age)
        {
            (frame, age) = (0, default);
            return false;
        }

        private long _frameCount;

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

            var options = new RenderOptions { Background = frame.Background, Transform = Matrix3x2F64.CreateScale(metrics.Scale) };
            _history.Update(frame.Picture, options);
            var size = pixels.GetSize(metrics.Pixels, out var hasLostFrame);
            if (hasLostFrame)
            {
                _history.Invalidate();
            }

            if (!_history.HasChanges(size) && !frame.WantsShown)
            {
                return PresentResult.Shown;
            }

            if (!pixels.TryGet(size, out var image))
            {
                return PresentResult.Later;
            }

            _isTransparent = image.IsTransparent;
            var target = new BitmapSpan(size, image.Format, image.IsTransparent ? BitmapAlpha.PremultipliedEncoded : BitmapAlpha.Opaque, new Span<byte>((void*)image.Pixels, checked(image.Stride * size.Height)), image.Stride);

            // The renderer has to draw what the history has compared, also when another thread gives an image slot something else meanwhile.
            var result = surfaces._renderer.Render(target, frame.Picture, options with { Area = _history.GetArea(size, image.Age), History = _history });
            var changes = _history.GetArea(size, age: 1);
            _meter?.Take(changes);
            pixels.Show(changes);
            _frameCount++;
            _history.EndFrame(result);
            return PresentResult.Shown;
        }

        public override void Invalidate() => _history.Invalidate();

        public override void Dispose()
        {
            _meter?.IsOn = false;
            pixels.Dispose();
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

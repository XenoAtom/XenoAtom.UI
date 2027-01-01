// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.Versioning;
using XenoAtom.Drawing.Metal;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Metal;

namespace XenoAtom.UI.Sdl;

/// <summary>Draws the frames with the GPU of a Mac, without a driver for Vulkan between.</summary>
[SupportedOSPlatform("macos26.0")]
internal sealed class MetalSurfaces(Func<MetalGraphics> create) : WindowSurfaces
{
    private Task<MetalGraphics>? _starting;
    private MetalGraphics? _graphics;

    public MetalSurfaces() : this(static () => new MetalGraphics())
    {
    }

    /// <summary>Gets the GPU, or <see langword="null"/> before the first window.</summary>
    public MetalGraphics? Gpu => _graphics;

    public override SDL_WindowFlags WindowFlags => SDL_GetCurrentVideoDriver() == "cocoa" ? SDL_WindowFlags.SDL_WINDOW_METAL : 0;

    /// <summary>Compiles the first pipelines while SDL opens the window and the application makes its visuals. macOS keeps them, so this needs no folder.</summary>
    public override void Start(string? cacheFolder) => _starting = Task.Run(() =>
    {
        var graphics = create();
        try
        {
            graphics.Prepare();
        }
        catch (MetalException)
        {
            // The first frame of a window tries it again, and tells the application when it fails too.
        }

        return graphics;
    });

    public override WindowSurface Create(SDL_Window window, bool isTransparent) => new Surface(this, window, isTransparent);

    public override SurfaceFailure GetFailure(Exception exception) => exception switch
    {
        MetalDeviceLostException => SurfaceFailure.Lost,
        MetalException => SurfaceFailure.Frame,
        _ => SurfaceFailure.None,
    };

    public override void Dispose()
    {
        if (_graphics is null && _starting is not null)
        {
            try
            {
                _graphics = _starting.GetAwaiter().GetResult();
            }
            catch (Exception exception) when (exception is MetalException or PlatformNotSupportedException)
            {
                // There is nothing to dispose.
            }
        }

        _graphics?.Dispose();
    }

    private MetalGraphics GetGraphics()
    {
        if (_graphics is null)
        {
            try
            {
                // From here on only the window thread uses it.
                _graphics = _starting!.GetAwaiter().GetResult();
            }
            catch (MetalException exception)
            {
                throw new PlatformNotSupportedException("Desktop.Metal has found no GPU. Desktop.Software draws without one.", exception);
            }

            _graphics.Restarted += OnLost;
            _graphics.FrameFailed += OnFrameFailed;
            Graphics = new GraphicsInfo(_graphics.Name, IsCpu: false);
        }

        return _graphics;
    }

    private sealed class Surface : WindowSurface
    {
        private readonly MetalPresenter _presenter;
        private readonly SDL_MetalView _view;

        public unsafe Surface(MetalSurfaces surfaces, SDL_Window window, bool isTransparent)
        {
            if (SDL_GetCurrentVideoDriver() is not "cocoa" and var driver)
            {
                throw new PlatformNotSupportedException($"Metal cannot show frames in a window of the SDL video driver \"{driver}\". Use Desktop.Software.");
            }

            var graphics = surfaces.GetGraphics();
            _view = SdlException.Check(SDL_Metal_CreateView(window));
            try
            {
                _presenter = new MetalPresenter(graphics, new Pomme.QuartzCore.CAMetalLayer(SdlException.Check((nint)SDL_Metal_GetLayer(_view))), isTransparent);
            }
            catch
            {
                SDL_Metal_DestroyView(_view);
                throw;
            }
        }

        public override bool? IsTransparent => _presenter.IsTransparent;

        public override long FrameCount => _presenter.FrameCount;

        public override TimeSpan LastWait => _presenter.LastWait;

        public override int? WaitingFrames => _presenter.WaitingFrames;

        public override Action? ImageReady
        {
            get => _presenter.ImageReady;
            set => _presenter.ImageReady = value;
        }

        public override bool IsUrgent
        {
            get => _presenter.Patience > TimeSpan.Zero;

            // Longer than one refresh, and too short for a person to notice.
            set => _presenter.Patience = value ? TimeSpan.FromMilliseconds(100) : TimeSpan.Zero;
        }

        public override IFrameMeter Meter => _presenter.Meter;

        public override PresentResult Present(in WindowFrame frame, in WindowMetrics metrics) => _presenter.Present(frame, metrics);

        public override bool TryReadShown(out long frame, out TimeSpan age)
        {
            var isRead = _presenter.TryReadShown(out frame, out _, out var timestamp);
            age = isRead ? Stopwatch.GetElapsedTime(timestamp) : default;
            return isRead;
        }

        public override bool CanRest => _presenter.CanRest;

        public override void Rest() => _presenter.Rest();

        public override void Invalidate() => _presenter.Invalidate();

        public override void Dispose()
        {
            _presenter.Dispose();
            SDL_Metal_DestroyView(_view);
        }
    }
}

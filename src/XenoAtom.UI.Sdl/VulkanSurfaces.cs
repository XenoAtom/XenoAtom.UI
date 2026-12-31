// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.Graphics;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Vulkan;

namespace XenoAtom.UI.Sdl;

/// <summary>Draws the frames with the GPU.</summary>
/// <param name="acceptsCpu">The first value of <see cref="AcceptsCpu"/>.</param>
internal sealed class VulkanSurfaces(bool acceptsCpu) : WindowSurfaces
{
    private Task<VulkanGraphics>? _starting;
    private VulkanGraphics? _graphics;

    // The device was lost, and nobody has looked at the next one yet.
    private bool _isRestarted;

    /// <summary>
    /// Gets or sets whether a driver that draws with the CPU, such as Lavapipe of Mesa, is good enough. It is slower than the renderer of <see cref="SoftwareSurfaces"/>.
    /// </summary>
    public bool AcceptsCpu { get; set; } = acceptsCpu;

    /// <summary>Gets the GPU, or <see langword="null"/> before the first window.</summary>
    public VulkanGraphics? Gpu => _graphics;

    public override SDL_WindowFlags WindowFlags => SDL_GetCurrentVideoDriver() == "cocoa" ? SDL_WindowFlags.SDL_WINDOW_METAL : 0;

    /// <summary>
    /// Finds the GPU and compiles the first pipelines while SDL opens the window and the application makes its visuals. Together they take some tenths of a
    /// second.
    /// </summary>
    public override void Start(string? cacheFolder)
    {
        var path = cacheFolder is null ? null : Path.Combine(cacheFolder, "pipelines.vulkan");
        _starting = Task.Run(() =>
        {
            var graphics = new VulkanGraphics(path);
            try
            {
                CheckAdapter(graphics);
            }
            catch
            {
                graphics.Dispose();
                throw;
            }

            try
            {
                graphics.Prepare();
            }
            catch (GraphicsException)
            {
                // The first frame of a window tries it again, and tells the application when it fails too.
            }

            return graphics;
        });
    }

    public override WindowSurface Create(SDL_Window window, bool isTransparent) => new Surface(this, window, isTransparent);

    public override SurfaceFailure GetFailure(Exception exception) => exception switch
    {
        GraphicsDeviceLostException => SurfaceFailure.Lost,
        GraphicsException => SurfaceFailure.Frame,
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
            catch (GraphicsException)
            {
                // There is nothing to dispose.
            }
        }

        _graphics?.Dispose();
    }

    private VulkanGraphics GetGraphics()
    {
        if (_graphics is not null)
        {
            return _graphics;
        }

        try
        {
            // From here on only the window thread uses it.
            _graphics = _starting!.GetAwaiter().GetResult();
            _graphics.Restarted += () =>
            {
                _isRestarted = true;
                OnLost();
            };
            Graphics = CheckAdapter(_graphics);
            return _graphics;
        }
        catch (GraphicsException exception)
        {
            var hint = OperatingSystem.IsMacOS() ? "macOS needs a driver for it: libMoltenVK.dylib of the package XenoAtom.Interop.moltenvk has to be beside the app. " : "";
            throw new PlatformNotSupportedException($"Desktop.Vulkan has found no GPU with Vulkan 1.3. {hint}Desktop.Software draws without a GPU.", exception);
        }
    }

    /// <summary>Tells what draws.</summary>
    /// <exception cref="GraphicsException">There is no GPU, or only a driver that is not good enough.</exception>
    private GraphicsInfo CheckAdapter(VulkanGraphics graphics)
    {
        var adapter = graphics.Device.Adapter;
        var isCpu = adapter.Kind == GraphicsAdapterKind.Cpu;
        return !isCpu || AcceptsCpu ? new GraphicsInfo(adapter.DeviceName, isCpu) : throw new GraphicsException($"The only driver for Vulkan draws with the CPU: {adapter.DeviceName}.");
    }

    private sealed class Surface : WindowSurface
    {
        private readonly VulkanSurfaces _surfaces;
        private readonly VulkanPresenter _presenter;
        private SDL_MetalView _metalView;

        public Surface(VulkanSurfaces surfaces, SDL_Window window, bool isTransparent)
        {
            _surfaces = surfaces;
            var graphics = surfaces.GetGraphics();
            try
            {
                _presenter = new VulkanPresenter(graphics, GetSource(window), isTransparent);
            }
            catch
            {
                DestroyView();
                throw;
            }
        }

        public override PresentResult Present(in WindowFrame frame, in WindowMetrics metrics)
        {
            if (_surfaces._isRestarted)
            {
                // After a loss, the best GPU can be another one. While it is not good enough, each frame fails.
                _surfaces.Graphics = _surfaces.CheckAdapter(_surfaces._graphics!);
                _surfaces._isRestarted = false;
            }

            return _presenter.Present(frame, metrics);
        }

        public override bool? IsTransparent => _presenter.IsTransparent;

        public override long FrameCount => _presenter.FrameCount;

        public override TimeSpan LastWait => _presenter.LastWait;

        public override bool TryReadShown(out long frame, out TimeSpan age)
        {
            var isRead = _presenter.TryReadShown(out frame, out _, out var timestamp);
            age = isRead ? Stopwatch.GetElapsedTime(timestamp) : default;
            return isRead;
        }

        public override bool IsUrgent
        {
            get => _presenter.Patience > TimeSpan.Zero;

            // Longer than one refresh, and too short for a person to notice.
            set => _presenter.Patience = value ? TimeSpan.FromMilliseconds(100) : TimeSpan.Zero;
        }

        public override IFrameMeter Meter => _presenter.Meter;

        public override void Invalidate() => _presenter.Invalidate();

        public override void Dispose()
        {
            try
            {
                _presenter.Dispose();
            }
            finally
            {
                DestroyView();
            }
        }

        private void DestroyView()
        {
            if (_metalView != default)
            {
                SDL_Metal_DestroyView(_metalView);
                _metalView = default;
            }
        }

        private static unsafe nint GetLayer(SDL_MetalView view) => (nint)SDL_Metal_GetLayer(view);

        private SwapchainSource GetSource(SDL_Window window)
        {
            if (OperatingSystem.IsMacOS())
            {
                _metalView = SDL_Metal_CreateView(window);
                return SwapchainSource.CreateMetalLayer(SdlException.Check(GetLayer(SdlException.Check(_metalView))));
            }

            return SDL_GetCurrentVideoDriver() switch
            {
                "windows" => SwapchainSource.CreateWin32(SdlWindow.GetPointer(window, SDL_PROP_WINDOW_WIN32_HWND_POINTER), SdlWindow.GetPointer(window, SDL_PROP_WINDOW_WIN32_INSTANCE_POINTER)),
                "x11" => SwapchainSource.CreateXlib(SdlWindow.GetPointer(window, SDL_PROP_WINDOW_X11_DISPLAY_POINTER), (nint)SDL_GetNumberProperty(SDL_GetWindowProperties(window), SDL_PROP_WINDOW_X11_WINDOW_NUMBER, 0)),
                "wayland" => SwapchainSource.CreateWayland(SdlWindow.GetPointer(window, SDL_PROP_WINDOW_WAYLAND_DISPLAY_POINTER), SdlWindow.GetPointer(window, SDL_PROP_WINDOW_WAYLAND_SURFACE_POINTER)),
                var driver => throw new PlatformNotSupportedException($"Vulkan cannot show frames in a window of the SDL video driver \"{driver}\". Use Desktop.Software."),
            };
        }
    }
}

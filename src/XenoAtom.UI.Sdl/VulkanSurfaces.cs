// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Graphics;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Vulkan;

namespace XenoAtom.UI.Sdl;

/// <summary>Draws the frames with the GPU.</summary>
/// <param name="acceptsCpu">Whether a driver that draws with the CPU, such as Lavapipe of Mesa, is good enough. It is slower than the renderer of <see cref="SoftwareSurfaces"/>.</param>
internal sealed class VulkanSurfaces(bool acceptsCpu) : WindowSurfaces
{
    private Task<VulkanGraphics>? _starting;
    private VulkanGraphics? _graphics;

    public override SDL.WindowFlags WindowFlags => SDL.GetCurrentVideoDriver() == "cocoa" ? SDL.WindowFlags.Metal : 0;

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
            if (!acceptsCpu && graphics.Device.Adapter is { Kind: GraphicsAdapterKind.Cpu, DeviceName: var name })
            {
                graphics.Dispose();
                throw new GraphicsException($"The only driver for Vulkan draws with the CPU: {name}.");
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

    public override WindowSurface Create(nint window, bool isTransparent) => new Surface(GetGraphics(), window, isTransparent);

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
            _graphics.Restarted += OnLost;
            Graphics = new GraphicsInfo(_graphics.Device.Adapter.DeviceName, IsCpu: false);
            return _graphics;
        }
        catch (GraphicsException exception)
        {
            var hint = OperatingSystem.IsMacOS() ? "macOS needs a driver for it, such as the one of the Vulkan SDK, whose setup-env.sh has to run in the same shell. " : "";
            throw new PlatformNotSupportedException($"Desktop.Vulkan has found no GPU with Vulkan 1.3. {hint}Desktop.Software draws without a GPU.", exception);
        }
    }

    private sealed class Surface : WindowSurface
    {
        private readonly VulkanPresenter _presenter;
        private nint _metalView;

        public Surface(VulkanGraphics graphics, nint window, bool isTransparent)
        {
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

        public override PresentResult Present(in WindowFrame frame, in WindowMetrics metrics) => _presenter.Present(frame, metrics);

        public override bool? IsTransparent => _presenter.IsTransparent;

        public override IFrameMeter Meter => _presenter.Meter;

        public override void Invalidate() => _presenter.Invalidate();

        public override void Dispose()
        {
            _presenter.Dispose();
            DestroyView();
        }

        private void DestroyView()
        {
            if (_metalView != 0)
            {
                SDL.MetalDestroyView(_metalView);
                _metalView = 0;
            }
        }

        private SwapchainSource GetSource(nint window)
        {
            if (OperatingSystem.IsMacOS())
            {
                _metalView = SDL.MetalCreateView(window);
                return SwapchainSource.CreateMetalLayer(SdlException.Check(SDL.MetalGetLayer(SdlException.Check(_metalView))));
            }

            var properties = SDL.GetWindowProperties(window);
            return SDL.GetCurrentVideoDriver() switch
            {
                "windows" => SwapchainSource.CreateWin32(GetPointer(SDL.Props.WindowWin32HWNDPointer), GetPointer(SDL.Props.WindowWin32InstancePointer)),
                "x11" => SwapchainSource.CreateXlib(GetPointer(SDL.Props.WindowX11DisplayPointer), (nint)SDL.GetNumberProperty(properties, SDL.Props.WindowX11WindowNumber, 0)),
                "wayland" => SwapchainSource.CreateWayland(GetPointer(SDL.Props.WindowWaylandDisplayPointer), GetPointer(SDL.Props.WindowWaylandSurfacePointer)),
                var driver => throw new PlatformNotSupportedException($"Vulkan cannot show frames in a window of the SDL video driver \"{driver}\". Use Desktop.Software."),
            };

            nint GetPointer(string name) => SdlException.Check(SDL.GetPointerProperty(properties, name, 0));
        }
    }
}

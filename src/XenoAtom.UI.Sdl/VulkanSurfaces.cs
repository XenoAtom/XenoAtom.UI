// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SDL3;
using XenoAtom.Graphics;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Vulkan;

namespace XenoAtom.UI.Sdl;

/// <summary>Draws the frames with the GPU.</summary>
internal sealed class VulkanSurfaces : WindowSurfaces
{
    private VulkanGraphics? _graphics;

    public override SDL.WindowFlags WindowFlags => OperatingSystem.IsMacOS() ? SDL.WindowFlags.Metal : 0;

    public override WindowSurface Create(nint window) => new Surface(_graphics ??= new VulkanGraphics(), window);

    public override void Dispose() => _graphics?.Dispose();

    private sealed class Surface : WindowSurface
    {
        private readonly VulkanPresenter _presenter;
        private nint _metalView;

        public Surface(VulkanGraphics graphics, nint window) => _presenter = new VulkanPresenter(graphics, GetSource(window));

        public override PresentResult Present(PictureRecorder frame, Color background, in WindowMetrics metrics) => _presenter.Present(frame, background, metrics);

        public override void Invalidate() => _presenter.Invalidate();

        public override void Dispose()
        {
            _presenter.Dispose();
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

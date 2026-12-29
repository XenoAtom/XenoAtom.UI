// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Graphics;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Vulkan;

/// <summary>Shows the frames of one window. It draws only the pixels that have changed, and does nothing for a frame that is the same as the last one.</summary>
/// <remarks>
/// It has no wait of its own: when frames come faster than the display shows them, <see cref="Present"/> returns when there is room for the next one.
/// </remarks>
public sealed class VulkanPresenter : IDisposable
{
    private readonly VulkanGraphics _graphics;
    private readonly SwapchainDescription _description;
    private readonly CommandBuffer _commands;
    private readonly RedrawHistory _history = new();
    private Swapchain? _swapchain;

    // Zero when the swapchain has to get a size again, also the same one.
    private Size32 _size;
    private bool _isSuboptimal;
    private bool _isDisposed;

    /// <summary>Initializes a new instance of the <see cref="VulkanPresenter"/> class.</summary>
    /// <param name="graphics">The GPU.</param>
    /// <param name="source">The window. It must live longer than this object.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public VulkanPresenter(VulkanGraphics graphics, SwapchainSource source)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(source);
        _graphics = graphics;

        // With a depth, the GPU skips what an opaque shape hides. With sRGB, transparent colors are mixed in linear light.
        _description = new SwapchainDescription(source, 0, 0, PixelFormat.R32_Float, syncToVerticalBlank: true) { ColorSrgb = true };
        _commands = graphics.Device.CreateCommandBuffer();
    }

    /// <summary>Shows a frame.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="metrics">How large the window is now, which can differ from <see cref="WindowFrame.Metrics"/>.</param>
    /// <returns>What has become of it.</returns>
    /// <exception cref="ArgumentNullException">The picture of <paramref name="frame"/> is <see langword="null"/>.</exception>
    /// <exception cref="GraphicsException">The GPU or its driver has failed.</exception>
    /// <exception cref="ObjectDisposedException">This object is disposed.</exception>
    public PresentResult Present(in WindowFrame frame, in WindowMetrics metrics)
    {
        ArgumentNullException.ThrowIfNull(frame.Picture);
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        if (!TryGetSwapchain(metrics.Pixels, out var swapchain))
        {
            return PresentResult.Hidden;
        }

        var size = new Size32((int)swapchain.Width, (int)swapchain.Height);
        var options = new RenderOptions { Background = frame.Background, Transform = Matrix3x2F64.CreateScale(metrics.Scale) };
        _history.Update(frame.Picture, options);
        if (!_history.HasChanges(size) && !frame.WantsShown)
        {
            return PresentResult.Shown;
        }

        var acquired = swapchain.Acquire();
        var status = acquired;
        if (acquired is SwapchainStatus.Success or SwapchainStatus.Suboptimal)
        {
            _commands.Begin();
            var result = _graphics.Renderer.Render(_commands, swapchain.Framebuffer, frame.Picture, options with { Area = _history.GetArea(size, swapchain.ImageAge) });
            _commands.End();
            _graphics.Device.Submit(_commands, swapchain);
            status = swapchain.Present();
            if (status is SwapchainStatus.Success or SwapchainStatus.Suboptimal)
            {
                _history.EndFrame(result);
            }
        }

        if (status == SwapchainStatus.SurfaceLost)
        {
            swapchain.Dispose();
            _swapchain = null;
            return PresentResult.Again;
        }

        // The frame is there, but new images can fit the window better. A driver can say so each time, so this is tried once and not without an end.
        var isShown = status is SwapchainStatus.Success or SwapchainStatus.Suboptimal;
        var wasSuboptimal = _isSuboptimal;
        _isSuboptimal = isShown && (acquired == SwapchainStatus.Suboptimal || status == SwapchainStatus.Suboptimal);
        if (isShown && (!_isSuboptimal || wasSuboptimal))
        {
            return PresentResult.Shown;
        }

        _size = default;
        return PresentResult.Again;
    }

    /// <summary>Makes the next frame a complete one, because the window has lost its pixels.</summary>
    public void Invalidate() => _history.Invalidate();

    /// <summary>Lets the window go.</summary>
    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            _swapchain?.Dispose();
            _commands.Dispose();
        }
    }

    private bool TryGetSwapchain(Size32 size, out Swapchain swapchain)
    {
        swapchain = _swapchain!;
        if (size.Width <= 0 || size.Height <= 0)
        {
            return false;
        }

        var (width, height) = ((uint)size.Width, (uint)size.Height);
        if (swapchain is null)
        {
            swapchain = _swapchain = _graphics.Device.CreateSwapchain(_description with { Width = width, Height = height });
            _history.Invalidate();
        }
        else if (size != _size || swapchain.State == SwapchainState.NeedsResize)
        {
            // The new images are empty, also when they have the same size.
            swapchain.Resize(width, height);
            _history.Invalidate();
        }

        _size = size;

        // Otherwise the window was minimized since the caller has asked for its size.
        return swapchain.State != SwapchainState.NeedsResize;
    }
}

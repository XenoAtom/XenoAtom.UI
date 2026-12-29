// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Vulkan;
using XenoAtom.Graphics;

namespace XenoAtom.UI.Vulkan;

/// <summary>A GPU, and what all windows share on it: glyphs, tiles and pipelines. One thread at a time can use it.</summary>
public sealed class VulkanGraphics : IDisposable
{
    private readonly GraphicsManager? _manager;
    private bool _isDisposed;

    /// <summary>Initializes a new instance of the <see cref="VulkanGraphics"/> class with the best GPU of the computer.</summary>
    /// <exception cref="GraphicsException">There is no Vulkan on this computer, or no GPU that is new enough.</exception>
    public VulkanGraphics()
    {
        _manager = GraphicsManager.Create();
        try
        {
            Device = _manager.GetBestAdapter().CreateDevice();
            Renderer = new VulkanRenderer(Device);
        }
        catch
        {
            Device?.Dispose();
            _manager.Dispose();
            throw;
        }
    }

    /// <summary>Initializes a new instance of the <see cref="VulkanGraphics"/> class with a device of somebody else.</summary>
    /// <param name="device">The device. It must live longer than this object, which does not dispose it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="device"/> is <see langword="null"/>.</exception>
    public VulkanGraphics(GraphicsDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);
        Device = device;
        Renderer = new VulkanRenderer(device);
    }

    /// <summary>Gets the device.</summary>
    public GraphicsDevice Device { get; }

    internal VulkanRenderer Renderer { get; }

    /// <summary>Frees the memory on the GPU. Dispose each <see cref="VulkanPresenter"/> before.</summary>
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        Renderer.Dispose();
        if (_manager is not null)
        {
            Device.Dispose();
            _manager.Dispose();
        }
    }
}

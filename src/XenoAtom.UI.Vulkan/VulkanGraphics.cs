// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Vulkan;
using XenoAtom.Graphics;

namespace XenoAtom.UI.Vulkan;

/// <summary>A GPU, and what all windows share on it: glyphs, tiles and pipelines. One thread at a time can use it.</summary>
/// <remarks>
/// A driver can stop working, for example after an update or when a GPU is removed. Then the device is lost with all that is on it. This object makes
/// a new one, and <see cref="Restarted"/> asks for the frames of all windows again. The application does not notice it.
/// </remarks>
public sealed class VulkanGraphics : IDisposable
{
    private readonly bool _ownsDevice;
    private readonly List<VulkanPresenter> _presenters = [];
    private GraphicsManager? _manager;
    private GraphicsDevice? _device;
    private VulkanRenderer? _renderer;

    private bool _isDisposed;

    /// <summary>Initializes a new instance of the <see cref="VulkanGraphics"/> class with the best GPU of the computer.</summary>
    /// <exception cref="GraphicsException">There is no Vulkan on this computer, or no GPU that is new enough.</exception>
    public VulkanGraphics()
    {
        _ownsDevice = true;
        Create();
    }

    /// <summary>Initializes a new instance of the <see cref="VulkanGraphics"/> class with a device of somebody else.</summary>
    /// <param name="device">
    /// The device. It must live longer than this object, which does not dispose it. When it is lost, <see cref="VulkanPresenter.Present"/> throws, and
    /// its owner makes a new device and new objects of these classes.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="device"/> is <see langword="null"/>.</exception>
    public VulkanGraphics(GraphicsDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);
        _device = device;
        _renderer = new VulkanRenderer(device);
    }

    /// <summary>
    /// Called when the device was lost and all windows need their last frame again, inside of <see cref="VulkanPresenter.Present"/>. Do not draw in it.
    /// </summary>
    public event Action? Restarted;

    /// <summary>Gets the device. After a loss it is another one.</summary>
    /// <exception cref="GraphicsException">The last device was lost, and there is no other one.</exception>
    /// <exception cref="ObjectDisposedException">This object is disposed.</exception>
    public GraphicsDevice Device
    {
        get
        {
            Create();
            return _device!;
        }
    }

    internal VulkanRenderer Renderer
    {
        get
        {
            Create();
            return _renderer!;
        }
    }

    /// <summary>Frees the memory on the GPU. Dispose each <see cref="VulkanPresenter"/> before.</summary>
    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            Release();
        }
    }

    internal void Add(VulkanPresenter presenter) => _presenters.Add(presenter);

    internal void Remove(VulkanPresenter presenter) => _presenters.Remove(presenter);

    /// <summary>The device is lost. The next use makes another one.</summary>
    /// <returns>Whether this is possible: the device is ours.</returns>
    internal bool Restart()
    {
        if (!_ownsDevice)
        {
            return false;
        }

        foreach (var presenter in _presenters)
        {
            try
            {
                presenter.Release();
            }
            catch (GraphicsException)
            {
                // The device is gone, and with it what is on it.
            }
        }

        Release();
        Restarted?.Invoke();
        return true;
    }

    private void Create()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        if (_renderer is not null)
        {
            return;
        }

        try
        {
            // The list of the GPUs can be another one than before.
            _manager = GraphicsManager.Create();
            _device = _manager.GetBestAdapter().CreateDevice();
            _renderer = new VulkanRenderer(_device);
        }
        catch
        {
            Release();
            throw;
        }
    }

    private void Release()
    {
        var (renderer, device, manager) = (_renderer, _device, _manager);
        _renderer = null;
        if (_ownsDevice)
        {
            (_device, _manager) = (null, null);
        }

        try
        {
            renderer?.Dispose();
        }
        finally
        {
            if (_ownsDevice)
            {
                try
                {
                    device?.Dispose();
                }
                finally
                {
                    manager?.Dispose();
                }
            }
        }
    }
}

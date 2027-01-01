// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Vulkan;
using XenoAtom.Graphics;
using XenoAtom.UI.Gpu;

namespace XenoAtom.UI.Vulkan;

/// <summary>A GPU, and what all windows share on it: glyphs, tiles and pipelines. One thread at a time can use it.</summary>
/// <remarks>
/// A driver can stop working, for example after an update or when a GPU is removed. Then the device is lost with all that is on it. This object makes
/// a new one, and <see cref="Restarted"/> asks for the frames of all windows again. The application does not notice it.
/// </remarks>
public sealed class VulkanGraphics : IDisposable
{
    // The default writes the messages of a debug layer, which is off, to the console. It would be in each native app.
    private static readonly GraphicsManagerOptions s_options = new(debug: false, static (_, _, _) => { }, DebugLogLevel.None, DebugLogKind.None);

    private readonly bool _ownsDevice;
    private readonly PipelineCache? _pipelineCache;
    private readonly List<VulkanPresenter> _presenters = [];
    private readonly List<VulkanSceneSurface> _scenes = [];
    private GraphicsManager? _manager;
    private GraphicsDevice? _device;
    private VulkanRenderer? _renderer;

    private bool _isDisposed;

    /// <summary>Initializes a new instance of the <see cref="VulkanGraphics"/> class with the best GPU of the computer.</summary>
    /// <exception cref="GraphicsException">There is no Vulkan on this computer, or no GPU that is new enough.</exception>
    public VulkanGraphics() : this(pipelineCachePath: null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="VulkanGraphics"/> class with the best GPU of the computer, and keeps in a file what the driver has
    /// compiled. The next run then starts faster.
    /// </summary>
    /// <param name="pipelineCachePath">
    /// The path of the file, in a folder that only the user can write: the driver trusts it. A file that is missing, damaged or made by another driver is
    /// ignored and written again, and an error of the disk is no error here. With <see langword="null"/> nothing is kept.
    /// </param>
    /// <exception cref="ArgumentException"><paramref name="pipelineCachePath"/> is empty, or no path.</exception>
    /// <exception cref="GraphicsException">There is no Vulkan on this computer, or no GPU that is new enough.</exception>
    public VulkanGraphics(string? pipelineCachePath)
    {
        _ownsDevice = true;
        _pipelineCache = pipelineCachePath is null ? null : new PipelineCache(Path.GetFullPath(pipelineCachePath));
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
    /// Initializes a new instance of the <see cref="VulkanGraphics"/> class with a device of somebody else, and keeps in a file what the driver has compiled
    /// for it. The next run then starts faster.
    /// </summary>
    /// <param name="pipelineCachePath">
    /// The path of the file, in a folder that only the user can write: the driver trusts it. Two applications do not share a file. One that is missing,
    /// damaged or made by another driver is ignored and written again, and an error of the disk is no error here.
    /// </param>
    /// <param name="createDevice">
    /// Creates the device. It is called once, before this constructor returns, with what the file has for
    /// <see cref="GraphicsDeviceOptions.PipelineCacheData"/>, or with nothing. The device must live longer than this object, which does not dispose it. When
    /// it is lost, <see cref="VulkanPresenter.Present"/> throws, and its owner makes a new device and new objects of these classes.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="pipelineCachePath"/> or <paramref name="createDevice"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="pipelineCachePath"/> is empty, or no path.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="createDevice"/> has returned <see langword="null"/>.</exception>
    public VulkanGraphics(string pipelineCachePath, Func<ReadOnlyMemory<byte>, GraphicsDevice> createDevice)
    {
        ArgumentNullException.ThrowIfNull(pipelineCachePath);
        ArgumentNullException.ThrowIfNull(createDevice);
        var cache = new PipelineCache(Path.GetFullPath(pipelineCachePath));
        var device = createDevice(cache.Load()) ?? throw new InvalidOperationException("The function that creates the device has returned null.");
        cache.OnCreated(device);
        (_pipelineCache, _device) = (cache, device);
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

    /// <summary>Gets the renderer, or <see langword="null"/> while there is none because the last device was lost.</summary>
    internal VulkanRenderer? CurrentRenderer => _renderer;

    /// <summary>Gets what measures the frames of all windows. It is made when somebody asks for the first time.</summary>
    internal GpuMeter Meter => field ??= new GpuMeter();

    internal VulkanRenderer Renderer
    {
        get
        {
            Create();
            return _renderer!;
        }
    }

    /// <summary>
    /// Compiles what the first frame of nearly each window needs, by drawing a small picture that nobody sees. Without this, the first frame does it.
    /// </summary>
    /// <remarks>Another thread can call this while the application starts, before anything else uses this object.</remarks>
    /// <exception cref="GraphicsException">The GPU or its driver has failed.</exception>
    /// <exception cref="ObjectDisposedException">This object is disposed.</exception>
    public void Prepare()
    {
        const uint size = 64;
        var device = Device;
        using var color = device.CreateTexture(TextureDescription.Texture2D(size, size, 1, 1, VulkanPresenter.ColorFormat, TextureUsage.RenderTarget));
        using var depth = device.CreateTexture(TextureDescription.Texture2D(size, size, 1, 1, VulkanPresenter.DepthFormat, TextureUsage.DepthStencil));
        using var framebuffer = device.CreateFramebuffer(new FramebufferDescription(depth, color));
        using var commands = device.CreateCommandBuffer();
        var picture = new PictureRecorder();
        var (rect, ink) = (new RoundedRectF64(RectF64.FromSize(8, 8, 40, 24), 6), Color.FromSrgb(0x80, 0x80, 0x80, 0x80));
        picture.FillRect(rect.Rect, ink);
        picture.FillRoundedRect(rect, ink);
        picture.StrokeRoundedRect(rect, new Stroke(1), ink);
        picture.DrawShadow(rect, new Shadow { Color = ink, Blur = 4 });
        commands.Begin();
        Renderer.Render(commands, framebuffer, picture, new RenderOptions { Background = Colors.White });
        commands.End();
        device.Submit(commands).Wait();
        _pipelineCache?.Save(device);
    }

    /// <summary>Releases the engines that draw with this device, and frees the memory on the GPU. Dispose each <see cref="VulkanPresenter"/> before.</summary>
    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            if (_device is not null)
            {
                _pipelineCache?.Save(_device);
            }

            ReleaseScenes();
            Release();
        }
    }

    internal void Add(VulkanPresenter presenter) => _presenters.Add(presenter);

    internal void Remove(VulkanPresenter presenter) => _presenters.Remove(presenter);

    internal void Add(VulkanSceneSurface scene) => _scenes.Add(scene);

    internal void Remove(VulkanSceneSurface scene) => _scenes.Remove(scene);

    // The engines free what they have while there is a device.
    private void ReleaseScenes()
    {
        for (var i = _scenes.Count - 1; i >= 0; i--)
        {
            _scenes[i].Release();
        }
    }

    /// <summary>The device is lost. The next use makes another one.</summary>
    /// <returns>Whether this is possible: the device is ours.</returns>
    internal bool Restart()
    {
        if (!_ownsDevice)
        {
            return false;
        }

        ReleaseScenes();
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
            _manager = GraphicsManager.Create(s_options);
            _device = _manager.GetBestAdapter().CreateDevice(new GraphicsDeviceOptions
            {
                PipelineCacheData = _pipelineCache?.Load() ?? default,

                // They tell when the display has shown a frame. Only MoltenVK needs the times: its wait does not follow the display.
                EnablePresentWait = true,
                EnablePresentTiming = OperatingSystem.IsMacOS(),
            });
            _pipelineCache?.OnCreated(_device);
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

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.Graphics;
using XenoAtom.UI.Gpu;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Vulkan;

/// <summary>Shows the frames of one window. It draws only the pixels that have changed, and does nothing for a frame that is the same as the last one.</summary>
/// <remarks>
/// When frames come faster than the display shows them and no image is free, <see cref="Present"/> answers <see cref="PresentResult.Later"/> at once. A window that waited
/// for an image would take no input meanwhile, and then show a frame that is old. <see cref="Patience"/> changes this.
/// </remarks>
public sealed class VulkanPresenter : IDisposable
{
    // Nearly each window system has these. When a surface has others, the first frame compiles its pipelines itself.
    internal const PixelFormat ColorFormat = PixelFormat.B8_G8_R8_A8_UNorm_SRgb;
    internal const PixelFormat DepthFormat = PixelFormat.R32_Float;

    private const int MaxWrongSizes = 20;
    private const int MaxLostSurfaces = 2;

    private readonly VulkanGraphics _graphics;
    private readonly Func<GraphicsDevice, Size32, Swapchain> _createSwapchain;
    private CommandBuffer? _commands;
    private readonly RedrawHistory _history = new();
    private Swapchain? _swapchain;

    // Zero when the swapchain has to get a size again, also the same one.
    private Size32 _size;
    private bool _isSuboptimal;

    // How often the window system has taken the surface since the last frame that was shown
    private int _lostSurfaces;

    // The device was lost, and this window has shown nothing on the new one yet.
    private bool _isRetry;

    // How often the images had another size than the window. A swapchain from outside knows its size itself.
    private readonly bool _ownsSize;
    private int _wrongSizes;
    private GpuMeter.WindowMeter? _meter;

    // The first frames of new images are not watched, because a wait has to end before the images can be replaced. While the user pulls the edge of a window, each frame has new ones.
    // A window with few frames, such as most popups, needs no thread for their times either.
    private const int MinFramesOfImages = 10;
    private int _framesOfImages;

    // A window that nobody sees can keep a frame for ever.
    private static readonly TimeSpan s_shownPatience = TimeSpan.FromMilliseconds(200);
    private readonly DisplayWatch _display;

    // The last frames, with their number in the swapchain. That one also counts what the window system has refused.
    private readonly (ulong PresentId, long Frame, long FrameId)[] _presents = new (ulong, long, long)[16];
    private bool _isDisposed;

    /// <summary>Gets what tells whether Vulkan still uses the window of a swapchain that is disposed. A test has other swapchains.</summary>
    internal Func<Swapchain, bool> IsWindowInUse { get; init; } = static swapchain => swapchain is SurfaceSwapchain { IsWindowInUse: true };

    /// <summary>Gets the number of the last frame in a swapchain, when a thread can wait until the display shows it.</summary>
    internal Func<Swapchain, ulong?> GetWaitable { get; init; } = static swapchain => swapchain is SurfaceSwapchain { CanWaitForPresent: true, LastPresentId: var id } ? id : null;

    /// <summary>Waits until the display shows a frame, for a limited time.</summary>
    internal Func<Swapchain, ulong, bool> WaitForShown { get; init; } = static (swapchain, id) => ((SurfaceSwapchain)swapchain).TryWaitForPresent(id, s_shownPatience);

    /// <summary>Initializes a new instance of the <see cref="VulkanPresenter"/> class.</summary>
    /// <param name="graphics">The GPU.</param>
    /// <param name="source">The window. It must live longer than this object.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public VulkanPresenter(VulkanGraphics graphics, SwapchainSource source) : this(graphics, source, isTransparent: false)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="VulkanPresenter"/> class, for a window through which what is behind it can be seen.</summary>
    /// <param name="graphics">The GPU.</param>
    /// <param name="source">The window. It must live longer than this object.</param>
    /// <param name="isTransparent">Whether a transparent part of a frame should show what is behind the window. See <see cref="IsTransparent"/>.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public VulkanPresenter(VulkanGraphics graphics, SwapchainSource source, bool isTransparent)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(source);
        _graphics = graphics;
        _display = new DisplayWatch((swapchain, id) => WaitForShown(swapchain, id));
        _ownsSize = true;

        // With a depth, the GPU skips what an opaque shape hides. With sRGB, transparent colors are mixed in linear light.
        _createSwapchain = (device, size) => device.CreateSwapchain(
            new SwapchainDescription(source, (uint)size.Width, (uint)size.Height, DepthFormat, syncToVerticalBlank: true)
            {
                // Window systems mix the stored numbers, so a color is multiplied by its alpha after the encoding. The GPU does it before with sRGB.
                ColorSrgb = !isTransparent,
                Alpha = isTransparent ? SwapchainAlpha.Premultiplied : SwapchainAlpha.Opaque,
                PreferBgraOrder = true,
            });
        graphics.Add(this);
    }

    /// <summary>Initializes a new instance of the <see cref="VulkanPresenter"/> class with a swapchain from outside, such as the one of a compositor.</summary>
    /// <param name="graphics">The GPU.</param>
    /// <param name="createSwapchain">
    /// Creates the swapchain for a size in pixels. This object disposes it. It is called for the first frame, and again when the swapchain or the device
    /// was lost.
    /// </param>
    /// <remarks>
    /// <see cref="Present"/> asks for an image without waiting, and answers <see cref="PresentResult.Later"/> when none is free. The platform then calls
    /// <see cref="IWindowSink.FrameDue"/> when there is one.
    /// </remarks>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public VulkanPresenter(VulkanGraphics graphics, Func<GraphicsDevice, Size32, Swapchain> createSwapchain)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(createSwapchain);
        _graphics = graphics;
        _display = new DisplayWatch((swapchain, id) => WaitForShown(swapchain, id));
        _createSwapchain = createSwapchain;
        graphics.Add(this);
    }

    /// <summary>
    /// Gets or sets how long <see cref="Present"/> waits for an image when none is free. It is zero, except where the system waits for a frame, such as while the user drags
    /// the edge of a window.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public TimeSpan Patience
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            field = value;
        }
    }

    /// <summary>Gets how many frames the window system has got. One that is the same as the last one is not given to it.</summary>
    public long FrameCount { get; private set; }

    /// <summary>Gets which pixels of the last frame can differ from the one that the window system got before it, for a compositor that draws only these again.</summary>
    /// <remarks>
    /// It is set before <see cref="Swapchain.Present"/>, so a swapchain from outside can read it there. All pixels can differ in the first frame, and in the first one of new images.
    /// What a frame has changed that the window system has refused is also in the next one.
    /// </remarks>
    public PixelArea LastChanges { get; private set; }

    /// <summary>
    /// Gets how long the driver took for the last frame that the window system got, without the time for drawing it. Some drivers wait for an image also when they should not:
    /// KosmicKrisp while it gives one, and MoltenVK while it takes the commands.
    /// </summary>
    public TimeSpan LastWait { get; private set; }

    /// <summary>Reads when the display has shown a frame, without waiting. Each frame comes once, in their order, and not each one comes.</summary>
    /// <param name="frame">The number of the frame: <see cref="FrameCount"/> directly after it was presented.</param>
    /// <param name="frameId">Its <see cref="WindowFrame.FrameId"/>, for <see cref="IWindowSink.FrameShown"/>.</param>
    /// <param name="timestamp">When it was shown, on the clock of <see cref="Stopwatch"/>. It can be a little late.</param>
    /// <returns>Whether there was one. With a driver that does not tell it, there is never one.</returns>
    /// <exception cref="ObjectDisposedException">This object is disposed.</exception>
    public bool TryReadShown(out long frame, out long frameId, out long timestamp)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        if (_display.TryRead(out frame, out frameId, out timestamp))
        {
            return true;
        }

        if (_swapchain is not SurfaceSwapchain { CanWaitForPresent: false, TimingStage: not PresentStage.None } swapchain)
        {
            return false;
        }

        Span<PresentTiming> timings = stackalloc PresentTiming[1];
        while (swapchain.ReadPresentTimings(timings) != 0)
        {
            var id = timings[0].PresentId;
            var present = _presents[id % (ulong)_presents.Length];
            if (present.Frame != 0 && present.PresentId == id)
            {
                (frame, frameId, timestamp) = (present.Frame, present.FrameId, timings[0].Timestamp);
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets whether what is behind the window is seen through a transparent part of a frame, or <see langword="null"/> before the first frame. A driver can
    /// say no to a window that asks for it.
    /// </summary>
    public bool? IsTransparent => _swapchain is SurfaceSwapchain { ActiveAlpha: { } alpha } ? alpha != SwapchainAlpha.Opaque : null;

    /// <summary>
    /// Gets what tells how much work the frames are, for <see cref="IPlatformWindow.Meter"/>. It costs nothing until it is on. The time of the GPU is known when this and its driver
    /// can measure it.
    /// </summary>
    public IFrameMeter Meter => _meter ??= new GpuMeter.WindowMeter(_graphics);

    /// <summary>Shows a frame.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="metrics">How large the window is now, which can differ from <see cref="WindowFrame.Metrics"/>.</param>
    /// <returns>What has become of it.</returns>
    /// <exception cref="ArgumentNullException">The picture of <paramref name="frame"/> is <see langword="null"/>.</exception>
    /// <exception cref="GraphicsException">The GPU or its driver has failed. When the device is lost, this happens only after a second try with a new one.</exception>
    /// <exception cref="ObjectDisposedException">This object is disposed.</exception>
    public PresentResult Present(in WindowFrame frame, in WindowMetrics metrics)
    {
        ArgumentNullException.ThrowIfNull(frame.Picture);
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        _meter?.Forget();
        try
        {
            var result = PresentOnDevice(frame, metrics);
            if (result == PresentResult.Shown)
            {
                (_isRetry, _lostSurfaces) = (false, 0);
            }

            return result;
        }
        catch (GraphicsDeviceLostException)
        {
            // When it is lost for a second time without a frame between, the driver does not come back. Another window does not count.
            var isRetry = _isRetry;
            _isRetry = !isRetry;
            if (!_graphics.Restart() || isRetry)
            {
                throw;
            }

            return PresentResult.Again;
        }
        catch
        {
            // An image can be acquired and a recording open. The next frame starts with new ones.
            Release();
            throw;
        }
    }

    private PresentResult PresentOnDevice(in WindowFrame frame, in WindowMetrics metrics)
    {
        if (!TryGetSwapchain(metrics.Pixels, out var swapchain))
        {
            return PresentResult.Hidden;
        }

        var size = new Size32((int)swapchain.Width, (int)swapchain.Height);
        var options = new RenderOptions { Background = frame.Background, Transform = Matrix3x2F64.CreateScale(metrics.Scale) };
        var drawsScenes = TakeScenes(frame.Scenes);
        if (!drawsScenes)
        {
            _history.Update(frame.Picture, options);
            if (!_history.HasChanges(size) && !frame.WantsShown)
            {
                return PresentResult.Shown;
            }
        }

        var acquireStart = Stopwatch.GetTimestamp();
        var acquired = swapchain.Acquire(Patience);
        var wait = Stopwatch.GetElapsedTime(acquireStart);
        if (acquired == SwapchainStatus.Timeout)
        {
            return PresentResult.Later;
        }

        var status = acquired;
        if (acquired is SwapchainStatus.Success or SwapchainStatus.Suboptimal)
        {
            // A swapchain from outside can give an image with another size.
            size = new Size32((int)swapchain.Width, (int)swapchain.Height);
            if (drawsScenes)
            {
                // The window is compared only now, with the images that are finished.
                DrawScenes(frame.Scenes);
                _history.Update(frame.Picture, options);
            }

            _commands ??= _graphics.Device.CreateCommandBuffer();
            _commands.Begin();
            var renderer = _graphics.Renderer;
            _meter?.Begin(renderer);
            LastChanges = _history.GetArea(size, age: 1);

            // The renderer has to draw what the history has compared, also when another thread gives an image slot something else meanwhile.
            var result = renderer.Render(_commands, swapchain.Framebuffer, frame.Picture, options with { Area = _history.GetArea(size, swapchain.ImageAge), History = _history });
            _commands.End();
            var start = Stopwatch.GetTimestamp();
            _graphics.Device.Submit(_commands, swapchain);
            _meter?.End(renderer, LastChanges, frame.FrameId);
            status = swapchain.Present();
            LastWait = wait + Stopwatch.GetElapsedTime(start);
            if (status is SwapchainStatus.Success or SwapchainStatus.Suboptimal)
            {
                _history.EndFrame(result);
                FrameCount++;
                Watch(swapchain, frame.FrameId);
            }
        }

        if (status == SwapchainStatus.SurfaceLost)
        {
            ReleaseWindow();
            if (++_lostSurfaces > MaxLostSurfaces)
            {
                throw new GraphicsException($"The surface of the window was lost {_lostSurfaces} times without a frame between.");
            }

            return PresentResult.Again;
        }

        // The frame is there, but new images can fit the window better. A driver can say so each time, so this is tried once and not without an end.
        var isShown = status is SwapchainStatus.Success or SwapchainStatus.Suboptimal;
        var wasSuboptimal = _isSuboptimal;
        _isSuboptimal = isShown && (acquired == SwapchainStatus.Suboptimal || status == SwapchainStatus.Suboptimal);
        if (isShown && (!_isSuboptimal || wasSuboptimal))
        {
            if (!_ownsSize || size == metrics.Pixels || _wrongSizes == MaxWrongSizes)
            {
                _wrongSizes = size == metrics.Pixels ? 0 : _wrongSizes;
                return PresentResult.Shown;
            }

            // The system has not changed the size of the window yet, as with X11. A driver whose images never have it must not be asked for ever.
            _wrongSizes++;
        }

        _size = default;
        return PresentResult.Again;
    }

    /// <summary>Takes the views of engines that this device can draw.</summary>
    /// <returns>Whether one of them needs a new image.</returns>
    private bool TakeScenes(ReadOnlySpan<SceneDrawing> scenes)
    {
        var hasWork = false;
        foreach (var scene in scenes)
        {
            if (scene.Surface is VulkanSceneSurface { Graphics: var graphics } other && !ReferenceEquals(graphics, _graphics))
            {
                // The view comes from a window with another device.
                other.Release();
            }

            if (scene.Surface is null && scene.FindEngine<IVulkanSceneEngine>() is { } engine)
            {
                scene.Use(engine.CreateSurface(_graphics, scene));
            }

            hasWork |= scene is { NeedsFrame: true, Surface: VulkanSceneSurface };
        }

        return hasWork;
    }

    private static void DrawScenes(ReadOnlySpan<SceneDrawing> scenes)
    {
        foreach (var scene in scenes)
        {
            if (scene is { NeedsFrame: true, Surface: VulkanSceneSurface surface })
            {
                surface.Draw();
            }
        }
    }

    /// <summary>Notes the number of the last frame in the swapchain, and lets the thread for the display note when it is shown.</summary>
    private void Watch(Swapchain swapchain, long frameId)
    {
        if (swapchain is SurfaceSwapchain { LastPresentId: var last })
        {
            _presents[last % (ulong)_presents.Length] = (last, FrameCount, frameId);
        }

        if (_framesOfImages < MinFramesOfImages)
        {
            _framesOfImages++;
        }
        else if (GetWaitable(swapchain) is { } id)
        {
            _display.Add(swapchain, id, FrameCount, frameId);
        }
    }

    /// <summary>Forgets the frames that the display has not shown yet, because their images go.</summary>
    private void ForgetImages()
    {
        _framesOfImages = 0;
        _display.Forget();
    }

    /// <summary>Makes the next frame a complete one, because the window has lost its pixels.</summary>
    public void Invalidate() => _history.Invalidate();

    /// <summary>Lets the window go. The platform can then destroy it.</summary>
    /// <remarks>
    /// After an error of the driver, Vulkan can use the window until the end of the device. Then the device of a <see cref="VulkanGraphics"/> that has made it itself ends here, and
    /// <see cref="VulkanGraphics.Restarted"/> asks for the frames of the other windows again. The owner of another device disposes it before the window.
    /// </remarks>
    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            _meter?.IsOn = false;
            _graphics.Remove(this);
            _display.Dispose();
            ReleaseWindow();
        }
    }

    /// <summary>Lets all go that is on the device, and the device too when the window would still be in use without this.</summary>
    private void ReleaseWindow()
    {
        var swapchain = _swapchain;
        Release();
        if (swapchain is not null && IsWindowInUse(swapchain))
        {
            _graphics.Restart();
        }
    }

    /// <summary>Lets all go that is on the device.</summary>
    internal void Release()
    {
        var (swapchain, commands) = (_swapchain, _commands);
        (_swapchain, _commands, _size, _isSuboptimal) = (null, null, default, false);
        ForgetImages();

        // Another swapchain begins to count anew.
        Array.Clear(_presents);
        _history.Invalidate();
        try
        {
            swapchain?.Dispose();
        }
        finally
        {
            commands?.Dispose();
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
            swapchain = _swapchain = _createSwapchain(_graphics.Device, size);
            _history.Invalidate();
        }
        else if (size != _size || swapchain.State == SwapchainState.NeedsResize)
        {
            // The new images are empty, also when they have the same size.
            ForgetImages();
            swapchain.Resize(width, height);
            _history.Invalidate();
        }

        _size = size;

        // Otherwise the window was minimized since the caller has asked for its size.
        return swapchain.State != SwapchainState.NeedsResize;
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>What an exception of a renderer means for the next frames.</summary>
internal enum SurfaceFailure
{
    /// <summary>It is no failure of the GPU or its driver, but an error of the program.</summary>
    None,

    /// <summary>One frame has failed, and the next one can work.</summary>
    Frame,

    /// <summary>The device is lost, and a second try with a new one has failed too.</summary>
    Lost,
}

/// <summary>What draws the frames of all windows.</summary>
internal abstract class WindowSurfaces : IDisposable
{
    private volatile GraphicsInfo? _graphics;

    /// <summary>Gets what draws the frames, or <see langword="null"/> while nobody knows it. Any thread can read it.</summary>
    public GraphicsInfo? Graphics
    {
        get => _graphics;
        protected set => _graphics = value;
    }

    /// <summary>Called once at the start, before the application runs. What takes long can begin on another thread here.</summary>
    /// <param name="cacheFolder">The folder for what can be made again, or <see langword="null"/>.</param>
    public virtual void Start(string? cacheFolder)
    {
    }

    /// <summary>Gets what SDL has to know when it creates a window.</summary>
    public abstract SDL_WindowFlags WindowFlags { get; }

    /// <summary>Called when all windows have lost their pixels, inside of the frame of one of them.</summary>
    public event Action? Lost;

    /// <summary>Called when the GPU could not draw a frame that a window already has, on any thread. All windows then need their last frame again.</summary>
    public event Action? FrameFailed;

    /// <summary>Creates what shows the frames of a window.</summary>
    /// <param name="window">The window of SDL.</param>
    /// <param name="isTransparent">Whether it was made to show what is behind it.</param>
    public abstract WindowSurface Create(SDL_Window window, bool isTransparent);

    /// <summary>Tells what an exception of this object or of one of its surfaces means.</summary>
    public virtual SurfaceFailure GetFailure(Exception exception) => SurfaceFailure.None;

    /// <summary>Called after all windows are closed.</summary>
    public abstract void Dispose();

    protected void OnLost() => Lost?.Invoke();

    protected void OnFrameFailed() => FrameFailed?.Invoke();
}

/// <summary>Shows the frames of one window.</summary>
internal abstract class WindowSurface : IDisposable
{
    public abstract PresentResult Present(in WindowFrame frame, in WindowMetrics metrics);

    /// <summary>Gets how many frames the window system has got. One that looks the same as the last one is not given to it.</summary>
    public abstract long FrameCount { get; }

    /// <summary>Gets how long the last frame that the window system got has waited there for an image. Drawing it is no wait.</summary>
    public abstract TimeSpan LastWait { get; }

    /// <summary>Reads when the display has shown a frame, without waiting. Each one comes once, in their order.</summary>
    /// <param name="frame">Its number: <see cref="FrameCount"/> directly after it was presented.</param>
    /// <param name="age">How long ago it was.</param>
    /// <returns>Whether there was one. Most surfaces do not know it.</returns>
    public abstract bool TryReadShown(out long frame, out TimeSpan age);

    /// <summary>Gets or sets whether a frame waits a moment for an image when none is free. The system waits for such a frame.</summary>
    public virtual bool IsUrgent { get; set; }

    /// <summary>Gets how many frames the window system has got that the display has not shown yet, or <see langword="null"/> when the driver does not tell about each frame.</summary>
    public virtual int? WaitingFrames => null;

    /// <summary>Gets or sets what is called when an image is free after <see cref="PresentResult.Later"/>. It is called on any thread. A surface that does not know it never calls it.</summary>
    public virtual Action? ImageReady { get; set; }

    /// <summary>Gets whether <see cref="Rest"/> would give something back.</summary>
    public virtual bool CanRest => false;

    /// <summary>The window needs no frame for some time, or nobody sees it. The surface gives back what only the next frame needs.</summary>
    public virtual void Rest()
    {
    }

    /// <summary>Gets whether what is behind the window is seen, or <see langword="null"/> while nobody knows it.</summary>
    public abstract bool? IsTransparent { get; }

    /// <summary>Gets what tells how much work the frames are.</summary>
    public abstract IFrameMeter Meter { get; }

    /// <summary>The window has lost its pixels.</summary>
    public abstract void Invalidate();

    public abstract void Dispose();
}

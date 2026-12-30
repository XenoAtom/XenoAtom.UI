// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SDL3;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>What draws the frames of all windows.</summary>
internal abstract class WindowSurfaces : IDisposable
{
    /// <summary>Called once at the start, before the application runs. What takes long can begin on another thread here.</summary>
    /// <param name="cacheFolder">The folder for what can be made again, or <see langword="null"/>.</param>
    public virtual void Start(string? cacheFolder)
    {
    }

    /// <summary>Gets what SDL has to know when it creates a window.</summary>
    public abstract SDL.WindowFlags WindowFlags { get; }

    /// <summary>Called when all windows have lost their pixels, inside of the frame of one of them.</summary>
    public event Action? Lost;

    public abstract WindowSurface Create(nint window);

    /// <summary>Called after all windows are closed.</summary>
    public abstract void Dispose();

    protected void OnLost() => Lost?.Invoke();
}

/// <summary>Shows the frames of one window.</summary>
internal abstract class WindowSurface : IDisposable
{
    public abstract PresentResult Present(in WindowFrame frame, in WindowMetrics metrics);

    /// <summary>The window has lost its pixels.</summary>
    public abstract void Invalidate();

    public abstract void Dispose();
}

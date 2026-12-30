// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl;

/// <summary>
/// The color that the system shows where a window has no picture yet. The user pulls an edge, and the window is larger at once, but its next picture comes a
/// moment later. The picture before stays in the upper left corner meanwhile, and the new strip beside it has this color, which is black without this class.
/// With Wayland nothing is needed: there a window is as large as its picture.
/// </summary>
internal abstract class WindowBackground : IDisposable
{
    /// <summary>Takes over the background of a window that is not transparent.</summary>
    /// <param name="window">The window of SDL.</param>
    /// <returns>The background, or <see langword="null"/> when the window system needs none.</returns>
    public static WindowBackground? Create(SDL_Window window) => SDL_GetCurrentVideoDriver() switch
    {
        "windows" when OperatingSystem.IsWindows() => new WindowsBackground(window),
        "cocoa" when OperatingSystem.IsMacOS() => new MacBackground(window),
        "x11" when OperatingSystem.IsLinux() => new X11Background(window),
        _ => null,
    };

    /// <summary>Changes the color. Nothing is painted with it now.</summary>
    public abstract void SetColor(ColorRgba8 color);

    /// <summary>The window has got a picture, perhaps with new images.</summary>
    public virtual void OnPresented()
    {
    }

    /// <summary>Waits until the screen has the picture that the window has got for a new size. The user pulls an edge, and the next size comes after that.</summary>
    public virtual void WaitForScreen()
    {
    }

    public virtual void Dispose()
    {
    }
}

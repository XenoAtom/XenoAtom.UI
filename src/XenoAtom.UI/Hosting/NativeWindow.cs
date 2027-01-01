// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>A window as the system knows it, for a library that needs its handle, such as one for the GPU or for screen readers.</summary>
/// <param name="Kind">The window system.</param>
/// <param name="Handle">The handle, which <paramref name="Kind"/> explains.</param>
public readonly record struct NativeWindow(NativeWindowKind Kind, nint Handle);

/// <summary>What the <see cref="NativeWindow.Handle"/> of a <see cref="NativeWindow"/> is.</summary>
public enum NativeWindowKind
{
    /// <summary>Another one. The handle says nothing.</summary>
    Other,

    /// <summary>Windows. The handle is the <c>HWND</c>.</summary>
    Windows,

    /// <summary>macOS. The handle is a pointer to the <c>NSWindow</c>.</summary>
    MacOS,

    /// <summary>X11. The handle is the number of the window.</summary>
    X11,

    /// <summary>Wayland. The handle is a pointer to the <c>wl_surface</c>.</summary>
    Wayland,

    /// <summary>macOS. The handle is a pointer to an <c>NSView</c>, such as the parent of an embedded window.</summary>
    MacOSView,
}

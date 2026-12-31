// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Sdl;

/// <summary>What the X server knows of a window.</summary>
internal static unsafe partial class X11Window
{
    private const int IsUnmapped = 0;

    /// <summary>Gets the connection and the number of a window.</summary>
    public static (nint Display, nuint Window) Find(SDL_Window window)
        => (SdlWindow.FindPointer(window, SDL_PROP_WINDOW_X11_DISPLAY_POINTER), (nuint)SDL_GetNumberProperty(SDL_GetWindowProperties(window), SDL_PROP_WINDOW_X11_WINDOW_NUMBER, 0));

    /// <summary>Asks the server for what it knows of a window.</summary>
    public static bool TryGetAttributes(SDL_Window window, out WindowAttributes attributes)
    {
        attributes = default;
        var (display, id) = Find(window);
        fixed (WindowAttributes* result = &attributes)
        {
            return display != 0 && XGetWindowAttributes(display, id, result) != 0;
        }
    }

    /// <summary>Gets whether a window is on the screen, also below others. A window manager takes it away to minimize it.</summary>
    public static bool IsMapped(SDL_Window window) => TryGetAttributes(window, out var attributes) && attributes.MapState != IsUnmapped;

    // Visual
    [StructLayout(LayoutKind.Sequential)]
    public struct VisualType
    {
        public nint Data;
        public nuint Id;
        public int Class;
        public nuint RedMask;
        public nuint GreenMask;
        public nuint BlueMask;
        public int BitsPerColor;
        public int ColormapSize;
    }

    // XWindowAttributes
    [StructLayout(LayoutKind.Sequential)]
    public struct WindowAttributes
    {
        public int X;
        public int Y;
        public int Width;
        public int Height;
        public int Border;
        public int Depth;
        public VisualType* Visual;
        public nuint Root;
        public int Class;
        public int BitGravity;
        public int WindowGravity;
        public int BackingStore;
        public nuint BackingPlanes;
        public nuint BackingPixel;
        public int SavesUnder;
        public nuint Colormap;
        public int IsColormapInstalled;
        public int MapState;
        public nint AllEvents;
        public nint OwnEvents;
        public nint BlockedEvents;
        public int OverridesRedirect;
        public nint Screen;
    }

    [LibraryImport("libX11.so.6")]
    private static partial int XGetWindowAttributes(nint display, nuint window, WindowAttributes* result);
}

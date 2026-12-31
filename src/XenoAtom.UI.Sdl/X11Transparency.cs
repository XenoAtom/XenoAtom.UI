// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Runtime.InteropServices;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// What a transparent window needs on an X server: a compositor, or what is transparent is black, and a visual with an alpha. SDL 3.4 looks for such a
/// visual only when a window uses OpenGL.
/// </summary>
internal static partial class X11Transparency
{
    private const int TrueColor = 4;

    /// <summary>Finds the visual for a window beside another one.</summary>
    /// <returns>The number of the visual as SDL wants it in a hint, or <see langword="null"/> when a window cannot be transparent.</returns>
    public static unsafe string? FindVisual(SDL_Window window)
    {
        var properties = SDL_GetWindowProperties(window);
        var display = SdlWindow.FindPointer(window, SDL_PROP_WINDOW_X11_DISPLAY_POINTER);
        var screen = (int)SDL_GetNumberProperty(properties, SDL_PROP_WINDOW_X11_SCREEN_NUMBER, 0);
        if (display == 0)
        {
            return null;
        }

        VisualInfo visual;
        return HasCompositor(display, screen) && XMatchVisualInfo(display, screen, 32, TrueColor, &visual) != 0
            ? string.Create(CultureInfo.InvariantCulture, $"{visual.Id}")
            : null;
    }

    /// <summary>Gets whether a compositor draws the windows. There can be no window yet that has a connection.</summary>
    public static bool HasCompositor()
    {
        var display = XOpenDisplay(0);
        if (display == 0)
        {
            return false;
        }

        var hasCompositor = HasCompositor(display, XDefaultScreen(display));
        XCloseDisplay(display);
        return hasCompositor;
    }

    // The compositor of a screen owns this selection.
    private static bool HasCompositor(nint display, int screen) => XGetSelectionOwner(display, XInternAtom(display, string.Create(CultureInfo.InvariantCulture, $"_NET_WM_CM_S{screen}"), 0)) != 0;

    /// <summary>Gets whether a window has an alpha. SDL tells the same format for a window with it and without it.</summary>
    public static unsafe bool HasAlpha(SDL_Window window)
    {
        var properties = SDL_GetWindowProperties(window);
        var display = SdlWindow.FindPointer(window, SDL_PROP_WINDOW_X11_DISPLAY_POINTER);
        var id = (nuint)SDL_GetNumberProperty(properties, SDL_PROP_WINDOW_X11_WINDOW_NUMBER, 0);
        nuint root;
        int x, y;
        uint width, height, border, depth;
        return display != 0 && XGetGeometry(display, id, &root, &x, &y, &width, &height, &border, &depth) != 0 && depth == 32;
    }

    // XVisualInfo
    [StructLayout(LayoutKind.Sequential)]
    private struct VisualInfo
    {
        public nint Visual;
        public nuint Id;
        public int Screen;
        public int Depth;
        public int Class;
        public nuint RedMask;
        public nuint GreenMask;
        public nuint BlueMask;
        public int ColormapSize;
        public int BitsPerColor;
    }

    [LibraryImport("libX11.so.6", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nuint XInternAtom(nint display, string name, int onlyIfExists);

    [LibraryImport("libX11.so.6")]
    private static partial nint XOpenDisplay(nint name);

    [LibraryImport("libX11.so.6")]
    private static partial int XCloseDisplay(nint display);

    [LibraryImport("libX11.so.6")]
    private static partial int XDefaultScreen(nint display);

    [LibraryImport("libX11.so.6")]
    private static partial nuint XGetSelectionOwner(nint display, nuint selection);

    [LibraryImport("libX11.so.6")]
    private static unsafe partial int XGetGeometry(nint display, nuint window, nuint* root, int* x, int* y, uint* width, uint* height, uint* border, uint* depth);

    [LibraryImport("libX11.so.6")]
    private static unsafe partial int XMatchVisualInfo(nint display, int screen, int depth, int @class, VisualInfo* result);
}

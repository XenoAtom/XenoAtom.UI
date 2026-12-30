// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace XenoAtom.UI.Sdl;

/// <summary>Finds the window that lies on top at a place of the screen. SDL cannot tell it, and without it a drop would go through a window of another application.</summary>
internal static partial class WindowsOnTop
{
    /// <summary>Finds the window of the application on top.</summary>
    /// <param name="windows">All windows of the application.</param>
    /// <param name="from">A window, in whose coordinates the place is.</param>
    /// <param name="x">The place in the coordinates of SDL.</param>
    /// <param name="y">The same from above.</param>
    /// <returns>The window, or <see langword="null"/> when there is none or one of another application is over it.</returns>
    public static SdlWindow? Find(List<SdlWindow> windows, SDL_Window from, double x, double y)
        => OperatingSystem.IsMacOS() ? FindWindow(windows, FindOnMac(from, x, y))
            : OperatingSystem.IsWindows() ? FindWindow(windows, FindOnWindows(from, x, y))
            : FindOnX11(windows, from, x, y);

    private static SdlWindow? FindWindow(List<SdlWindow> windows, nint number)
    {
        foreach (var window in windows)
        {
            if (number != 0 && GetNumber(window.NativeWindow) == number)
            {
                return window;
            }
        }

        return null;
    }

    /// <summary>Gets what the system calls a window.</summary>
    private static nint GetNumber(SDL_Window window)
        => OperatingSystem.IsMacOS() ? Send(SdlWindow.FindPointer(window, SDL_PROP_WINDOW_COCOA_WINDOW_POINTER), sel_registerName("windowNumber"))
            : OperatingSystem.IsWindows() ? SdlWindow.FindPointer(window, SDL_PROP_WINDOW_WIN32_HWND_POINTER)
            : (nint)SDL_GetNumberProperty(SDL_GetWindowProperties(window), SDL_PROP_WINDOW_X11_WINDOW_NUMBER, 0);

    [SupportedOSPlatform("macos")]
    private static nint FindOnMac(SDL_Window from, double x, double y)
    {
        // Both count points. The screen of macOS begins at its lower left corner, and a window too.
        var native = SdlWindow.FindPointer(from, SDL_PROP_WINDOW_COCOA_WINDOW_POINTER);
        SDL_GetWindowSize(from, out _, out var height);
        var place = SendPoint(native, sel_registerName("convertPointToScreen:"), new Point(x, height - y));
        return SendPlace(objc_getClass("NSWindow"), sel_registerName("windowNumberAtPoint:belowWindowWithWindowNumber:"), place, 0);
    }

    [SupportedOSPlatform("windows")]
    private static nint FindOnWindows(SDL_Window from, double x, double y)
    {
        const uint root = 2;
        var place = new PixelPoint((int)Math.Floor(x), (int)Math.Floor(y));
        return ClientToScreen(SdlWindow.FindPointer(from, SDL_PROP_WINDOW_WIN32_HWND_POINTER), ref place) != 0 ? GetAncestor(WindowFromPoint(place), root) : 0;
    }

    private static unsafe SdlWindow? FindOnX11(List<SdlWindow> windows, SDL_Window from, double x, double y)
    {
        var display = SdlWindow.FindPointer(from, SDL_PROP_WINDOW_X11_DISPLAY_POINTER);
        if (display == 0)
        {
            return null;
        }

        // The window manager puts a window into another one with the title. So the way goes down from the screen, and the first window of the application on it is the one.
        var root = XDefaultRootWindow(display);
        int rootX, rootY;
        nuint child;
        if (XTranslateCoordinates(display, (nuint)GetNumber(from), root, (int)Math.Floor(x), (int)Math.Floor(y), &rootX, &rootY, &child) == 0)
        {
            return null;
        }

        const int maxDepth = 16;
        for (var i = 0; i < maxDepth && child != 0; i++)
        {
            if (FindWindow(windows, (nint)child) is { } found)
            {
                return found;
            }

            int placeX, placeY;
            var last = child;
            if (XTranslateCoordinates(display, root, last, rootX, rootY, &placeX, &placeY, &child) == 0)
            {
                return null;
            }
        }

        return null;
    }

    private readonly record struct Point(double X, double Y);

    private readonly record struct PixelPoint(int X, int Y);

    [LibraryImport("/usr/lib/libobjc.A.dylib", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport("/usr/lib/libobjc.A.dylib", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_getClass(string name);

    [LibraryImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static partial nint Send(nint target, nint selector);

    [LibraryImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static partial Point SendPoint(nint target, nint selector, Point value);

    [LibraryImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static partial nint SendPlace(nint target, nint selector, Point value, nint below);

    [LibraryImport("user32.dll")]
    private static partial int ClientToScreen(nint window, ref PixelPoint place);

    [LibraryImport("user32.dll")]
    private static partial nint WindowFromPoint(PixelPoint place);

    [LibraryImport("user32.dll")]
    private static partial nint GetAncestor(nint window, uint which);

    [LibraryImport("libX11.so.6")]
    private static partial nuint XDefaultRootWindow(nint display);

    [LibraryImport("libX11.so.6")]
    private static unsafe partial int XTranslateCoordinates(nint display, nuint from, nuint to, int x, int y, int* toX, int* toY, nuint* child);
}

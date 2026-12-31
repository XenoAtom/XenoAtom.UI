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
    /// <param name="held">A window in the hand of the user, which is over all others, or <see langword="null"/>. The one below it is wanted.</param>
    /// <returns>The window, or <see langword="null"/> when there is none or one of another application is over it.</returns>
    public static SdlWindow? Find(List<SdlWindow> windows, SDL_Window from, double x, double y, SdlWindow? held)
        => OperatingSystem.IsMacOS() ? FindWindow(windows, FindOnMac(from, x, y, held))
            : OperatingSystem.IsWindows() ? FindWindow(windows, FindOnWindows(from, x, y, held))
            : FindOnX11(windows, from, x, y, held);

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
    private static nint FindOnMac(SDL_Window from, double x, double y, SdlWindow? held)
    {
        // Both count points. The screen of macOS begins at its lower left corner, and a window too.
        var native = SdlWindow.FindPointer(from, SDL_PROP_WINDOW_COCOA_WINDOW_POINTER);
        SDL_GetWindowSize(from, out _, out var height);
        var place = SendPoint(native, sel_registerName("convertPointToScreen:"), new Point(x, height - y));
        return SendPlace(objc_getClass("NSWindow"), sel_registerName("windowNumberAtPoint:belowWindowWithWindowNumber:"), place, held is null ? 0 : GetNumber(held.NativeWindow));
    }

    [SupportedOSPlatform("windows")]
    private static nint FindOnWindows(SDL_Window from, double x, double y, SdlWindow? held)
    {
        const uint root = 2;
        var place = new PixelPoint((int)Math.Floor(x), (int)Math.Floor(y));
        if (ClientToScreen(SdlWindow.FindPointer(from, SDL_PROP_WINDOW_WIN32_HWND_POINTER), ref place) == 0)
        {
            return 0;
        }

        return held is null ? GetAncestor(WindowFromPoint(place), root) : FindBelowOnWindows(GetNumber(held.NativeWindow), place);
    }

    [SupportedOSPlatform("windows")]
    private static unsafe nint FindBelowOnWindows(nint window, PixelPoint place)
    {
        const uint next = 2, cloaked = 14;
        const int extendedStyle = -20, passesThrough = 0x20;
        while ((window = GetWindow(window, next)) != 0)
        {
            // Windows keeps the windows of apps that sleep, and those of other desktops. They count as visible, and nobody sees them.
            int isCloaked = 0;
            if (IsWindowVisible(window) != 0 && GetWindowRect(window, out var rect) != 0 && place.X >= rect.Left && place.X < rect.Right && place.Y >= rect.Top && place.Y < rect.Bottom
                && (GetWindowLongW(window, extendedStyle) & passesThrough) == 0 && (DwmGetWindowAttribute(window, cloaked, &isCloaked, sizeof(int)) != 0 || isCloaked == 0))
            {
                return window;
            }
        }

        return 0;
    }

    private static unsafe SdlWindow? FindOnX11(List<SdlWindow> windows, SDL_Window from, double x, double y, SdlWindow? held)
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

        if (held is not null)
        {
            X11Errors.IsLooking = true;
            child = X11Stack.FindBelow(display, root, (nuint)GetNumber(held.NativeWindow), rootX, rootY);
            X11Errors.IsLooking = false;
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

    private readonly record struct PixelRect(int Left, int Top, int Right, int Bottom);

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
    private static partial nint GetWindow(nint window, uint which);

    [LibraryImport("user32.dll")]
    private static partial int IsWindowVisible(nint window);

    [LibraryImport("user32.dll")]
    private static partial int GetWindowRect(nint window, out PixelRect rect);

    [LibraryImport("user32.dll")]
    private static partial int GetWindowLongW(nint window, int index);

    [LibraryImport("dwmapi.dll")]
    private static unsafe partial int DwmGetWindowAttribute(nint window, uint attribute, void* value, int size);

    [LibraryImport("user32.dll")]
    private static partial nint GetAncestor(nint window, uint which);

    [LibraryImport("libX11.so.6")]
    private static partial nuint XDefaultRootWindow(nint display);

    [LibraryImport("libX11.so.6")]
    private static unsafe partial int XTranslateCoordinates(nint display, nuint from, nuint to, int x, int y, int* toX, int* toY, nuint* child);
}

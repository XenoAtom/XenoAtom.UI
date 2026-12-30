// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// Keeps the pointer of an X server for one window while a button is down. The server does this itself for each press, but not for the one that activates a window: the window manager gets it first, and
/// gives it on. Then the moves outside of the window and the release there would come to nobody.
/// </summary>
internal static unsafe partial class X11Pointer
{
    private const int GrabModeAsync = 1;

    // XI_ButtonPress is 4, XI_ButtonRelease 5 and XI_Motion 6. SDL listens to these events and not to the older ones.
    private const byte Events = (1 << 4) | (1 << 5) | (1 << 6);

    private static readonly bool s_isThere = NativeLibrary.TryLoad("libXi.so.6", out _);

    /// <summary>Asks for the pointer.</summary>
    /// <returns>Whether the window has it. The window manager can still need it for a moment.</returns>
    public static bool TryKeep(SDL_Window window)
    {
        if (!Find(window, out var display, out var id, out var device))
        {
            return false;
        }

        var events = Events;
        var mask = new EventMask { Device = device, Length = 1, Mask = &events };
        return XIGrabDevice(display, device, id, 0, 0, GrabModeAsync, GrabModeAsync, 0, &mask) == 0;
    }

    /// <summary>Gives it back.</summary>
    public static void Release(SDL_Window window)
    {
        if (Find(window, out var display, out _, out var device))
        {
            XIUngrabDevice(display, device, 0);

            // Until the server hears of it, no other program gets the pointer.
            XFlush(display);
        }
    }

    private static bool Find(SDL_Window window, out nint display, out nuint id, out int device)
    {
        display = SdlWindow.FindPointer(window, SDL_PROP_WINDOW_X11_DISPLAY_POINTER);
        id = (nuint)SDL_GetNumberProperty(SDL_GetWindowProperties(window), SDL_PROP_WINDOW_X11_WINDOW_NUMBER, 0);
        device = 0;
        return s_isThere && display != 0 && XIGetClientPointer(display, id, out device) != 0;
    }

    // XIEventMask
    [StructLayout(LayoutKind.Sequential)]
    private struct EventMask
    {
        public int Device;
        public int Length;
        public byte* Mask;
    }

    [LibraryImport("libXi.so.6")]
    private static partial int XIGetClientPointer(nint display, nuint window, out int device);

    [LibraryImport("libXi.so.6")]
    private static partial int XIGrabDevice(nint display, int device, nuint window, nuint time, nuint cursor, int mode, int pairedMode, int hasOwnerEvents, EventMask* mask);

    [LibraryImport("libXi.so.6")]
    private static partial int XIUngrabDevice(nint display, int device, nuint time);

    [LibraryImport("libX11.so.6")]
    private static partial int XFlush(nint display);
}

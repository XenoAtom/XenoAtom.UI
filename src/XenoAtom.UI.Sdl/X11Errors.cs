// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace XenoAtom.UI.Sdl;

/// <summary>Keeps the program alive when an event goes to a window of X11 that is gone.</summary>
/// <remarks>
/// SDL wakes its thread with an event to its newest window, often a popup, and sends it over a connection of its own. The X server can read the end of that window
/// first. It then answers with an error, for which Xlib ends the program. Nothing is lost, because the thread is awake when it closes a window.
/// SDL 3.4.22 still does this.
/// </remarks>
internal static unsafe partial class X11Errors
{
    private const byte BadWindow = 3;
    private const byte BadDrawable = 9;
    private const byte SendEvent = 25;

    [ThreadStatic]
    private static bool t_isLooking;

    private static readonly Lock s_lock = new();
    private static delegate* unmanaged[Cdecl]<nint, ErrorEvent*, int> s_next;

    /// <summary>Ignores this error from now on. All others go to the handler that was there before.</summary>
    public static void IgnoreEventsToDeadWindows()
    {
        lock (s_lock)
        {
            if (s_next is null)
            {
                s_next = XSetErrorHandler(&Handle);
            }
        }
    }

    /// <summary>Gets or sets whether this thread goes through the windows of all programs now. One of them can close at any time, and then there is no answer instead of an error.</summary>
    public static bool IsLooking
    {
        get => t_isLooking;
        set
        {
            IgnoreEventsToDeadWindows();
            t_isLooking = value;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Handle(nint display, ErrorEvent* error)
        => error->Code == BadWindow && error->Request == SendEvent || (t_isLooking && error->Code is BadWindow or BadDrawable) || s_next is null ? 0 : s_next(display, error);

    [LibraryImport("libX11.so.6")]
    private static partial delegate* unmanaged[Cdecl]<nint, ErrorEvent*, int> XSetErrorHandler(delegate* unmanaged[Cdecl]<nint, ErrorEvent*, int> handler);

    /// <summary>The start of <c>XErrorEvent</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct ErrorEvent
    {
        public int Type;
        public nint Display;
        public CULong Resource;
        public CULong Serial;
        public byte Code;
        public byte Request;
    }
}

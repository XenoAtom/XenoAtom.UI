// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// Hears each press of the left button before AppKit does something with it. When the pointer comes over a title, SDL lets the user move the window there. AppKit then keeps the press
/// for itself, and SDL does not hear of it.
/// </summary>
internal static unsafe partial class MacPresses
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";

    // The windows by their pointer of AppKit. Only the window thread uses them.
    private static readonly Dictionary<nint, SdlWindow> s_windows = [];
    private static delegate* unmanaged<nint, nint, nint, void> s_sendEvent;

    /// <summary>Tells a window its presses from now on, until <see cref="Remove"/>.</summary>
    public static void Add(nint window, SdlWindow target)
    {
        if (window == 0)
        {
            return;
        }

        if (s_sendEvent is null)
        {
            // SDL has a class for its windows, and a method of its own in it. So no other window changes.
            var method = class_getInstanceMethod(object_getClass(window), sel_registerName("sendEvent:"));
            s_sendEvent = (delegate* unmanaged<nint, nint, nint, void>)method_getImplementation(method);
            method_setImplementation(method, (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnEvent);
        }

        s_windows[window] = target;
    }

    public static void Remove(SdlWindow target)
    {
        foreach (var (window, other) in s_windows)
        {
            if (ReferenceEquals(other, target))
            {
                s_windows.Remove(window);
                return;
            }
        }
    }

    [UnmanagedCallersOnly]
    private static void OnEvent(nint window, nint selector, nint e)
    {
        const nuint LeftMouseDown = 1;
        if (Get(e, sel_registerName("type")) == LeftMouseDown && s_windows.TryGetValue(window, out var target))
        {
            var place = GetPoint(e, sel_registerName("locationInWindow"));
            target.TellMacPress(place.X, place.Y, (int)Get(e, sel_registerName("clickCount")));
        }

        s_sendEvent(window, selector, e);
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct CGPoint(double X, double Y);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport(ObjC)]
    private static partial nint object_getClass(nint target);

    [LibraryImport(ObjC)]
    private static partial nint class_getInstanceMethod(nint type, nint selector);

    [LibraryImport(ObjC)]
    private static partial nint method_getImplementation(nint method);

    [LibraryImport(ObjC)]
    private static partial nint method_setImplementation(nint method, nint implementation);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nuint Get(nint target, nint selector);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial CGPoint GetPoint(nint target, nint selector);
}

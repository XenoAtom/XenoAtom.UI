// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Sdl;

/// <summary>A window of macOS whose content goes up to its upper edge. The system keeps its round buttons, the corners and the shadow.</summary>
internal static partial class MacFrame
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";
    private const nuint FullSizeContentView = 1 << 15;
    private const nuint FullScreen = 1 << 14;

    public static void Apply(nint window)
    {
        Send(window, sel_registerName("setStyleMask:"), Get(window, sel_registerName("styleMask")) | FullSizeContentView);
        Send(window, sel_registerName("setTitlebarAppearsTransparent:"), 1);

        // NSWindowTitleHidden
        Send(window, sel_registerName("setTitleVisibility:"), 1);
    }

    /// <summary>Gets the place that the buttons need, with the same room on each side, in points from the upper left corner of the content.</summary>
    /// <returns>The place, or nothing when they are not there, as in full screen.</returns>
    public static RectF64 GetButtons(nint window)
    {
        if ((Get(window, sel_registerName("styleMask")) & FullScreen) != 0)
        {
            return default;
        }

        // The first one closes the window, and the last one makes it large.
        var (first, last) = (GetButton(window, 0), GetButton(window, 2));
        if (first.Width <= 0 || last.Width <= 0)
        {
            return default;
        }

        var height = GetRect(window, sel_registerName("frame")).Height;
        var room = height - (first.Y + first.Height);
        return RectF64.FromSize(0, 0, last.X + last.Width + first.X, (2 * room) + first.Height);
    }

    private static CGRect GetButton(nint window, nuint kind)
    {
        var button = SendPointer(window, sel_registerName("standardWindowButton:"), kind);
        if (button == 0 || Get(button, sel_registerName("isHidden")) != 0)
        {
            return default;
        }

        // From the coordinates of the button to those of the window, which start at the lower left corner.
        var bounds = GetRect(button, sel_registerName("bounds"));
        return RuntimeInformation.ProcessArchitecture == Architecture.X64
            ? ConvertX64(button, sel_registerName("convertRect:toView:"), bounds, 0)
            : Convert(button, sel_registerName("convertRect:toView:"), bounds, 0);
    }

    // On x64 a structure of this size comes back in another way.
    private static CGRect GetRect(nint target, nint selector) => RuntimeInformation.ProcessArchitecture == Architecture.X64 ? RectX64(target, selector) : Rect(target, selector);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct CGRect(double X, double Y, double Width, double Height);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nuint Get(nint target, nint selector);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial void Send(nint target, nint selector, nuint value);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint SendPointer(nint target, nint selector, nuint value);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial CGRect Rect(nint target, nint selector);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend_stret")]
    private static partial CGRect RectX64(nint target, nint selector);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial CGRect Convert(nint target, nint selector, CGRect rect, nint view);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend_stret")]
    private static partial CGRect ConvertX64(nint target, nint selector, CGRect rect, nint view);
}

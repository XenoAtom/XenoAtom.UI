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

    /// <summary>Gets which press of several fast ones the event is that the system handles now: 2 for the second one of a double click, and 0 when it is no press.</summary>
    public static int GetClicks()
    {
        const nuint LeftMouseDown = 1;
        var e = SendPointer(SendPointer(objc_getClass("NSApplication"), sel_registerName("sharedApplication"), 0), sel_registerName("currentEvent"), 0);
        return e != 0 && Get(e, sel_registerName("type")) == LeftMouseDown ? (int)Get(e, sel_registerName("clickCount")) : 0;
    }

    /// <summary>Does what the user has chosen in the settings of the system for a double click on a title: to make the window large, to put it into the Dock, or nothing.</summary>
    public static void UseDoubleClick(nint window)
    {
        var settings = SendPointer(objc_getClass("NSUserDefaults"), sel_registerName("standardUserDefaults"), 0);
        var action = SendPointer(settings, sel_registerName("stringForKey:"), (nuint)GetText("AppleActionOnDoubleClick"));
        if (IsText("None"))
        {
            return;
        }

        // Without a choice of the user it is "Maximize". Since macOS 15 there is "Fill" too, for which AppKit has no method that is documented.
        Send(window, sel_registerName(IsText("Minimize") ? "performMiniaturize:" : "performZoom:"), 0);

        bool IsText(string text) => action != 0 && (SendPointer(action, sel_registerName("isEqualToString:"), (nuint)GetText(text)) & 0xFF) != 0;

        static unsafe nint GetText(string text)
        {
            fixed (byte* bytes = System.Text.Encoding.UTF8.GetBytes(text + "\0"))
            {
                return SendPointer(objc_getClass("NSString"), sel_registerName("stringWithUTF8String:"), (nuint)bytes);
            }
        }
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

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_getClass(string name);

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

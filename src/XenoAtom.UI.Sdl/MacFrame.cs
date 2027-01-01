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

    /// <summary>Gets the size of a window with its frame, in points.</summary>
    public static (int Width, int Height) GetSize(nint window)
    {
        var frame = GetRect(window, sel_registerName("frame"));
        return ((int)Math.Round(frame.Width), (int)Math.Round(frame.Height));
    }

    /// <summary>Offers a window for files and texts that the user drags from another application, or not. SDL offers each new one.</summary>
    public static void SetDrops(nint window, bool isEnabled)
    {
        if (!isEnabled)
        {
            Send(window, sel_registerName("unregisterDraggedTypes"), 0);
            return;
        }

        // The same ones as SDL.
        var pool = objc_autoreleasePoolPush();
        var types = SendPointer(objc_getClass("NSMutableArray"), sel_registerName("array"), 0);
        Send(types, sel_registerName("addObject:"), (nuint)GetText("public.file-url"));
        Send(types, sel_registerName("addObject:"), (nuint)GetText("public.utf8-plain-text"));
        Send(window, sel_registerName("registerForDraggedTypes:"), (nuint)types);
        objc_autoreleasePoolPop(pool);
    }

    /// <summary>
    /// Gives the keyboard to the window in front when no window of the active application has it. AppKit leaves it nowhere when SDL closes the window that had it, and SDL
    /// gives it only to the owner of this window.
    /// </summary>
    public static void PassKeyboard()
    {
        var application = SendPointer(objc_getClass("NSApplication"), sel_registerName("sharedApplication"), 0);
        if (!Is(application, "isActive") || SendPointer(application, sel_registerName("keyWindow"), 0) != 0)
        {
            return;
        }

        var pool = objc_autoreleasePoolPush();
        var windows = SendPointer(application, sel_registerName("orderedWindows"), 0);
        for (nuint i = 0, count = Get(windows, sel_registerName("count")); i < count; i++)
        {
            var window = SendPointer(windows, sel_registerName("objectAtIndex:"), i);
            if (Is(window, "isVisible") && Is(window, "canBecomeMainWindow"))
            {
                Send(window, sel_registerName("makeKeyAndOrderFront:"), 0);
                break;
            }
        }

        objc_autoreleasePoolPop(pool);

        static bool Is(nint target, string name) => (Get(target, sel_registerName(name)) & 0xFF) != 0;
    }

    /// <summary>Does what the user has chosen in the settings of the system for a double click on a title: to make the window large, to put it into the Dock, or nothing.</summary>
    /// <param name="window">The window.</param>
    /// <param name="isResizable">Whether it can have another size.</param>
    /// <param name="canBeSmall">Whether it can go into the Dock.</param>
    public static void UseDoubleClick(nint window, bool isResizable, bool canBeSmall)
    {
        if (IsDoubleClickFor("Minimize"))
        {
            if (canBeSmall)
            {
                Send(window, sel_registerName("performMiniaturize:"), 0);
            }
        }
        else if (isResizable && !IsDoubleClickFor("None"))
        {
            // Without a choice of the user it is "Maximize". Since macOS 15 there is "Fill" too, for which AppKit has no method that is documented.
            Send(window, sel_registerName("performZoom:"), 0);
        }
    }

    /// <summary>Gets whether the user has chosen this name in the settings of the system.</summary>
    public static bool IsDoubleClickFor(string name)
    {
        // The texts live until the end of the pool. The loop of the application has none of its own here.
        var pool = objc_autoreleasePoolPush();
        var settings = SendPointer(objc_getClass("NSUserDefaults"), sel_registerName("standardUserDefaults"), 0);
        var action = SendPointer(settings, sel_registerName("stringForKey:"), (nuint)GetText("AppleActionOnDoubleClick"));
        var isChosen = IsText(name);
        objc_autoreleasePoolPop(pool);
        return isChosen;

        bool IsText(string text) => action != 0 && (SendPointer(action, sel_registerName("isEqualToString:"), (nuint)GetText(text)) & 0xFF) != 0;
    }

    /// <summary>Gets the place that the buttons need, with the same room on each side, in points from the upper left corner of the content.</summary>
    /// <returns>The place, or nothing when they are not there, as in full screen.</returns>
    public static RectF64 GetButtons(nint window)
    {
        if ((Get(window, sel_registerName("styleMask")) & FullScreen) != 0)
        {
            return default;
        }

        // The first one closes the window, and the last one makes it large. A tool has only the first one.
        var (first, last) = (GetButton(window, 0), GetButton(window, 2));
        last = last.Width > 0 ? last : GetButton(window, 1);
        last = last.Width > 0 ? last : first;
        if (first.Width <= 0)
        {
            return default;
        }

        var frame = GetRect(window, sel_registerName("frame"));
        var (left, width) = GetRoom(first.X, last.X, first.Width, frame.Width);
        return RectF64.FromSize(left, 0, width, (2 * (frame.Height - (first.Y + first.Height))) + first.Height);
    }

    /// <summary>Finds the room of the buttons along the title. They are at the right where the language of the system runs from right to left.</summary>
    /// <param name="first">The left edge of the button that closes the window.</param>
    /// <param name="last">The one of the button that makes it large.</param>
    /// <param name="button">The width of a button.</param>
    /// <param name="window">The width of the window.</param>
    internal static (double Left, double Width) GetRoom(double first, double last, double button, double window)
    {
        var (left, right) = (Math.Min(first, last), Math.Max(first, last) + button);

        // A tool has only the button that closes it, and then its half of the title tells the side.
        var isAtRight = first > last || (first == last && first + (button / 2) > window / 2);
        var edge = isAtRight ? window - right : left;
        return (isAtRight ? left - edge : 0, right - left + (2 * edge));
    }

    private static CGRect GetButton(nint window, nuint kind)
    {
        var button = SendPointer(window, sel_registerName("standardWindowButton:"), kind);
        if (button == 0 || (Get(button, sel_registerName("isHidden")) & 0xFF) != 0)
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

    private static unsafe nint GetText(string text)
    {
        fixed (byte* bytes = System.Text.Encoding.UTF8.GetBytes(text + "\0"))
        {
            return SendPointer(objc_getClass("NSString"), sel_registerName("stringWithUTF8String:"), (nuint)bytes);
        }
    }

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_getClass(string name);

    [LibraryImport(ObjC)]
    private static partial nint objc_autoreleasePoolPush();

    [LibraryImport(ObjC)]
    private static partial void objc_autoreleasePoolPop(nint pool);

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

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace XenoAtom.UI.Sdl;

/// <summary>Ends a dialog for files on macOS. SDL can only show one.</summary>
[SupportedOSPlatform("macos")]
internal static partial class MacDialogs
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";

    /// <summary>Cancels the dialog that a window shows, as its button does.</summary>
    /// <returns>Whether there was one.</returns>
    public static bool Cancel(SDL_Window window)
    {
        var pool = objc_autoreleasePoolPush();
        try
        {
            var sheet = GetSheet(window);
            if (sheet != 0)
            {
                Send(sheet, sel_registerName("cancel:"), 0);
            }

            return sheet != 0;
        }
        finally
        {
            objc_autoreleasePoolPop(pool);
        }
    }

    /// <summary>Gets the dialog that a window shows, or 0.</summary>
    internal static nint GetSheet(SDL_Window window)
        => SdlWindow.FindPointer(window, SDL_PROP_WINDOW_COCOA_WINDOW_POINTER) is var native and not 0 ? Send(native, sel_registerName("attachedSheet"), 0) : 0;

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport(ObjC)]
    private static partial nint objc_autoreleasePoolPush();

    [LibraryImport(ObjC)]
    private static partial void objc_autoreleasePoolPop(nint pool);

    // The method has at most one argument, and more registers do no harm.
    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint Send(nint target, nint selector, nint value);
}

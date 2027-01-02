// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Sdl;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>The animations with which macOS opens and closes a window.</summary>
internal static partial class MacAnimations
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";
    private const string CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

    /// <summary>
    /// Leaves them out while the display sleeps. macOS keeps a window until its animation has ended, and none does then. This is a default of this process alone: the settings of the user
    /// stay as they are.
    /// </summary>
    /// <returns><see langword="true"/> when they are left out.</returns>
    public static bool LeaveOutWhileDisplaySleeps()
    {
        if (!OperatingSystem.IsMacOS() || !CGDisplayIsAsleep(CGMainDisplayID()))
        {
            return false;
        }

        using var pool = new MacPool();
        var name = objc_msgSend(objc_getClass("NSString"), sel_registerName("stringWithUTF8String:"), "NSAutomaticWindowAnimationsEnabled");
        var no = objc_msgSend(objc_getClass("NSNumber"), sel_registerName("numberWithBool:"), 0, 0);
        var values = objc_msgSend(objc_getClass("NSDictionary"), sel_registerName("dictionaryWithObject:forKey:"), no, name);
        objc_msgSend(objc_msgSend(objc_getClass("NSUserDefaults"), sel_registerName("standardUserDefaults"), 0, 0), sel_registerName("registerDefaults:"), values, 0);
        return true;
    }

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_getClass(string name);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport(ObjC)]
    private static partial nint objc_msgSend(nint target, nint selector, nint first, nint second);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_msgSend(nint target, nint selector, string text);

    [LibraryImport(CoreGraphics)]
    private static partial uint CGMainDisplayID();

    [LibraryImport(CoreGraphics)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CGDisplayIsAsleep(uint display);
}

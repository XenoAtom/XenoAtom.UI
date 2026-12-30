// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace XenoAtom.UI.Sdl;

/// <summary>The trash of macOS, which belongs to the disk of the file. The Finder can bring back what is in it.</summary>
[SupportedOSPlatform("macos")]
internal static partial class MacTrash
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";

    /// <summary>Moves a file or a folder.</summary>
    /// <exception cref="IOException">macOS does not move it, for example because its disk has no trash.</exception>
    public static void Move(string path)
    {
        var pool = objc_autoreleasePoolPush();
        try
        {
            var text = Send(objc_getClass("NSString"), sel_registerName("stringWithUTF8String:"), path);
            var url = Send(objc_getClass("NSURL"), sel_registerName("fileURLWithPath:"), text);
            var manager = Send(objc_getClass("NSFileManager"), sel_registerName("defaultManager"), 0);
            if (url == 0 || manager == 0)
            {
                throw new IOException($"macOS knows no place {path}.");
            }

            // Cocoa writes the error only when it has one.
            nint error = 0;
            if (Send(manager, sel_registerName("trashItemAtURL:resultingItemURL:error:"), url, 0, ref error) == 0)
            {
                throw new IOException(GetMessage(error) ?? $"macOS does not move {path} into the trash.");
            }
        }
        finally
        {
            objc_autoreleasePoolPop(pool);
        }
    }

    private static string? GetMessage(nint error)
        => error == 0 ? null : Marshal.PtrToStringUTF8(Send(Send(error, sel_registerName("localizedDescription"), 0), sel_registerName("UTF8String"), 0));

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_getClass(string name);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport(ObjC)]
    private static partial nint objc_autoreleasePoolPush();

    [LibraryImport(ObjC)]
    private static partial void objc_autoreleasePoolPop(nint pool);

    // The method has at most one argument, and more registers do no harm.
    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint Send(nint target, nint selector, nint value);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint Send(nint target, nint selector, string value);

    // It answers with a BOOL, which is one byte.
    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial byte Send(nint target, nint selector, nint url, nint result, ref nint error);
}

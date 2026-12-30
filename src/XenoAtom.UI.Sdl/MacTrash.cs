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
    /// <returns>Where it is in the trash.</returns>
    /// <exception cref="IOException">macOS does not move it, for example because its disk has no trash.</exception>
    public static string? Move(string path)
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
            nint place = 0;
            if (Send(manager, sel_registerName("trashItemAtURL:resultingItemURL:error:"), url, ref place, ref error) == 0)
            {
                throw new IOException(GetMessage(error) ?? $"macOS does not move {path} into the trash.");
            }

            return place == 0 ? null : GetText(Send(place, sel_registerName("path"), 0));
        }
        finally
        {
            objc_autoreleasePoolPop(pool);
        }
    }

    /// <summary>Moves something from the trash to where it was.</summary>
    /// <param name="place">The path in the trash.</param>
    /// <param name="path">Where it was.</param>
    /// <exception cref="IOException">Something is there, or macOS does not allow it.</exception>
    public static void Restore(string place, string path)
    {
        // RENAME_EXCL: it fails when there is something.
        const uint KeepsWhatIsThere = 4;
        if (renamex_np(place, path, KeepsWhatIsThere) != 0)
        {
            throw new IOException($"{Path.GetFileName(path)} cannot come back from the trash: {Marshal.GetLastPInvokeErrorMessage()}");
        }
    }

    private static string? GetMessage(nint error) => error == 0 ? null : GetText(Send(error, sel_registerName("localizedDescription"), 0));

    private static string? GetText(nint text) => text == 0 ? null : Marshal.PtrToStringUTF8(Send(text, sel_registerName("UTF8String"), 0));

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int renamex_np(string from, string to, uint flags);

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
    private static partial byte Send(nint target, nint selector, nint url, ref nint result, ref nint error);
}

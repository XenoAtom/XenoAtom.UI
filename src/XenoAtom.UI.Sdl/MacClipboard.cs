// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace XenoAtom.UI.Sdl;

/// <summary>The clipboard of macOS, a pasteboard. The data belongs to the system at once, so it stays when the application has ended.</summary>
internal static unsafe partial class MacClipboard
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";
    private const string CoreServices = "/System/Library/Frameworks/CoreServices.framework/CoreServices";
    private const string Text = "public.utf8-plain-text";

    /// <summary>Gets the pasteboard that all applications share. A test takes one of its own.</summary>
    public static nint General => Send(objc_getClass("NSPasteboard"), "generalPasteboard");

    /// <summary>Puts data into a pasteboard.</summary>
    /// <exception cref="InvalidOperationException">The system refuses.</exception>
    public static bool Set(nint pasteboard, ClipboardData data, ImmutableArray<FileGrant> files)
    {
        var pool = objc_autoreleasePoolPush();
        try
        {
            var items = Send(objc_getClass("NSMutableArray"), "array");
            if (data.Text is not null || data.Formats.Count > 0)
            {
                var item = Send(Send(Send(objc_getClass("NSPasteboardItem"), "alloc"), "init"), "autorelease");
                if (data.Text is { } text)
                {
                    Send(item, "setString:forType:", CreateString(text), CreateString(Text));
                }

                foreach (var (format, bytes) in data.Formats)
                {
                    fixed (byte* start = bytes.Span)
                    {
                        Send(item, "setData:forType:", Send(objc_getClass("NSData"), "dataWithBytes:length:", (nint)start, bytes.Length), GetType(format));
                    }
                }

                Send(items, "addObject:", item);
            }

            foreach (var file in files)
            {
                Send(items, "addObject:", Send(objc_getClass("NSURL"), "fileURLWithPath:", CreateString(file.Path!)));
            }

            Send(pasteboard, "clearContents");
            return Send(items, "count") == 0 || (byte)Send(pasteboard, "writeObjects:", items) != 0 ? true : throw new InvalidOperationException("The pasteboard does not take the data.");
        }
        finally
        {
            objc_autoreleasePoolPop(pool);
        }
    }

    /// <summary>Gets the bytes of a format, or <see langword="null"/>.</summary>
    public static byte[]? Get(nint pasteboard, string format)
    {
        var pool = objc_autoreleasePoolPush();
        try
        {
            var data = Send(pasteboard, "dataForType:", GetType(format));
            return data == 0 ? null : new ReadOnlySpan<byte>((void*)Send(data, "bytes"), checked((int)Send(data, "length"))).ToArray();
        }
        finally
        {
            objc_autoreleasePoolPop(pool);
        }
    }

    /// <summary>Gets the files.</summary>
    public static ClipboardFiles GetFiles(nint pasteboard)
    {
        var pool = objc_autoreleasePoolPush();
        try
        {
            var classes = Send(objc_getClass("NSArray"), "arrayWithObject:", objc_getClass("NSURL"));
            var links = Send(pasteboard, "readObjectsForClasses:options:", classes, 0);
            var files = new List<FileGrant>();
            for (nint i = 0, count = links == 0 ? 0 : Send(links, "count"); i < count; i++)
            {
                // A file can have a link by its number, and this is the one with its path.
                var link = Send(links, "objectAtIndex:", i);
                if ((byte)Send(link, "isFileURL") != 0 && Send(link, "filePathURL") is var file and not 0 && Marshal.PtrToStringUTF8(Send(Send(file, "path"), "UTF8String")) is { Length: > 0 } path)
                {
                    files.Add(new FileGrant(path));
                }
            }

            return files.Count == 0 ? ClipboardFiles.None : new ClipboardFiles(new FileList(files), false);
        }
        finally
        {
            objc_autoreleasePoolPop(pool);
        }
    }

    /// <summary>Gets the text. Only a test reads it here.</summary>
    internal static string? GetText(nint pasteboard) => Marshal.PtrToStringUTF8(Send(Send(pasteboard, "stringForType:", CreateString(Text)), "UTF8String"));

    /// <summary>Creates a pasteboard that no other application uses.</summary>
    internal static nint CreateOwn()
    {
        // SDL does this in an application, and a test has no window.
        NativeLibrary.Load("/System/Library/Frameworks/AppKit.framework/AppKit");
        return Send(Send(objc_getClass("NSPasteboard"), "pasteboardWithUniqueName"), "retain");
    }

    /// <summary>Takes such a pasteboard away.</summary>
    internal static void ReleaseOwn(nint pasteboard)
    {
        Send(pasteboard, "releaseGlobally");
        Send(pasteboard, "release");
    }

    /// <summary>Gets the name that macOS has for a type of MIME. For one that it does not know, it makes a name from which other applications can read the type.</summary>
    private static nint GetType(string format)
    {
        var text = CreateString(format);
        var type = UTTypeCreatePreferredIdentifierForTag(CreateString("public.mime-type"), text, 0);
        return type == 0 ? text : Send(type, "autorelease");
    }

    private static nint CreateString(string text)
    {
        fixed (char* start = text)
        {
            return Send(Send(Send(objc_getClass("NSString"), "alloc"), "initWithCharacters:length:", (nint)start, text.Length), "autorelease");
        }
    }

    private static nint Send(nint target, string method, nint first = 0, nint second = 0) => objc_msgSend(target, sel_registerName(method), first, second);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_getClass(string name);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport(ObjC)]
    private static partial nint objc_autoreleasePoolPush();

    [LibraryImport(ObjC)]
    private static partial void objc_autoreleasePoolPop(nint pool);

    // The methods have at most two arguments, and more registers do no harm.
    [LibraryImport(ObjC)]
    private static partial nint objc_msgSend(nint target, nint selector, nint first, nint second);

    [LibraryImport(CoreServices)]
    private static partial nint UTTypeCreatePreferredIdentifierForTag(nint kind, nint tag, nint conformsTo);
}

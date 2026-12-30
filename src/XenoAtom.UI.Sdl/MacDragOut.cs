// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// The drag of the system on macOS, for what the user drags out of the windows of the application. SDL cannot start one. AppKit runs it after the event of the pointer, and calls
/// the source on the main thread, which is the window thread.
/// </summary>
internal static unsafe partial class MacDragOut
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";

    // NSDragOperation.
    private const nuint Copy = 1;
    private const nuint Link = 2;
    private const nuint Generic = 4;
    private const nuint Move = 16;

    // NSEventTypeLeftMouseDragged, and NSDraggingContextWithinApplication.
    private const nint LeftMouseDragged = 6;
    private const nint WithinApplication = 1;

    // The size of a picture of a file, in points.
    private const double IconSize = 32;

    // What a source of AppKit calls. It is made once, and has no object of .NET: one drag runs at a time, so who hears of the end and what it allows are here.
    private static nint s_source;
    private static Action<DropEffect>? s_ended;
    private static DropEffect s_allowed;

    /// <summary>Begins the drag, during the event of the pointer that has left the windows.</summary>
    /// <param name="window">The <c>NSWindow</c> of the press.</param>
    /// <param name="content">What goes out.</param>
    /// <param name="ended">Hears of the end, while AppKit is in the middle of its work.</param>
    /// <returns>Whether it has begun.</returns>
    public static bool Start(nint window, DropContent content, Action<DropEffect> ended)
    {
        if (s_ended is not null || window == 0)
        {
            return false;
        }

        var pool = objc_autoreleasePoolPush();
        try
        {
            // The button can be up already, and then nothing would end the drag.
            var view = Send(window, "contentView");
            if (view == 0 || (Send(objc_getClass("NSEvent"), "pressedMouseButtons") & 1) == 0)
            {
                return false;
            }

            var e = CreateEvent(window);

            var place = ConvertPoint(view, sel_registerName("convertPoint:fromView:"), GetPoint(e, sel_registerName("locationInWindow")), 0);
            var items = CreateItems(content, place);
            if (Send(items, "count") == 0)
            {
                return false;
            }

            Expect(ended, content.Allowed);
            if (SendThree(view, "beginDraggingSessionWithItems:event:source:", items, e, GetSource()) == 0)
            {
                (s_ended, s_allowed) = (null, DropEffect.None);
                return false;
            }

            return true;
        }
        finally
        {
            objc_autoreleasePoolPop(pool);
        }
    }

    /// <summary>Keeps who hears of the end of the drag that begins now, and what it allows.</summary>
    internal static void Expect(Action<DropEffect> ended, DropEffect allowed) => (s_ended, s_allowed) = (ended, allowed);

    /// <summary>Gets the keys that are down now. A drag of the system tells no window of them.</summary>
    internal static KeyModifiers GetModifiers()
    {
        var flags = Send(objc_getClass("NSEvent"), "modifierFlags");
        return ((flags & (1 << 17)) != 0 ? KeyModifiers.Shift : 0)
            | ((flags & (1 << 18)) != 0 ? KeyModifiers.Control : 0)
            | ((flags & (1 << 19)) != 0 ? KeyModifiers.Alt : 0)
            | ((flags & (1 << 20)) != 0 ? KeyModifiers.System : 0);
    }

    /// <summary>Asks the source what AppKit may do, as AppKit asks it.</summary>
    /// <param name="isWithinApplication">Whether the pointer is over a window of the application.</param>
    internal static nuint AskOperations(bool isWithinApplication)
        => (nuint)objc_msgSend(GetSource(), sel_registerName("draggingSession:sourceOperationMaskForDraggingContext:"), 0, isWithinApplication ? WithinApplication : 0);

    /// <summary>
    /// Creates the event of the mouse that AppKit wants for a drag. The one with which the pointer has left the windows is often not the last one that SDL has taken: another one for the edge of
    /// the window, or for a key, comes after it.
    /// </summary>
    internal static nint CreateEvent(nint window) => CreateMouseEvent(
        objc_getClass("NSEvent"),
        sel_registerName("mouseEventWithType:location:modifierFlags:timestamp:windowNumber:context:eventNumber:clickCount:pressure:"),
        LeftMouseDragged,
        window == 0 ? default : GetPoint(window, sel_registerName("mouseLocationOutsideOfEventStream")),
        Send(objc_getClass("NSEvent"), "modifierFlags"),
        GetNumber(Send(objc_getClass("NSProcessInfo"), "processInfo"), sel_registerName("systemUptime")),
        window == 0 ? 0 : Send(window, "windowNumber"),
        0,
        0,
        1,
        1);

    /// <summary>Gets the type of an event.</summary>
    internal static nint GetEventType(nint e) => Send(e, "type");

    /// <summary>Tells the source the end of a drag, as AppKit tells it.</summary>
    internal static void TellEnded(nuint operation) => SendEnded(GetSource(), sel_registerName("draggingSession:endedAtPoint:operation:"), 0, new CGPoint(10, 20), operation);

    /// <summary>Creates the items, and gets the text of what each one gives to the pasteboard: the link of a file, or the text.</summary>
    internal static string[] DescribeItems(DropContent content)
    {
        var pool = objc_autoreleasePoolPush();
        try
        {
            var items = CreateItems(content, new CGPoint(100, 100));
            var texts = new string[Send(items, "count")];
            for (var i = 0; i < texts.Length; i++)
            {
                var writer = Send(Send(items, "objectAtIndex:", i), "item");
                var text = (byte)Send(writer, "isKindOfClass:", objc_getClass("NSURL")) != 0 ? Send(writer, "absoluteString") : writer;
                texts[i] = Marshal.PtrToStringUTF8(Send(text, "UTF8String")) ?? "";
            }

            return texts;
        }
        finally
        {
            objc_autoreleasePoolPop(pool);
        }
    }

    /// <summary>Creates the items: a link for each file, or the text when there is none, because the Finder would make another file of a text.</summary>
    internal static nint CreateItems(DropContent content, CGPoint place)
    {
        // AppKit is there in an application of SDL, and a test has no window.
        NativeLibrary.Load("/System/Library/Frameworks/AppKit.framework/AppKit");
        var items = Send(objc_getClass("NSMutableArray"), "array");
        var workspace = Send(objc_getClass("NSWorkspace"), "sharedWorkspace");
        if (content.Files is { } files)
        {
            for (var i = 0; i < files.Count; i++)
            {
                if (files[i].Path is not { } path)
                {
                    continue;
                }

                var name = CreateString(path);
                var link = Send(objc_getClass("NSURL"), "fileURLWithPath:", name);
                AddItem(items, link, Send(workspace, "iconForFile:", name), place, i);
            }
        }

        if (Send(items, "count") == 0 && content.Text is { } text)
        {
            AddItem(items, CreateString(text), Send(workspace, "iconForFileType:", CreateString("txt")), place, 0);
        }

        return items;
    }

    /// <summary>Gets the source of the drags. Its class is made once.</summary>
    internal static nint GetSource()
    {
        if (s_source == 0)
        {
            var type = objc_allocateClassPair(objc_getClass("NSObject"), "XenoAtomUIDragSource", 0);
            class_addMethod(type, sel_registerName("draggingSession:sourceOperationMaskForDraggingContext:"), (nint)(delegate* unmanaged<nint, nint, nint, nint, nuint>)&GetOperations, "Q@:@q");
            class_addMethod(type, sel_registerName("draggingSession:endedAtPoint:operation:"), (nint)(delegate* unmanaged<nint, nint, nint, CGPoint, nuint, void>)&OnEnded, "v@:@{CGPoint=dd}Q");
            objc_registerClassPair(type);
            s_source = Send(type, "new");
        }

        return s_source;
    }

    /// <summary>Gets what AppKit may do with what is allowed. It offers no NSDragOperationDelete, because then the trash expects that the source deletes the files.</summary>
    internal static nuint ToOperations(DropEffect allowed)
        => ((allowed & DropEffect.Copy) != 0 ? Copy | Generic : 0) | ((allowed & DropEffect.Link) != 0 ? Link : 0) | ((allowed & DropEffect.Move) != 0 ? Move : 0);

    /// <summary>Gets what the other application has done.</summary>
    internal static DropEffect ToEffect(nuint operation)
        => (operation & Move) != 0 ? DropEffect.Move : (operation & (Copy | Generic)) != 0 ? DropEffect.Copy : (operation & Link) != 0 ? DropEffect.Link : DropEffect.None;

    private static void AddItem(nint items, nint writer, nint icon, CGPoint place, int index)
    {
        var item = Send(Send(Send(objc_getClass("NSDraggingItem"), "alloc"), "initWithPasteboardWriter:", writer), "autorelease");

        // Several files lie a little apart below the pointer, as in the Finder.
        var frame = new CGRect(place.X - (IconSize / 2) + (index * 4), place.Y - (IconSize / 2) - (index * 4), IconSize, IconSize);
        SetFrame(item, sel_registerName("setDraggingFrame:contents:"), frame, icon);
        Send(items, "addObject:", item);
    }

    [UnmanagedCallersOnly]
    private static nuint GetOperations(nint source, nint selector, nint session, nint context)
    {
        // SDL takes only these two for a window of the application. There the target says itself what it does, and the framework knows what is allowed.
        return ToOperations(s_allowed) | (context == WithinApplication ? Copy | Generic : 0);
    }

    [UnmanagedCallersOnly]
    private static void OnEnded(nint source, nint selector, nint session, CGPoint point, nuint operation)
    {
        var (ended, allowed) = (s_ended, s_allowed);
        (s_ended, s_allowed) = (null, DropEffect.None);
        var effect = ToEffect(operation);
        ended?.Invoke((effect & allowed) != 0 ? effect : DropEffect.None);
    }

    private static nint CreateString(string text)
    {
        fixed (char* start = text)
        {
            return Send(Send(Send(objc_getClass("NSString"), "alloc"), "initWithCharacters:length:", (nint)start, text.Length), "autorelease");
        }
    }

    private static nint Send(nint target, string method, nint first = 0, nint second = 0) => objc_msgSend(target, sel_registerName(method), first, second);

    private static nint SendThree(nint target, string method, nint first, nint second, nint third) => objc_msgSend3(target, sel_registerName(method), first, second, third);

    /// <summary>A point of AppKit.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct CGPoint(double X, double Y);

    /// <summary>A rectangle of AppKit.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct CGRect(double X, double Y, double Width, double Height);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_getClass(string name);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_allocateClassPair(nint parent, string name, nuint extraBytes);

    [LibraryImport(ObjC)]
    private static partial void objc_registerClassPair(nint type);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial byte class_addMethod(nint type, nint selector, nint method, string signature);

    [LibraryImport(ObjC)]
    private static partial nint objc_autoreleasePoolPush();

    [LibraryImport(ObjC)]
    private static partial void objc_autoreleasePoolPop(nint pool);

    // The methods have at most two arguments, and more registers do no harm.
    [LibraryImport(ObjC)]
    private static partial nint objc_msgSend(nint target, nint selector, nint first, nint second);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint objc_msgSend3(nint target, nint selector, nint first, nint second, nint third);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial CGPoint GetPoint(nint target, nint selector);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial double GetNumber(nint target, nint selector);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint CreateMouseEvent(nint target, nint selector, nint type, CGPoint location, nint modifiers, double time, nint window, nint context, nint number, nint clicks, float pressure);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial CGPoint ConvertPoint(nint target, nint selector, CGPoint point, nint view);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial void SendEnded(nint target, nint selector, nint session, CGPoint point, nuint operation);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial void SetFrame(nint target, nint selector, CGRect frame, nint contents);
}

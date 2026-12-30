// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using SDL3;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>
/// Asks the window for what VoiceOver asks it. VoiceOver does so from another process, for which a person has to give the permission, and here it is the app itself.
/// </summary>
internal sealed partial class MacReader(CheckRun run) : RealReader
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";

    public override Task<IReadOnlyList<ReaderElement>> Read(Window window) => Do<IReadOnlyList<ReaderElement>>(window, view =>
    {
        var result = new List<ReaderElement>();
        Visit(view, element =>
        {
            var frame = GetFrame(element, sel_registerName("accessibilityFrame"));
            result.Add(new ReaderElement(
                GetText(Send(element, "accessibilityRole")) ?? "",
                GetName(element),
                GetText(Send(Send(element, "accessibilityValue"), "description")) ?? "",
                (byte)Send(element, "isAccessibilityFocused") != 0,
                (byte)Send(element, "isAccessibilityEnabled") != 0,
                RectF64.FromSize(frame.X, frame.Y, frame.Width, frame.Height)));
            return false;
        });
        return result;
    });

    public override Task Press(Window window, string name) => Do(window, view => Send(Find(view, name), "accessibilityPerformPress"));

    public override Task Select(Window window, string name, int start, int length) => Do(window, view =>
    {
        SetRange(Find(view, name), sel_registerName("setAccessibilitySelectedTextRange:"), new NSRange((nuint)start, (nuint)length));
        return 0;
    });

    public override Task<(int Start, int Length)> GetSelection(Window window, string name) => Do(window, view =>
    {
        var range = GetRange(Find(view, name), sel_registerName("accessibilitySelectedTextRange"));
        return ((int)range.Location, (int)range.Length);
    });

    public override Task SetValue(Window window, string name, string value) => Do(window, view => objc_msgSend(Find(view, name), sel_registerName("setAccessibilityValue:"), Create(value)));

    public override Task<string?> GetFocus(Window window) => Do(window, static view => Send(Send(view, "window"), "accessibilityFocusedUIElement") is var element and not 0 ? GetName(element) : null);

    /// <summary>Runs something with the view of a window on the main thread.</summary>
    private Task<T> Do<T>(Window window, Func<nint, T> action)
    {
        var handle = run.Platform.Get(window).Inner.NativeWindow;
        return run.Platform.Do(() =>
        {
            var pool = objc_autoreleasePoolPush();
            try
            {
                return action(Send(SDL.GetPointerProperty(SDL.GetWindowProperties(handle), SDL.Props.WindowCocoaWindowPointer, 0), "contentView"));
            }
            finally
            {
                objc_autoreleasePoolPop(pool);
            }
        });
    }

    private static nint Find(nint view, string name)
    {
        var found = Visit(view, element => GetName(element) == name);
        return found != 0 ? found : throw new CheckFailedException($"A screen reader does not find {name}.");
    }

    /// <summary>Goes through all that is in an element, until something is found.</summary>
    private static nint Visit(nint element, Func<nint, bool> visitor)
    {
        var children = Send(element, "accessibilityChildren");
        var count = children == 0 ? 0 : Send(children, "count");
        for (nint i = 0; i < count; i++)
        {
            var child = objc_msgSend(children, sel_registerName("objectAtIndex:"), i);
            if (visitor(child))
            {
                return child;
            }

            if (Visit(child, visitor) is var found and not 0)
            {
                return found;
            }
        }

        return 0;
    }

    // The system has two names for it.
    private static string GetName(nint element) => GetText(Send(element, "accessibilityTitle")) is { Length: > 0 } title ? title : GetText(Send(element, "accessibilityLabel")) ?? "";

    private static string? GetText(nint text) => text == 0 ? null : Marshal.PtrToStringUTF8(Send(text, "UTF8String"));

    private static nint Create(string text)
    {
        var bytes = Marshal.StringToCoTaskMemUTF8(text);
        var result = objc_msgSend(objc_getClass("NSString"), sel_registerName("stringWithUTF8String:"), bytes);
        Marshal.FreeCoTaskMem(bytes);
        return result;
    }

    private static nint Send(nint target, string name) => target == 0 ? 0 : objc_msgSend(target, sel_registerName(name), 0);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct NSRange(nuint Location, nuint Length);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct CGRect(double X, double Y, double Width, double Height);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_getClass(string name);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport(ObjC)]
    private static partial nint objc_msgSend(nint target, nint selector, nint argument);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial void SetRange(nint target, nint selector, NSRange range);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial NSRange GetRange(nint target, nint selector);

    // On a processor of Intel it is another function. This Mac and all new ones have one of Arm.
    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial CGRect GetFrame(nint target, nint selector);

    [LibraryImport(ObjC)]
    private static partial nint objc_autoreleasePoolPush();

    [LibraryImport(ObjC)]
    private static partial void objc_autoreleasePoolPop(nint pool);
}

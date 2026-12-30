// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>The settings of macOS, from AppKit. It tells of a change with two notifications, on the main thread.</summary>
/// <param name="changed">Hears of a change.</param>
internal sealed unsafe partial class MacSettings(Action changed) : NativeSettings
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";

    // The methods of Objective-C cannot have an object of .NET. There is one platform in a process.
    private static MacSettings? s_current;

    private nint _observer;

    public override SystemSettings Read()
    {
        // SDL has loaded AppKit. Without a display it has not, and then there is nothing to ask.
        var workspace = Get(objc_getClass("NSWorkspace"), sel_registerName("sharedWorkspace"));
        if (workspace == 0)
        {
            return default;
        }

        var pool = objc_autoreleasePoolPush();
        try
        {
            Listen(workspace);
            var defaults = Get(objc_getClass("NSUserDefaults"), sel_registerName("standardUserDefaults"));
            var interval = GetDouble(objc_getClass("NSEvent"), sel_registerName("doubleClickInterval"));
            return new SystemSettings
            {
                IsHighContrast = IsTrue(Get(workspace, sel_registerName("accessibilityDisplayShouldIncreaseContrast"))),
                HasReducedMotion = IsTrue(Get(workspace, sel_registerName("accessibilityDisplayShouldReduceMotion"))),
                Accent = ReadAccent(defaults),
                DoubleClickTime = interval is > 0 and < 60 ? TimeSpan.FromSeconds(interval) : null,
                CaretBlinkTime = GetBlinkTime(ReadDouble(defaults, "NSTextInsertionPointBlinkPeriodOn"), ReadDouble(defaults, "NSTextInsertionPointBlinkPeriodOff")),
            };
        }
        finally
        {
            objc_autoreleasePoolPop(pool);
        }
    }

    public override void Dispose()
    {
        if (_observer != 0)
        {
            foreach (var center in GetCenters(Get(objc_getClass("NSWorkspace"), sel_registerName("sharedWorkspace"))))
            {
                Send(center, sel_registerName("removeObserver:"), _observer);
            }

            Get(_observer, sel_registerName("release"));
            _observer = 0;
        }

        if (s_current == this)
        {
            s_current = null;
        }
    }

    /// <summary>Gets the accent. With "Multicolor", which is the default, each application has its own.</summary>
    /// <summary>Gets the time of the caret. Many write a very large number to stop it, since macOS has no switch for it.</summary>
    /// <param name="shown">How long it is shown in milliseconds, when the user has set it.</param>
    /// <param name="hidden">How long it is hidden.</param>
    internal static TimeSpan? GetBlinkTime(double? shown, double? hidden) => (shown, hidden) switch
    {
        (_, 0) or ( >= 60_000, _) => TimeSpan.Zero,
        ( > 0, _) => TimeSpan.FromMilliseconds(shown.Value),
        _ => null,
    };

    private static Color? ReadAccent(nint defaults)
    {
        if (GetObject(defaults, "AppleAccentColor") == 0)
        {
            return null;
        }

        var space = Get(objc_getClass("NSColorSpace"), sel_registerName("sRGBColorSpace"));
        var accent = Get(objc_getClass("NSColor"), sel_registerName("controlAccentColor"));
        var color = Send(accent, sel_registerName("colorUsingColorSpace:"), space);
        return color == 0 ? null : Color.FromSrgb(Read(color, "redComponent"), Read(color, "greenComponent"), Read(color, "blueComponent"));

        static byte Read(nint color, string part) => (byte)Math.Round(Math.Clamp(GetDouble(color, sel_registerName(part)), 0, 1) * 255);
    }

    private static double? ReadDouble(nint defaults, string key)
        => GetObject(defaults, key) is var number and not 0 && IsTrue(Send(number, sel_registerName("isKindOfClass:"), objc_getClass("NSNumber")))
            ? GetDouble(number, sel_registerName("doubleValue"))
            : null;

    // A BOOL is only the lowest byte of what comes back.
    private static bool IsTrue(nint result) => (byte)result != 0;

    private static nint GetObject(nint defaults, string key) => Send(defaults, sel_registerName("objectForKey:"), CreateString(key));

    private static nint CreateString(string text) => SendText(objc_getClass("NSString"), sel_registerName("stringWithUTF8String:"), text);

    private void Listen(nint workspace)
    {
        if (_observer != 0)
        {
            return;
        }

        const string name = "XenoAtomUISettings";
        var type = objc_getClass(name);
        if (type == 0)
        {
            type = objc_allocateClassPair(objc_getClass("NSObject"), name, 0);
            class_addMethod(type, sel_registerName("changed:"), (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnChanged, "v@:@");
            objc_registerClassPair(type);
        }

        s_current = this;
        _observer = Get(type, sel_registerName("new"));
        var centers = GetCenters(workspace);
        Listen(centers[0], "NSWorkspaceAccessibilityDisplayOptionsDidChangeNotification");
        Listen(centers[1], "NSSystemColorsDidChangeNotification");
    }

    private void Listen(nint center, string name)
        => Add(center, sel_registerName("addObserver:selector:name:object:"), _observer, sel_registerName("changed:"), CreateString(name), 0);

    private static nint[] GetCenters(nint workspace)
        => [Get(workspace, sel_registerName("notificationCenter")), Get(objc_getClass("NSNotificationCenter"), sel_registerName("defaultCenter"))];

    [UnmanagedCallersOnly]
    private static void OnChanged(nint target, nint selector, nint notification) => s_current?.Tell();

    private void Tell() => changed();

    [LibraryImport(ObjC)]
    private static partial nint objc_autoreleasePoolPush();

    [LibraryImport(ObjC)]
    private static partial void objc_autoreleasePoolPop(nint pool);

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

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint Get(nint target, nint selector);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial double GetDouble(nint target, nint selector);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint Send(nint target, nint selector, nint value);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint SendText(nint target, nint selector, string text);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial void Add(nint center, nint selector, nint observer, nint method, nint name, nint source);
}

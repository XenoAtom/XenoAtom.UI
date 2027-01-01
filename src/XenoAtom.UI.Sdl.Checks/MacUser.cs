// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.InteropServices;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>
/// Plays the user of a Mac: events go into the queue of the application, from where they take the same way as those of the system. This needs no
/// permission of the user, and does not move their pointer.
/// </summary>
internal sealed partial class MacUser(CheckRun run) : RealUser(run)
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";

    // The run loop compares the pointer, and not the text.
    private static readonly nint s_commonModes = Marshal.ReadIntPtr(NativeLibrary.GetExport(NativeLibrary.Load(CoreFoundation), "kCFRunLoopCommonModes"));

    // While the screen is locked, no window is active, and none has pixels.
    private readonly bool _isLocked = IsScreenLocked();
    private Window? _window;
    private CGPoint _position;
    private nuint _held;
    private volatile bool _isMenuOpen;

    /// <summary>Gets whether a menu that <see cref="OpenMenu"/> has opened is still open.</summary>
    public bool IsMenuOpen => _isMenuOpen;

    public override bool CanActivate => !_isLocked;

    public override void Move(Window window, PointF64 position)
    {
        VerifyIsUnlocked();

        // The system counts from the lower left corner of the window, and in points, as the layout does here.
        _window = window;
        _position = new CGPoint(position.X, window.Size.Height - position.Y);
        SendMouse(_held == 0 ? 5u : 6u);
    }

    public override void Press(PointerButton button)
    {
        CheckRun.IsTrue(button == PointerButton.Left);
        _held = 1;
        SendMouse(1);
    }

    public override void Release(PointerButton button)
    {
        _held = 0;
        SendMouse(2);
    }

    public override void Wheel(int steps)
    {
        // An NSEvent for the wheel can only be made of an event of the level below.
        var wheel = CGEventCreateScrollWheelEvent(0, 1, 1, -steps);
        var e = SendPointer(objc_getClass("NSEvent"), "eventWithCGEvent:", wheel);
        Do(() => Send(GetWindow(_window!), "sendEvent:", e));
        CFRelease(wheel);
    }

    public override void Type(Key key)
    {
        VerifyIsUnlocked();
        var (code, text) = key switch
        {
            Key.Enter => (36, "\r"),
            Key.Tab => (48, "\t"),
            Key.Space => (49, " "),
            Key.Escape => (53, "\u001b"),
            Key.A => (0, "a"),
            Key.S => (1, "s"),
            Key.D => (2, "d"),
            _ => throw new CheckSkippedException($"The key {key} has no code here."),
        };
        // The window thread knows no application.
        var window = _window ?? Application.Current.Windows[0];
        var characters = GetText(text);
        foreach (var type in (ReadOnlySpan<nuint>)[10, 11])
        {
            var kind = type;
            Do(() => Post(SendKey(objc_getClass("NSEvent"), sel_registerName("keyEventWithType:location:modifierFlags:timestamp:windowNumber:context:characters:charactersIgnoringModifiers:isARepeat:keyCode:"),
                kind, default, 0, GetUptime(), GetNumber(window), 0, characters, characters, 0, (ushort)code)));
        }
    }

    /// <summary>Reads the menus between the one of the app and the one for its windows, with the keys that they show. An item that is off has a <c>!</c>, and one that is on a <c>*</c>.</summary>
    public string ReadMenuBar() => Ask(() =>
    {
        var bar = SendPointer(GetApplication(), "mainMenu", 0);
        return string.Join(", ", Enumerable.Range(0, (int)SendPointer(bar, "numberOfItems", 0)).Select(index => Describe(SendPointer(bar, "itemAtIndex:", index))));

        static string Describe(nint item)
        {
            if ((byte)SendPointer(item, "isSeparatorItem", 0) != 0)
            {
                return "-";
            }

            var text = ReadText(SendPointer(item, "title", 0)) + ((byte)SendPointer(item, "isEnabled", 0) != 0 ? "" : "!") + (SendPointer(item, "state", 0) != 0 ? "*" : "");
            if (ReadText(SendPointer(item, "keyEquivalent", 0)) is { Length: > 0 } key)
            {
                text += $" {SendPointer(item, "keyEquivalentModifierMask", 0) >> 17 & 15}{key}";
            }

            var menu = SendPointer(item, "submenu", 0);
            return menu == 0 ? text : $"{text}({string.Join(", ", Enumerable.Range(0, (int)SendPointer(menu, "numberOfItems", 0)).Select(index => Describe(SendPointer(menu, "itemAtIndex:", index))))})";
        }
    });

    /// <summary>Chooses an item in the menu bar, as AppKit does when the user lets the button go over it.</summary>
    public void Choose(params string[] path) => Do(() =>
    {
        var (menu, index) = FindItem(path);
        Send(menu, "performActionForItemAtIndex:", index);
    });

    /// <summary>Holds an item of the menu bar, as AppKit does with the one that the user has chosen in an open menu.</summary>
    public nint Hold(params string[] path) => Ask(() =>
    {
        var (menu, index) = FindItem(path);
        return SendPointer(SendPointer(menu, "itemAtIndex:", index), "retain", 0);
    });

    /// <summary>Does what AppKit does with an item that the user has chosen, also when it is in no menu any more, and lets it go.</summary>
    public void ChooseHeld(nint item) => Do(() =>
    {
        objc_msgSend(SendPointer(item, "target", 0), SendPointer(item, "action", 0), item);
        Send(item, "release", 0);
    });

    /// <summary>
    /// Opens a menu of the menu bar, as a screen reader does for its user, and closes it after a time. AppKit runs a loop of its own meanwhile. It begins inside of the events of SDL.
    /// </summary>
    /// <param name="name">The menu.</param>
    /// <param name="time">How long it is open, when nothing else closes it.</param>
    /// <returns>How long it was open.</returns>
    public async Task<TimeSpan> OpenMenu(string name, TimeSpan time)
    {
        var closed = new TaskCompletionSource<TimeSpan>(TaskCreationOptions.RunContinuationsAsynchronously);
        Do(() =>
        {
            var (bar, index) = FindItem([name]);
            SendPointer(SendPointer(bar, "itemAtIndex:", index), "accessibilityPerformPress", 0);
            RunLater(time, () =>
            {
                if (!closed.Task.IsCompleted)
                {
                    Send(bar, "cancelTracking", 0);
                }
            });

            var start = Stopwatch.GetTimestamp();
            Watch(wasOpen: false);

            void Watch(bool wasOpen)
            {
                _isMenuOpen = ReadText(CFRunLoopCopyCurrentMode(CFRunLoopGetMain())) == "NSEventTrackingRunLoopMode";
                if (wasOpen && !_isMenuOpen)
                {
                    closed.SetResult(Stopwatch.GetElapsedTime(start));
                }
                else
                {
                    RunLater(TimeSpan.FromMilliseconds(10), () => Watch(_isMenuOpen));
                }
            }
        });
        await Run.Until(() => _isMenuOpen, "The menu opens.");
        return await closed.Task;
    }

    /// <summary>Chooses an item of the menu that is open, as a screen reader does for its user.</summary>
    public static void ChooseInMenu(params string[] path) => RunLater(TimeSpan.Zero, () =>
    {
        var (menu, index) = FindItem(path);
        SendPointer(SendPointer(menu, "itemAtIndex:", index), "accessibilityPerformPress", 0);
    });

    /// <summary>Lets the loop that runs now do one thing more, from inside of what it does.</summary>
    public static void RunLoop()
    {
        var mode = CFRunLoopCopyCurrentMode(CFRunLoopGetMain());
        if (mode != 0)
        {
            _ = CFRunLoopRunInMode(mode, 0, 1);
            CFRelease(mode);
        }
    }

    /// <summary>Runs something on the window thread from its run loop, whoever runs it.</summary>
    public static unsafe void RunLater(TimeSpan delay, Action action)
    {
        var context = new TimerContext { Info = GCHandle.ToIntPtr(GCHandle.Alloc(action)) };
        var timer = CFRunLoopTimerCreate(0, CFAbsoluteTimeGetCurrent() + delay.TotalSeconds, 0, 0, 0, &OnTimer, &context);
        CFRunLoopAddTimer(CFRunLoopGetMain(), timer, s_commonModes);
        CFRelease(timer);
    }

    /// <summary>Waits until the window thread answers, also from the loop of a menu. <see cref="WatchedPlatform.Do"/> waits there until the menu closes.</summary>
    public static Task<bool> Answer()
    {
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        RunLater(TimeSpan.Zero, () => done.SetResult(true));
        return done.Task;
    }

    [UnmanagedCallersOnly]
    private static void OnTimer(nint timer, nint info)
    {
        var handle = GCHandle.FromIntPtr(info);
        var action = (Action)handle.Target!;
        handle.Free();
        action();
    }

    /// <summary>
    /// Tells SDL what AppKit tells it when a window gets the keyboard, or loses it. So keys go to the window also while the screen is locked. For AppKit nothing changes.
    /// </summary>
    public void TellActive(Window window, bool isActive) => Do(() =>
    {
        var center = SendPointer(objc_getClass("NSNotificationCenter"), "defaultCenter", 0);
        PostNotification(center, sel_registerName("postNotificationName:object:"), GetText(isActive ? "NSWindowDidBecomeKeyNotification" : "NSWindowDidResignKeyNotification"), GetWindow(window));
    });

    /// <summary>Presses Command with a key, and lets both go. The menu bar hears of it also while no window is active.</summary>
    public void TypeShortcut(Window window, string key, ushort code, bool withShift = false) => Do(() =>
    {
        // SDL asks which one of the two keys it is, the left one here.
        const nuint LeftShift = 1 << 17 | 2, LeftCommand = 1 << 20 | 8;
        var modifiers = LeftCommand | (withShift ? LeftShift : 0);
        var characters = GetText(key);
        Send(12, modifiers, GetText(""), 55);
        Send(10, modifiers, characters, code);
        Send(12, 0, GetText(""), 55);

        void Send(nuint type, nuint held, nint text, ushort code)
            => Post(SendKey(objc_getClass("NSEvent"), sel_registerName("keyEventWithType:location:modifierFlags:timestamp:windowNumber:context:characters:charactersIgnoringModifiers:isARepeat:keyCode:"),
                type, default, held, GetUptime(), GetNumber(window), 0, text, text, 0, code));
    });

    private static (nint Menu, nint Index) FindItem(string[] path)
    {
        var menu = SendPointer(GetApplication(), "mainMenu", 0);
        for (var i = 0; ; i++)
        {
            var index = SendPointer(menu, "indexOfItemWithTitle:", GetText(path[i]));
            CheckRun.IsTrue(index >= 0, $"There is a menu item {path[i]}");
            if (i == path.Length - 1)
            {
                return (menu, index);
            }

            menu = SendPointer(SendPointer(menu, "itemAtIndex:", index), "submenu", 0);
        }
    }

    private static nint GetApplication() => SendPointer(objc_getClass("NSApplication"), "sharedApplication", 0);

    private static string ReadText(nint text) => text == 0 ? "" : Marshal.PtrToStringUTF8(SendPointer(text, "UTF8String", 0)) ?? "";

    public override void Resize(Window window, SizeF64 size)
    {
        var handle = GetHandle(window);
        Do(() => SDL_SetWindowSize(handle, (int)size.Width, (int)size.Height));
    }

    // Nobody can take a picture of a locked screen. So this reads what the system does with the layer that has the pictures.
    public override Bitmap? TakeLarger(Window window, SizeF64? size, ColorRgba8 background)
    {
        Verify();
        var handle = GetHandle(window);
        Do(() =>
        {
            if (size is { } wanted)
            {
                SDL_SetWindowSize(handle, (int)wanted.Width, (int)wanted.Height);
            }
            else
            {
                SDL_MaximizeWindow(handle);
            }
        });
        Verify();
        return null;

        unsafe void Verify()
        {
            var (gravity, color) = Ask(() =>
            {
                var layer = ((MacBackground)Run.Platform.Get(window).Inner.Background!).Layer;
                var parts = CGColorGetComponents(SendPointer(layer, "backgroundColor", 0));
                return (Marshal.PtrToStringUTF8(SendPointer(SendPointer(layer, "contentsGravity", 0), "UTF8String", 0)), new ColorRgba8(GetByte(parts[0]), GetByte(parts[1]), GetByte(parts[2])));
            });
            CheckRun.AreEqual("topLeft", gravity);
            CheckRun.AreEqual(background.WithAlpha(255), color);
        }

        static byte GetByte(double value) => (byte)Math.Round(value * 255);
    }

    public override void Restore(Window window)
    {
        var handle = GetHandle(window);
        Do(() => SDL_RestoreWindow(handle));
    }

    public override void Close(Window window) => Do(() => Send(GetWindow(window), "performClose:", 0));

    // The system gives a program a picture of its own windows without asking the user. For all others it needs a permission.
    public override unsafe Bitmap? TakePicture(Window window)
    {
        if (_isLocked)
        {
            return null;
        }

        const uint OptionIncludingWindow = 1 << 3, IgnoreFraming = 1, BestResolution = 1 << 3;
        var image = CGWindowListCreateImage(new CGRect(double.PositiveInfinity, double.PositiveInfinity, 0, 0), OptionIncludingWindow, (uint)Ask(() => GetNumber(window)), IgnoreFraming | BestResolution);
        if (image == 0)
        {
            return null;
        }

        try
        {
            // The picture has the title bar too, so the content is at the lower end.
            var (width, height) = ((int)Math.Round(window.Size.Width * window.Scale), (int)Math.Round(window.Size.Height * window.Scale));
            var pixels = new byte[width * height * 4];
            var colors = CGColorSpaceCreateWithName(GetText("kCGColorSpaceSRGB"));
            fixed (byte* data = pixels)
            {
                const uint PremultipliedLast = 1;
                var context = CGBitmapContextCreate(data, (nuint)width, (nuint)height, 8, (nuint)(width * 4), colors, PremultipliedLast);
                CGContextDrawImage(context, new CGRect(0, 0, CGImageGetWidth(image), CGImageGetHeight(image)), image);
                CFRelease(context);
            }

            CFRelease(colors);
            return new Bitmap(new Size32(width, height), BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque, pixels);
        }
        finally
        {
            CFRelease(image);
        }
    }

    public override bool ReachesContent(Window window, PointF64 position)
    {
        var height = window.Size.Height;
        return Ask(() =>
        {
            // The view of the frame has the one of the content and those of the title in it.
            var content = SendPointer(GetWindow(window), "contentView", 0);
            var frame = SendPointer(content, "superview", 0);
            var hit = SendPoint(frame, sel_registerName("hitTest:"), new CGPoint(position.X, height - position.Y));
            for (var view = hit; view != 0; view = SendPointer(view, "superview", 0))
            {
                if (view == content)
                {
                    return true;
                }
            }

            return false;
        });
    }

    private void VerifyIsUnlocked()
    {
        if (_isLocked)
        {
            throw new CheckSkippedException("The screen is locked, so no window gets input.");
        }
    }

    private static bool IsScreenLocked()
    {
        var session = CGSessionCopyCurrentDictionary();
        if (session == 0)
        {
            return true;
        }

        var value = CFDictionaryGetValue(session, GetText("CGSSessionScreenIsLocked"));
        var isLocked = value != 0 && CFBooleanGetValue(value) != 0;
        CFRelease(session);
        return isLocked;
    }

    private void SendMouse(nuint type)
    {
        var (window, position) = (_window!, _position);
        Do(() => Post(SendMouseEvent(objc_getClass("NSEvent"), sel_registerName("mouseEventWithType:location:modifierFlags:timestamp:windowNumber:context:eventNumber:clickCount:pressure:"),
            type, position, 0, GetUptime(), GetNumber(window), 0, 0, 1, type == 1 ? 1 : 0)));
    }

    /// <summary>Runs something on the window thread, which is the main thread of the application.</summary>
    private void Do(Action action) => Ask(() =>
    {
        action();
        return true;
    });

    private static void Post(nint e) => SendPost(GetApplication(), sel_registerName("postEvent:atStart:"), e, 0);

    private nint GetWindow(Window window) => SdlWindow.FindPointer(GetHandle(window), SDL_PROP_WINDOW_COCOA_WINDOW_POINTER);

    private nint GetNumber(Window window) => SendPointer(GetWindow(window), "windowNumber", 0);

    private static double GetUptime() => Environment.TickCount64 / 1000.0;

    private static nint GetText(string text)
    {
        var bytes = Marshal.StringToCoTaskMemUTF8(text);
        var result = SendPointer(objc_getClass("NSString"), "stringWithUTF8String:", bytes);
        Marshal.FreeCoTaskMem(bytes);
        return SendPointer(result, "retain", 0);
    }

    private static nint SendPointer(nint target, string name, nint argument) => objc_msgSend(target, sel_registerName(name), argument);

    private static void Send(nint target, string name, nint argument) => objc_msgSend(target, sel_registerName(name), argument);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct CGPoint(double X, double Y);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_getClass(string name);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport(ObjC)]
    private static partial nint objc_msgSend(nint target, nint selector, nint argument);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint SendPoint(nint target, nint selector, CGPoint point);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial void PostNotification(nint target, nint selector, nint name, nint sender);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial void SendPost(nint target, nint selector, nint e, byte atStart);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint SendMouseEvent(nint target, nint selector, nuint type, CGPoint location, nuint flags, double time, nint window, nint context, nint number, nint clicks, float pressure);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint SendKey(nint target, nint selector, nuint type, CGPoint location, nuint flags, double time, nint window, nint context, nint characters, nint plain, byte isRepeat, ushort code);

    [LibraryImport("/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices")]
    private static partial nint CGEventCreateScrollWheelEvent(nint source, uint units, uint wheels, int first);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct CGRect(double X, double Y, double Width, double Height);

    private const string CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

    [LibraryImport(CoreGraphics)]
    private static partial nint CGWindowListCreateImage(CGRect bounds, uint list, uint window, uint options);

    [LibraryImport(CoreGraphics)]
    private static unsafe partial double* CGColorGetComponents(nint color);

    [LibraryImport(CoreGraphics)]
    private static partial nuint CGImageGetWidth(nint image);

    [LibraryImport(CoreGraphics)]
    private static partial nuint CGImageGetHeight(nint image);

    [LibraryImport(CoreGraphics)]
    private static partial nint CGColorSpaceCreateWithName(nint name);

    [LibraryImport(CoreGraphics)]
    private static unsafe partial nint CGBitmapContextCreate(byte* data, nuint width, nuint height, nuint bits, nuint stride, nint colors, uint info);

    [LibraryImport(CoreGraphics)]
    private static partial void CGContextDrawImage(nint context, CGRect rect, nint image);

    [LibraryImport(CoreGraphics)]
    private static partial nint CGSessionCopyCurrentDictionary();

    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    [LibraryImport(CoreFoundation)]
    private static partial nint CFDictionaryGetValue(nint dictionary, nint key);

    [LibraryImport(CoreFoundation)]
    private static partial byte CFBooleanGetValue(nint value);

    [LibraryImport(CoreFoundation)]
    private static partial void CFRelease(nint value);

    [StructLayout(LayoutKind.Sequential)]
    private struct TimerContext
    {
        public nint Version;
        public nint Info;
        public nint Retain;
        public nint Release;
        public nint Description;
    }

    [LibraryImport(CoreFoundation)]
    private static unsafe partial nint CFRunLoopTimerCreate(nint allocator, double time, double interval, nuint flags, nint order, delegate* unmanaged<nint, nint, void> action, TimerContext* context);

    [LibraryImport(CoreFoundation)]
    private static partial void CFRunLoopAddTimer(nint loop, nint timer, nint mode);

    [LibraryImport(CoreFoundation)]
    private static partial nint CFRunLoopGetMain();

    [LibraryImport(CoreFoundation)]
    private static partial int CFRunLoopRunInMode(nint mode, double seconds, byte returnsAfterOne);

    [LibraryImport(CoreFoundation)]
    private static partial nint CFRunLoopCopyCurrentMode(nint loop);

    [LibraryImport(CoreFoundation)]
    private static partial double CFAbsoluteTimeGetCurrent();
}

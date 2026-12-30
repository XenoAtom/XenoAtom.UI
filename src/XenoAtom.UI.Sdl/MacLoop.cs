// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// Gives the windows their turns while a menu of macOS is open. AppKit then runs a loop of its own inside of one event, and SDL does not come back until the menu closes. That
/// is also so for the menu of the application, which each application has.
/// </summary>
/// <remarks>
/// AppKit tells when it begins and ends. In between, a wake of the window thread and the time of the next frame go to the run loop of the thread, which also the loop of AppKit
/// runs. Nothing is there to run while no menu is open, or while nothing changes.
/// </remarks>
[SupportedOSPlatform("macos")]
internal sealed unsafe partial class MacLoop : IDisposable
{
    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    // When a timer of the run loop never fires, on its clock.
    private const double Never = 1e10;

    // The callbacks of the system cannot have an object of .NET. There is one main thread in a process.
    private static MacLoop? s_current;

    private readonly Func<TimeSpan?> _turn;
    private readonly Action _wake;
    private readonly nint _loop;
    private readonly nint _source;
    private readonly nint _timer;
    private nint _menu;
    private volatile bool _isRunning;

    /// <param name="turn">Does what the window thread has to do, and gets how long it can wait then, or <see langword="null"/> when nothing is planned.</param>
    /// <param name="wake">Wakes the window thread in its own loop.</param>
    public MacLoop(Func<TimeSpan?> turn, Action wake)
    {
        (_turn, _wake, s_current) = (turn, wake, this);
        _loop = CFRunLoopGetMain();
        var context = new SourceContext { Perform = &OnSource };
        _source = CFRunLoopSourceCreate(0, 0, &context);
        _timer = CFRunLoopTimerCreate(0, Never, Never, 0, 0, &OnTimer, 0);

        // The run loop compares the pointer of the name, and not its text.
        var modes = Marshal.ReadIntPtr(NativeLibrary.GetExport(NativeLibrary.Load(CoreFoundation), "kCFRunLoopCommonModes"));
        CFRunLoopAddSource(_loop, _source, modes);
        CFRunLoopAddTimer(_loop, _timer, modes);
        Listen("NSMenuDidBeginTrackingNotification", &OnBegin);
        Listen("NSMenuDidEndTrackingNotification", &OnEnd);
    }

    /// <summary>Gets whether a menu is open, so that a wake goes to <see cref="Wake"/>. Any thread can ask.</summary>
    public bool IsRunning => _isRunning;

    /// <summary>Gets or sets whether a menu was open since the window thread was in its own loop the last time.</summary>
    public bool HasRun { get; set; }

    /// <summary>Asks for a turn. Any thread can call it.</summary>
    public void Wake()
    {
        CFRunLoopSourceSignal(_source);
        CFRunLoopWakeUp(_loop);
    }

    /// <summary>Closes the menu, because the window thread has to go back to its own loop.</summary>
    public void Close() => objc_msgSend(_menu, sel_registerName("cancelTracking"));

    public void Dispose()
    {
        _isRunning = false;
        s_current = ReferenceEquals(s_current, this) ? null : s_current;
        CFNotificationCenterRemoveEveryObserver(CFNotificationCenterGetLocalCenter(), _source);
        CFRunLoopSourceInvalidate(_source);
        CFRunLoopTimerInvalidate(_timer);
        CFRelease(_source);
        CFRelease(_timer);
    }

    private void Begin(nint menu)
    {
        (_menu, HasRun, _isRunning) = (menu, true, true);

        // What was asked for before this went to the other loop.
        Wake();
    }

    private void End()
    {
        _isRunning = false;
        CFRunLoopTimerSetNextFireDate(_timer, Never);

        // The same the other way.
        _wake();
    }

    private void Turn()
    {
        if (_isRunning && _turn() is { } rest)
        {
            CFRunLoopTimerSetNextFireDate(_timer, CFAbsoluteTimeGetCurrent() + rest.TotalSeconds);
        }
    }

    private void Listen(string name, delegate* unmanaged<nint, nint, nint, nint, nint, void> action)
    {
        const nint DeliverImmediately = 4;
        const uint Utf8 = 0x08000100;
        var text = CFStringCreateWithCString(0, name, Utf8);

        // The source is only what the observer is found by again.
        CFNotificationCenterAddObserver(CFNotificationCenterGetLocalCenter(), _source, action, text, 0, DeliverImmediately);
        CFRelease(text);
    }

    [UnmanagedCallersOnly]
    private static void OnSource(nint info) => s_current?.Turn();

    [UnmanagedCallersOnly]
    private static void OnTimer(nint timer, nint info) => s_current?.Turn();

    [UnmanagedCallersOnly]
    private static void OnBegin(nint center, nint observer, nint name, nint menu, nint info) => s_current?.Begin(menu);

    [UnmanagedCallersOnly]
    private static void OnEnd(nint center, nint observer, nint name, nint menu, nint info) => s_current?.End();

    [StructLayout(LayoutKind.Sequential)]
    private struct SourceContext
    {
        public nint Version;
        public nint Info;
        public nint Retain;
        public nint Release;
        public nint Description;
        public nint Equal;
        public nint Hash;
        public nint Schedule;
        public nint Cancel;
        public delegate* unmanaged<nint, void> Perform;
    }

    [LibraryImport(CoreFoundation)]
    private static partial nint CFRunLoopGetMain();

    [LibraryImport(CoreFoundation)]
    private static partial void CFRunLoopWakeUp(nint loop);

    [LibraryImport(CoreFoundation)]
    private static partial nint CFRunLoopSourceCreate(nint allocator, nint order, SourceContext* context);

    [LibraryImport(CoreFoundation)]
    private static partial void CFRunLoopSourceSignal(nint source);

    [LibraryImport(CoreFoundation)]
    private static partial void CFRunLoopSourceInvalidate(nint source);

    [LibraryImport(CoreFoundation)]
    private static partial void CFRunLoopAddSource(nint loop, nint source, nint mode);

    [LibraryImport(CoreFoundation)]
    private static partial nint CFRunLoopTimerCreate(nint allocator, double time, double interval, nuint flags, nint order, delegate* unmanaged<nint, nint, void> action, nint context);

    [LibraryImport(CoreFoundation)]
    private static partial void CFRunLoopTimerSetNextFireDate(nint timer, double time);

    [LibraryImport(CoreFoundation)]
    private static partial void CFRunLoopTimerInvalidate(nint timer);

    [LibraryImport(CoreFoundation)]
    private static partial void CFRunLoopAddTimer(nint loop, nint timer, nint mode);

    [LibraryImport(CoreFoundation)]
    private static partial double CFAbsoluteTimeGetCurrent();

    [LibraryImport(CoreFoundation)]
    private static partial nint CFNotificationCenterGetLocalCenter();

    [LibraryImport(CoreFoundation)]
    private static partial void CFNotificationCenterAddObserver(
        nint center, nint observer, delegate* unmanaged<nint, nint, nint, nint, nint, void> action, nint name, nint sender, nint suspension);

    [LibraryImport(CoreFoundation)]
    private static partial void CFNotificationCenterRemoveEveryObserver(nint center, nint observer);

    [LibraryImport(CoreFoundation, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint CFStringCreateWithCString(nint allocator, string text, uint encoding);

    [LibraryImport(CoreFoundation)]
    private static partial void CFRelease(nint value);

    [LibraryImport("/usr/lib/libobjc.A.dylib")]
    private static partial nint objc_msgSend(nint target, nint selector);

    [LibraryImport("/usr/lib/libobjc.A.dylib", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);
}

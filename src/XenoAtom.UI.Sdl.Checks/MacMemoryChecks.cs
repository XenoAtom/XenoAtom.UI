// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>A window that has closed is gone from the memory of macOS too, with its layers and the pictures in them.</summary>
internal static partial class MacMemoryChecks
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";
    private const string CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("closed windows", LeavesNoClosedWindow)];

    private static void LeavesNoClosedWindow(CheckOptions options)
    {
        if (!OperatingSystem.IsMacOS())
        {
            throw new CheckSkippedException("Only macOS can say whether a window is still in memory.");
        }

        if (CGDisplayIsAsleep(CGMainDisplayID()))
        {
            LeaveAnimationsOut();
        }

        CheckRun.Start(options, () => new Window("First") { Width = 320, Height = 160, Content = "First" }, async (run, window) =>
        {
            var closed = new List<(string Name, nint Place)>();
            for (var i = 0; i < 3; i++)
            {
                await OpenAndClose("a window", new Window("Second") { Width = 200, Height = 100, Content = "Second" });
                await OpenAndClose("one with a title of its own", new Window("Title") { Width = 200, Height = 100, TitleBar = new TitleBar { Content = new Button("Menu") } });
                await OpenAndClose("one of another", new Window("Question") { Width = 200, Height = 100, Owner = window, IsModal = true, Content = "Question" });
            }

            var start = Environment.TickCount64;
            string[] left;
            do
            {
                await Task.Delay(100);
                left = await run.Platform.Do(() => closed.Where(static item => IsThere(item.Place)).Select(static item => item.Name).ToArray());
            }
            while (left.Length > 0 && Environment.TickCount64 - start < 5000);

            CheckRun.IsTrue(left.Length == 0, $"{left.Length} of {closed.Count} closed windows are still in memory: {string.Join(", ", left)}.");

            async Task OpenAndClose(string name, Window other)
            {
                Application.Current.Show(other);
                await run.Until(() => run.Platform.GetFrames(other) > 0);
                await run.Settle();
                var handle = run.Platform.Get(other).Inner.NativeWindow;
                closed.Add((name, await run.Platform.Do(() => Watch(handle))));
                run.User.Close(other);
                await run.Until(() => other.Application is null);
            }
        });
    }

    /// <summary>
    /// macOS keeps a window until its animation has ended, and while the display sleeps none does. This is a default of this process alone: the settings of the user stay as they are.
    /// </summary>
    private static void LeaveAnimationsOut()
    {
        using var pool = new MacPool();
        var name = objc_msgSend(objc_getClass("NSString"), sel_registerName("stringWithUTF8String:"), "NSAutomaticWindowAnimationsEnabled");
        var no = objc_msgSend(objc_getClass("NSNumber"), sel_registerName("numberWithBool:"), 0, 0);
        var values = objc_msgSend(objc_getClass("NSDictionary"), sel_registerName("dictionaryWithObject:forKey:"), no, name);
        objc_msgSend(objc_msgSend(objc_getClass("NSUserDefaults"), sel_registerName("standardUserDefaults"), 0, 0), sel_registerName("registerDefaults:"), values, 0);
    }

    // A weak reference of Objective-C, which is 0 when its object is gone.
    private static nint Watch(SDL_Window window)
    {
        var place = Marshal.AllocHGlobal(nint.Size);
        objc_initWeak(place, SdlWindow.FindPointer(window, SDL_PROP_WINDOW_COCOA_WINDOW_POINTER));
        return place;
    }

    private static bool IsThere(nint place)
    {
        var window = objc_loadWeakRetained(place);
        objc_release(window);
        return window != 0;
    }

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_getClass(string name);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport(ObjC)]
    private static partial nint objc_msgSend(nint target, nint selector, nint first, nint second);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_msgSend(nint target, nint selector, string text);

    [LibraryImport(ObjC)]
    private static partial nint objc_initWeak(nint place, nint value);

    [LibraryImport(ObjC)]
    private static partial nint objc_loadWeakRetained(nint place);

    [LibraryImport(ObjC)]
    private static partial void objc_release(nint value);

    [LibraryImport(CoreGraphics)]
    private static partial uint CGMainDisplayID();

    [LibraryImport(CoreGraphics)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CGDisplayIsAsleep(uint display);
}

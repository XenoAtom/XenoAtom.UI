// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>What wakes the window thread.</summary>
internal static partial class WakeChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("dead-window", SurvivesAnEventToADeadWindow)];

    /// <summary>SDL wakes its thread like this, and the window can be gone when the event arrives. Without a handler, Xlib ends the program here.</summary>
    private static void SurvivesAnEventToADeadWindow(CheckOptions options)
    {
        CheckRun.Start(options, () => new Window("Wakes") { Width = 160, Height = 80, Content = "Wakes" }, (run, window) =>
        {
            if (run.Platform.Driver != "x11")
            {
                throw new CheckSkippedException("Only X11 answers with an error.");
            }

            var display = XOpenDisplay(null);
            CheckRun.IsTrue(display != 0);
            var e = new ClientMessage { Type = 33, Format = 8 };
            CheckRun.IsTrue(XSendEvent(display, new CULong(0x1FFFFFFF), 0, default, ref e) != 0);
            _ = XSync(display, 0);
            _ = XCloseDisplay(display);
            return run.ShowsItsScene(window);
        });
    }

    [LibraryImport("libX11.so.6", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint XOpenDisplay(string? name);

    [LibraryImport("libX11.so.6")]
    private static partial int XSendEvent(nint display, CULong window, int propagate, CLong mask, ref ClientMessage e);

    [LibraryImport("libX11.so.6")]
    private static partial int XSync(nint display, int discard);

    [LibraryImport("libX11.so.6")]
    private static partial int XCloseDisplay(nint display);

    /// <summary>The start of <c>XClientMessageEvent</c>, in the room of <c>XEvent</c>.</summary>
    [StructLayout(LayoutKind.Sequential, Size = 192)]
    private struct ClientMessage
    {
        public int Type;
        public CULong Serial;
        public int IsSent;
        public nint Display;
        public CULong Window;
        public CULong MessageType;
        public int Format;
    }
}

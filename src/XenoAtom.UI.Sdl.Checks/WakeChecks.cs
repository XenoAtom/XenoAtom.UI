// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>What wakes the window thread.</summary>
internal static partial class WakeChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("dead-window", SurvivesAnEventToADeadWindow), ("modal-wake", WakesBesideAModalWindow)];

    /// <summary>The window thread hears of everything while a modal window is open, also of what comes in the moment in which it goes to sleep.</summary>
    private static void WakesBesideAModalWindow(CheckOptions options)
    {
        CheckRun.Start(options, () => new Window("First") { Width = 320, Height = 160, Content = "First" }, async (run, window) =>
        {
            var question = new Window("Question") { Width = 200, Height = 100, Owner = window, IsModal = true, Content = "Question" };
            Application.Current.Show(question);
            await run.Until(() => run.Platform.GetFrames(question) > 0);
            await run.Settle();
            for (var i = 0; i < 20_000; i++)
            {
                // Each time a little later after the last answer, when the thread is on its way to sleep.
                Thread.SpinWait(i % 500);
                var answer = run.Platform.Do(() => true);
                CheckRun.IsTrue(await Task.WhenAny(answer, Task.Delay(5000)) == answer, $"The window thread has heard of number {i}.");
            }

            run.User.Close(question);
            await run.Until(() => question.Application is null);
        });
    }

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

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.Reactive;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>
/// A window that another one of the same app covers completely. A compositor of Wayland asks it for no more frames, and a driver for Vulkan can wait for that without an end.
/// All windows share the thread that would wait.
/// </summary>
internal static class CoveredChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("covered-window", Covers)];

    private static void Covers(CheckOptions options)
    {
        var count = new State<int>(0);
        var busy = new ProgressBar { Name = "Copying", Value = 0 };
        var below = new VStack(new TextBlock(() => string.Create(CultureInfo.InvariantCulture, $"Below {count.Value}")), busy) { Padding = new InsetsF64(20), Spacing = 10 };
        CheckRun.Start(options, () => new Window("Below") { Width = 400, Height = 300, Content = below }, async (run, window) =>
        {
            if (!OperatingSystem.IsLinux() || run.User is not WaylandUser)
            {
                throw new CheckSkippedException("It needs eng/windows/check-wayland-user.sh, where each window opens at the same place.");
            }

            var application = Application.Current;
            var clicks = new State<int>(0);
            var button = new Button("Count").Click(() => clicks.Value++);
            var above = new Window("Above") { Width = 500, Height = 400, Content = new VStack(button, new TextBlock(() => string.Create(CultureInfo.InvariantCulture, $"Clicks {clicks.Value}"))) { Padding = new InsetsF64(20) } };
            application.Show(above);
            await run.Until(() => run.Platform.GetFrames(above) > 0 && above.IsActive);
            await run.Settle();

            // Something moves in the window that nobody sees.
            busy.Value = null;
            for (var i = 1; i <= 5; i++)
            {
                count.Value = i;
                var start = Stopwatch.GetTimestamp();
                run.User.Click(button);
                await run.Until(() => clicks.Value == i);
                var frames = run.Platform.GetFrames(above);
                await run.Until(() => run.Platform.GetFrames(above) >= frames);
                CheckRun.IsTrue(Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(1), "A click in the window above does not wait for the one below.");
                await Task.Delay(100);
            }

            await run.ShowsItsScene(above);
            await run.Until(() => (window.State & WindowState.Covered) != 0);

            // Nothing is drawn for it, and nothing looks again and again whether it is still covered.
            var (shown, activity) = (run.Platform.GetFrames(window), run.Platform.Activity);
            await Task.Delay(1500);
            CheckRun.AreEqual(shown, run.Platform.GetFrames(window));
            CheckRun.AreEqual(activity, run.Platform.Activity);

            // The compositor waits for a frame with the new size, also of a window that nobody sees.
            window.Resize(new SizeF64(380, 280));
            await run.Until(() => run.Platform.Get(window).Metrics is { Size.Width: 380 } && run.Platform.GetFrames(window) == shown + 1);
            run.User.Click(button);
            await run.Until(() => clicks.Value == 6);

            above.Close();
            await run.Until(() => (window.State & WindowState.Covered) == 0 && run.Platform.GetFrames(window) > shown + 2);
            busy.Value = 1;
            count.Value = 7;
            await run.ShowsItsScene(window);

            // A window can close while it is covered.
            var closed = new Window("Closed") { Width = 300, Height = 200, Content = new ProgressBar { Name = "Copying", Value = null } };
            application.Show(closed);
            await run.Until(() => run.Platform.GetFrames(closed) > 0);
            window.Activate();
            var last = new Window("Last") { Width = 400, Height = 300, Content = new TextBlock("Last") };
            application.Show(last);
            await run.Until(() => run.Platform.GetFrames(last) > 0 && (closed.State & WindowState.Covered) != 0);
            closed.Close();
            await run.Until(() => application.Windows.Count == 2);
            await run.ShowsItsScene(last);
        });
    }
}

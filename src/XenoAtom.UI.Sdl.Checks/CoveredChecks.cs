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
            var button = default(Button)!;
            var above = await Cover();
            await run.Settle();

            // Something moves in the window that nobody sees.
            busy.Value = null;
            for (var i = 1; i <= 5; i++)
            {
                count.Value = i;
                await ClickAbove(i);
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
            await ClickAbove(6);

            // Who sees it again sees what has changed meanwhile, and at once.
            busy.Value = 1;
            count.Value = 7;
            shown = run.Platform.GetFrames(window);
            var closing = Stopwatch.GetTimestamp();
            above.Close();
            await run.Until(() => (window.State & WindowState.Covered) == 0 && run.Platform.GetFrames(window) > shown);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"         {options.Name}: seen again after {Stopwatch.GetElapsedTime(closing).TotalMilliseconds:0} ms"));
            await run.ShowsItsScene(window);

            // A popup that opens in a window that nobody sees is there with the window. It is higher than the window, so it has one of its own. Something moves in both, and the popup
            // can stay in front when another window covers its owner.
            busy.Value = null;
            above = await Cover();
            var popup = new Layer { Content = new VStack(new TextBlock("Popup"), new ProgressBar { Name = "Copying", Value = null }) { Width = 200, Height = 300 }, Anchor = busy };
            count.Value = 8;
            await run.Until(() => (window.State & WindowState.Covered) != 0);
            popup.Open(busy);
            await ClickAbove(7);
            above.Close();
            await run.Until(() => run.Platform.Get(popup) is { Frames: > 3 } && window.IsActive);
            above = await Cover();
            await Task.Delay(100);
            while (!above.IsActive)
            {
                // sway closes the popup now, and gives the focus back to its window until somebody clicks.
                run.User.Click(button);
                await Task.Delay(300);
            }

            clicks.Value = 7;
            for (var i = 8; i <= 11; i++)
            {
                count.Value = i;
                await ClickAbove(i);
            }

            popup.Close();
            await run.Until(() => run.Platform.Get(popup) is null);
            await ClickAbove(12);
            busy.Value = 1;
            above.Close();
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

            async Task<Window> Cover()
            {
                // It is beside the place of the popup.
                button = new Button("Count") { Margin = new InsetsF64(300, 0, 0, 0) }.Click(() => clicks.Value++);
                var cover = new Window("Above")
                {
                    Width = 500,
                    Height = 400,
                    Content = new VStack(button, new TextBlock(() => string.Create(CultureInfo.InvariantCulture, $"Clicks {clicks.Value}"))) { Padding = new InsetsF64(20) },
                };
                application.Show(cover);
                await run.Until(() => run.Platform.GetFrames(cover) > 0 && cover.IsActive);
                return cover;
            }

            async Task ClickAbove(int expected)
            {
                var (start, frames) = (Stopwatch.GetTimestamp(), run.Platform.GetFrames(above));
                run.User.Click(button);
                await run.Until(() => clicks.Value == expected && run.Platform.GetFrames(above) > frames);
                CheckRun.IsTrue(Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(1), "A click in the window above does not wait for the one below.");
                await Task.Delay(100);
            }
        });
    }
}

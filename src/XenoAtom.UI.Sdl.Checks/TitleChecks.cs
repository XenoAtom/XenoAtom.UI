// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>A window that draws its own title.</summary>
internal static class TitleChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("title", MovesWithItsTitle), ("title-buttons", HasButtonsThatWork), ("title-default", ComesByItself), ("title-presses", TellsAClickFromADrag), ("title-pointers", HearsPointersThatComeAndGo)];

    private static void MovesWithItsTitle(CheckOptions options)
    {
        var clicks = 0;
        var button = new Button("Menu").Click(() => clicks++);
        CheckRun.Start(options, () => new Window("Title") { Width = 320, Height = 160, TitleBar = new TitleBar { Content = button } }, async (run, window) =>
        {
            var handle = run.Platform.Get(window).Inner.NativeWindow;
            CheckRun.IsTrue((window.Application!.Features & PlatformFeatures.WindowParts) != 0);
            CheckRun.AreEqual(new SizeF64(320, 160), window.Size);
            await run.ShowsItsScene(window);
            var isMac = OperatingSystem.IsMacOS();
            CheckRun.AreEqual(isMac, window.SystemButtons.Width > 0, $"SystemButtons {window.SystemButtons}");
            var borders = await run.Platform.Do(() =>
            {
                SDL_GetWindowBordersSize(handle, out var top, out var left, out var bottom, out var right);
                return (top, left, bottom, right);
            });
            CheckRun.AreEqual((0, 0, 0, 0), borders);
            CheckRun.IsTrue(button.GetPositionInWindow().X >= window.SystemButtons.Right);
            CheckRun.IsTrue(run.User.ReachesContent(window, RealUser.GetCenter(button)));
            CheckRun.IsTrue(!isMac || !run.User.ReachesContent(window, new PointF64(18, 14)), "The system takes its own buttons.");
            Console.WriteLine($"         title: the system has its buttons at {window.SystemButtons}.");
            if (!run.User.CanActivate)
            {
                return;
            }

            run.User.Click(button);
            await run.Until(() => clicks == 1);
            if (run.Platform.Driver == "wayland")
            {
                throw new CheckSkippedException("Nobody knows with Wayland where a window is, so title-presses and size drag it there.");
            }

            if (run.User is MacUser user)
            {
                await PressesATitleOfAMac(run, window, user, button);
                return;
            }

            // The window follows the pointer at its title.
            var before = await GetPlace();
            await Drag(new PointF64(135, 15), new PointF64(195, 55));
            await run.Until(() => GetPlace().Result != before);
            await run.Settle();
            var after = await GetPlace();
            CheckRun.IsTrue(Math.Abs(after.X - before.X - 60) <= 10 && Math.Abs(after.Y - before.Y - 40) <= 10, $"from {before} to {after}");
            CheckRun.AreEqual(1, clicks);

            // And its size at the corner.
            await Drag(new PointF64(318, 158), new PointF64(378, 198));
            await run.Until(() => window.Size.Width > 340);
            await run.ShowsItsScene(window);

            Task<(int X, int Y)> GetPlace() => run.Platform.Do(() =>
            {
                SDL_GetWindowPosition(handle, out var x, out var y);
                return (x, y);
            });

            async Task Drag(PointF64 from, PointF64 to)
            {
                // The window moves meanwhile, so the way is one on the screen.
                var (x, y) = await GetPlace();
                run.User.Move(window, from);
                run.User.Press(PointerButton.Left);
                for (var i = 1; i <= 10; i++)
                {
                    run.User.MoveOnScreen(x + (int)(from.X + ((to.X - from.X) * i / 10)), y + (int)(from.Y + ((to.Y - from.Y) * i / 10)));
                    await Task.Delay(20);
                }

                run.User.Release(PointerButton.Left);
            }
        });
    }

    /// <summary>AppKit takes a press on the title for itself when the pointer has come over it before, and the application hears of it all the same.</summary>
    private static async Task PressesATitleOfAMac(CheckRun run, Window window, MacUser user, Button button)
    {
        var menu = new Menu(new MenuItem("One", static () => { }));
        menu.Open(button);
        await run.Until(() => window.Layers.Count == 1);
        await run.Settle();
        var title = new PointF64(250, 15);
        user.Click(window, title);
        await run.Until(() => window.Layers.Count == 0);

        // The system does what the user has chosen, which is to make the window large if they have chosen nothing.
        if (await run.Platform.Do(() => MacFrame.IsDoubleClickFor("Minimize") || MacFrame.IsDoubleClickFor("None")))
        {
            return;
        }

        await Task.Delay(600);
        user.Click(window, title);
        user.Click(PointerButton.Left);
        await run.Until(() => (window.State & WindowState.Maximized) != 0);
        await run.Settle();
        CheckRun.IsTrue((window.State & WindowState.Maximized) != 0, "It stays large.");
    }

    private static void HasButtonsThatWork(CheckOptions options)
    {
        var closing = 0;
        var bar = new TitleBar { Subtitle = "Check" };
        CheckRun.Start(options, () =>
        {
            var window = new Window("Title") { Width = 320, Height = 160, TitleBar = bar };
            window.Closing += e =>
            {
                closing++;
                e.IsCanceled = closing == 1;
                return default;
            };
            return window;
        }, async (run, window) =>
        {
            var (minimize, maximize, close) = (bar.Buttons[0], bar.Buttons[1], bar.Buttons[2]);
            CheckRun.AreEqual(!bar.HasSystemButtons, close.IsVisible);
            await run.ShowsItsScene(window);
            if (bar.HasSystemButtons)
            {
                // They are on the line of the title.
                CheckRun.IsTrue(Math.Abs(window.SystemButtons.Center.Y - (bar.TitlePart.Position.Y + (bar.TitlePart.Size.Height / 2))) <= 1);
                CheckRun.IsTrue(bar.TitlePart.Position.X >= window.SystemButtons.Right);
                return;
            }

            if (!run.User.CanActivate)
            {
                return;
            }

            var size = window.Size;
            run.User.Click(maximize);
            await run.Until(() => (window.State & WindowState.Maximized) != 0 && window.Size.Width > size.Width);
            await run.ShowsItsScene(window);
            CheckRun.IsTrue(maximize.IsRestoring);
            run.User.Click(maximize);
            await run.Until(() => (window.State & WindowState.Maximized) == 0 && window.Size == size);
            await run.ShowsItsScene(window);
            run.User.Click(minimize);
            await run.Until(() => (window.State & WindowState.Hidden) != 0);
            if (run.User.CanRestore)
            {
                window.State = WindowState.None;
                await run.Until(() => run.Platform.Do(() => !run.Platform.Get(window).Inner.IsHidden).Result);
                await run.ShowsItsScene(window);
                run.User.Click(close);
                await run.Until(() => closing == 1);
                CheckRun.IsTrue(window.Application is not null, "The app has said no.");
            }
        });
    }

    /// <summary>A window about whose title the application says nothing, and one with the title of the system.</summary>
    private static void ComesByItself(CheckOptions options)
    {
        CheckRun.Start(options, () => new Window("Default") { Width = 320, Height = 160, Content = new Button("Go") }, async (run, window) =>
        {
            CheckRun.AreEqual(new SizeF64(320, 160), window.Size);
            CheckRun.IsTrue(window.TitleBar is { IsVisible: true });
            await run.ShowsItsScene(window);
            var native = run.Platform.Get(window).Inner;
            CheckRun.AreEqual(0L, await run.Platform.Do(() =>
            {
                // The first call of each binds the functions of SDL.
                native.GetMetrics();
                native.TellPress(surface: 1, time: 0, seat: 0, isDown: true);
                var start = GC.GetAllocatedBytesForCurrentThread();
                for (var i = 0; i < 100; i++)
                {
                    native.GetMetrics();

                    // As Wayland tells each press, here one of another window.
                    native.TellPress(surface: 1, time: 0, seat: 0, isDown: true);
                }

                return GC.GetAllocatedBytesForCurrentThread() - start;
            }));
            var other = new Window("System") { Width = 200, Height = 100, FrameKind = WindowFrameKind.System, Content = "Below the title of the system" };
            Application.Current.Show(other);
            await run.Until(() => run.Platform.GetFrames(other) > 0);
            CheckRun.IsTrue(other.TitleBar is null);
            CheckRun.AreEqual(new SizeF64(200, 100), other.Size);
            await run.ShowsItsScene(other);
            other.Close();
            await run.Settle();
            if (!run.User.CanActivate)
            {
                return;
            }

            if (OperatingSystem.IsMacOS())
            {
                // The keyboard goes to the window that is left. Another system decides itself.
                await run.Until(() => window.IsActive);
            }

            // One press moves nothing and changes nothing. Two make the window large, and two bring it back.
            if (OperatingSystem.IsMacOS() && (MacFrame.IsDoubleClickFor("None") || MacFrame.IsDoubleClickFor("Minimize")))
            {
                // The user of this computer has chosen something else for two clicks.
                return;
            }

            var (size, state) = (window.Size, window.State);
            var title = new PointF64(150, 15);
            run.User.Click(window, title);
            await run.Settle();
            await Task.Delay(600);
            CheckRun.AreEqual(size, window.Size);
            CheckRun.AreEqual(state, window.State);

            // The system takes a press on the title, and what closes with a press beside it closes.
            var popup = new Popup(new TextBlock("Closes"));
            popup.Open(window.Content!);
            await run.Settle();
            CheckRun.IsTrue(popup.IsOpen);
            run.User.Click(window, title);
            await run.Until(() => !popup.IsOpen);
            CheckRun.AreEqual(size, window.Size);
            if (!OperatingSystem.IsMacOS())
            {
                // The right button is for the menu of the system, and the application does not hear of it. The menu opens to the right, and a click beside it closes it.
                var watched = run.Platform.Get(window);
                run.User.Move(window, title);
                run.User.Click(PointerButton.Right);
                await run.Settle();
                CheckRun.IsTrue(!watched.Inputs.Any(static input => input.Button == PointerButton.Right));
                CheckRun.AreEqual(size, window.Size);
                run.User.Click(window, new PointF64(60, 130));
                await run.Settle();
            }

            await Task.Delay(600);
            await ClickTwice();
            await run.Until(() => (window.State & WindowState.Maximized) != 0 && window.Size.Width > size.Width);
            await run.ShowsItsScene(window);
            await Task.Delay(600);
            await ClickTwice();
            await run.Until(() => (window.State & WindowState.Maximized) == 0 && window.Size == size);
            if (run.Platform.Driver != "wayland")
            {
                // labwc 0.7 brings it back already at the first press, and puts it below the pointer. So nobody knows its place now.
                await run.ShowsItsScene(window);
            }

            async Task ClickTwice()
            {
                run.User.Click(window, title);
                await Task.Delay(100);
                run.User.Click(PointerButton.Left);
            }
        });
    }

    /// <summary>A double click while the window thread is busy, and a click with a drag after it, which is none.</summary>
    private static void TellsAClickFromADrag(CheckOptions options)
    {
        CheckRun.Start(options, () => new Window("Presses") { Width = 320, Height = 160, Content = new Button("Go") }, async (run, window) =>
        {
            if (!run.User.CanActivate || OperatingSystem.IsMacOS())
            {
                throw new CheckSkippedException($"No program can play the user with {run.Platform.Driver}.");
            }

            var title = new PointF64(150, 15);
            var isWayland = run.Platform.Driver == "wayland";
            if (isWayland)
            {
                // SDL reads the end of the first press and the second one together. An X server tells only whether the button is down now, so it is left out there.
                run.User.Move(window, title);
                run.User.Press(PointerButton.Left);
                await Task.Delay(50);
                var isBusy = run.Platform.Do(static () =>
                {
                    Thread.Sleep(200);
                    return true;
                });
                await Task.Delay(50);
                run.User.Release(PointerButton.Left);
                await Task.Delay(50);
                run.User.Press(PointerButton.Left);
                await isBusy;
                run.User.Release(PointerButton.Left);
                await run.Until(() => (window.State & WindowState.Maximized) != 0);
                window.State = WindowState.None;
                await run.Until(() => (window.State & WindowState.Maximized) == 0);
                await run.Settle();
            }

            // The window goes with the pointer, which so comes back at the same place in it.
            var (x, y) = await run.FindOnScreen(window);
            await Task.Delay(600);
            run.User.Click(window, title);
            await Task.Delay(100);
            run.User.Press(PointerButton.Left);
            for (var i = 1; i <= 20; i++)
            {
                run.User.MoveOnScreen(x + (int)title.X + (i * 4), y + (int)title.Y + (i * 3));
                await Task.Delay(20);
            }

            run.User.Release(PointerButton.Left);
            await run.Settle();
            CheckRun.IsTrue((window.State & WindowState.Maximized) == 0);
        });
    }

    /// <summary>Somebody takes the mouse away and connects it again, while the application runs.</summary>
    private static void HearsPointersThatComeAndGo(CheckOptions options)
    {
        CheckRun.Start(options, () => new Window("Pointers") { Width = 320, Height = 160, Content = new Button("Go") }, async (run, window) =>
        {
            if (!OperatingSystem.IsLinux() || run.User is not WaylandUser user)
            {
                throw new CheckSkippedException("Only a compositor of wlroots has a pointer that can go.");
            }

            CheckRun.IsTrue((window.Application!.Features & PlatformFeatures.SilentTitle) == 0);
            var watched = run.Platform.Get(window);
            for (var i = 1; i <= 5; i++)
            {
                CheckRun.IsTrue(run.Platform.Inner.HearsPointer);
                user.HasPointer = false;
                await run.Settle();
                if (run.Platform.Inner.HearsPointer)
                {
                    throw new CheckSkippedException("This compositor says that it has a pointer also without a mouse. sway does not.");
                }

                user.HasPointer = true;
                await run.Settle();
                user.Click(window, new PointF64(150, 15));
                await run.Until(() => watched.Inputs.Count(static input => input.Kind == InputEventKind.PointerPressed) == i);

                // Too late for a second click.
                await Task.Delay(600);
                CheckRun.IsTrue((window.State & WindowState.Maximized) == 0);
            }

            // One that goes while its button is down.
            user.Press(PointerButton.Left);
            user.HasPointer = false;
            await run.Settle();
            user.HasPointer = true;
            await run.Settle();
            user.Click(window.Content!);
            await run.Settle();
        });
    }
}

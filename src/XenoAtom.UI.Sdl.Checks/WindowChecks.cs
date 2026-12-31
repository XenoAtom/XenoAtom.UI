// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Reactive;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>What a window has to do on each window system.</summary>
internal static class WindowChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } =
    [
        ("frames", ShowsFrames),
        ("pointer", TakesThePointer),
        ("keys", TakesKeysAndText),
        ("size", FollowsItsSize),
        ("scale", KeepsItsSizeWithAnotherScale),
        ("scale-maximized", KeepsItsSizeWhileItIsMaximized),
        ("content", IsAsLargeAsItsContent),
        ("sizes", FollowsManySizes),
        ("states", ChangesItsState),
        ("hidden-maximized", ChangesWhileItIsHiddenAndMaximized),
        ("maximized-while-hidden", ChangesAfterItWasMaximizedWhileHidden),
        ("states-at-random", ChangesAtRandom),
        ("windows", OpensSeveral),
    ];

    private static void ShowsFrames(CheckOptions options)
    {
        var text = new State<string>("one");
        CheckRun.Start(options, () => new Window("Frames") { Width = 320, Height = 160, Content = new VStack(new TextBlock(() => text.Value), new Button("Go")).Padding(16) }, async (run, window) =>
        {
            CheckRun.AreEqual(new SizeF64(320, 160), window.Size);
            await run.ShowsItsScene(window);
            var frames = run.Platform.GetFrames(window);
            text.Value = "another text";
            await run.Until(() => run.Platform.GetFrames(window) > frames);
            await run.ShowsItsScene(window);

            // Nothing happens, so nothing is drawn.
            frames = run.Platform.GetFrames(window);
            await Task.Delay(300);
            CheckRun.AreEqual(frames, run.Platform.GetFrames(window));
        });
    }

    private static void TakesThePointer(CheckOptions options)
    {
        var clicks = 0;
        var button = new Button("Go").Click(() => clicks++);
        CheckRun.Start(options, () => new Window("Pointer") { Width = 320, Height = 160, Content = new VStack(button).Padding(16) }, async (run, window) =>
        {
            var watched = run.Platform.Get(window);
            run.User.Move(window, RealUser.GetCenter(button));
            await run.Until(() => button.IsHovered);
            await run.ShowsItsScene(window);
            run.User.Click(button);
            await run.Until(() => clicks == 1);
            var last = watched.Inputs.Last();
            CheckRun.IsTrue(!last.IsFromProgram);
            CheckRun.IsTrue(Math.Abs(last.Position.X - RealUser.GetCenter(button).X) <= 1);
            CheckRun.IsTrue(last.Time <= ApplicationInfo.GetTime(TimeProvider.System));
            run.User.Move(window, new PointF64(300, 140));
            await run.Until(() => !button.IsHovered);
            run.User.Wheel(2);
            await run.Until(() => watched.Inputs.Any(static input => input.Kind == InputEventKind.PointerScrolled));

            // The direction depends on a setting of the user on a Mac.
            CheckRun.IsTrue(watched.Inputs.First(static input => input.Kind == InputEventKind.PointerScrolled).Scroll.Y != 0);
        });
    }

    private static void TakesKeysAndText(CheckOptions options)
    {
        var clicks = 0;
        SeenWatch? seen = null;
        var isAnswered = false;
        var button = new Button("Go").Click(() =>
        {
            clicks++;
            isAnswered = seen!.IsAnsweredByPerson(TimeSpan.FromSeconds(0.2));
        });
        CheckRun.Start(options, () => new Window("Keys") { Width = 320, Height = 160, Content = new VStack(button).Padding(16) }, async (run, window) =>
        {
            seen = window.WatchSeen();
            var watched = run.Platform.Get(window);
            if (!run.User.CanActivate)
            {
                throw new CheckSkippedException("No window can be active now.");
            }

            window.Activate();
            await run.Until(() => window.IsActive);
            run.User.Type(Key.Tab);
            await run.Until(() => button.IsFocused);

            // Longer than the answer needs: the system tells the time of a key in whole milliseconds, so it can be a little before the time of this clock.
            await run.Until(() => seen.SeenTime >= TimeSpan.FromSeconds(0.25));
            CheckRun.IsTrue(!isAnswered);
            run.User.Type(Key.Enter);
            await run.Until(() => clicks == 1);
            CheckRun.IsTrue(isAnswered);

            // The next content was not there long enough for an answer.
            button.Content = new TextBlock("Another one");
            await run.Until(() => seen.SeenTime < TimeSpan.FromSeconds(0.1));
            button.Press();
            CheckRun.IsTrue(clicks == 2 && !isAnswered);
            CheckRun.AreEqual(PhysicalKey.Enter, watched.Inputs.Last(static input => input.Kind == InputEventKind.KeyDown).PhysicalKey);

            // Text comes only when something takes it.
            run.User.Type(Key.A);
            await run.Until(() => watched.Inputs.Any(static input => input.Key == Key.A));
            CheckRun.IsTrue(watched.Texts.IsEmpty);
            await run.Platform.Do(() =>
            {
                watched.SetTextInput(new TextInputRequest { Area = RectF64.FromSize(16, 100, 200, 20) });
                return true;
            });
            run.User.Type(Key.S);
            await run.Until(() => watched.Texts.Any(static text => text is { Kind: TextInputEventKind.Commit, Text: "s" }));
        });
    }

    private static void FollowsItsSize(CheckOptions options)
        => CheckRun.Start(options, () => new Window("Size") { Width = 320, Height = 160, MinWidth = 200, MinHeight = 100, Content = new Plate(new Button("Go")) }, async (run, window) =>
        {
            foreach (var size in new[] { new SizeF64(480, 300), new SizeF64(250, 120), new SizeF64(640, 400) })
            {
                run.User.Resize(window, size);
                await run.Until(() => window.Size == size, $"{size}");
                await run.ShowsItsScene(window);
            }

            // SDL and the window managers keep the limit, or a program such as this one can go below it.
            run.User.Resize(window, new SizeF64(100, 50));
            await run.Settle();
            await run.ShowsItsScene(window);
        });

    private static void KeepsItsSizeWithAnotherScale(CheckOptions options)
    {
        var clicks = 0;
        var button = new Button("Go").Click(() => clicks++);
        CheckRun.Start(options, () => new Window("Scale") { Width = 320, Height = 160, MinWidth = 300, MinHeight = 150, Content = new VStack(button).Padding(60) }, async (run, window) =>
        {
            foreach (var scale in new[] { 1.25, 2, 1 })
            {
                run.User.SetScale(scale);
                await run.Until(() => window.Scale == scale, $"{scale}");
                await run.Until(() => window.Size == new SizeF64(320, 160), $"{scale}: {window.Size}");
                await run.ShowsItsScene(window);
                var before = clicks;
                run.User.Click(button);
                await run.Until(() => clicks == before + 1);
            }
        });
    }

    private static void KeepsItsSizeWhileItIsMaximized(CheckOptions options)
        => CheckRun.Start(options, () => new Window("Scale") { Width = 320, Height = 160, Content = "Maximized" }, async (run, window) =>
        {
            var size = window.Size;
            foreach (var scale in new[] { 2.0, 1 })
            {
                window.State = WindowState.Maximized;
                await run.Until(() => (window.State & WindowState.Maximized) != 0 && window.Size.Width > size.Width);
                run.User.SetScale(scale);
                await run.Until(() => window.Scale == scale, $"{scale}");
                await run.Settle();
                window.State = WindowState.None;
                await run.Until(() => window.Size == size, $"{scale}: {window.Size}");
                await run.ShowsItsScene(window);
            }
        });

    private static void IsAsLargeAsItsContent(CheckOptions options)
    {
        var text = new State<string>("one");
        CheckRun.Start(options, () => new Window("Content") { SizeToContent = true, Content = new VStack(new TextBlock(() => text.Value), new Button("Go")).Padding(40) }, async (run, window) =>
        {
            var first = window.Size;
            await run.ShowsItsScene(window);
            CheckRun.AreEqual(first, run.Platform.Get(window).FirstFrame, "The size of the first frame");
            text.Value = "a text that needs much more room than the one before";
            await run.Until(() => window.Size.Width > first.Width);
            await run.ShowsItsScene(window);
            text.Value = "one";
            await run.Until(() => window.Size == first);
            await run.ShowsItsScene(window);
        });
    }

    /// <summary>A window that is on the screen gets many sizes, and nobody waits until it has one before the next one comes.</summary>
    private static void FollowsManySizes(CheckOptions options)
    {
        const int count = 20;
        var size = new State<SizeF64>(new SizeF64(200, 100));
        var plate = new Plate(new Button("Go")).Width(() => size.Value.Width).Height(() => size.Value.Height);
        CheckRun.Start(options, () => new Window("Content") { SizeToContent = true, TitleBar = null, Content = plate }, async (run, window) =>
        {
            await run.ShowsItsScene(window);
            var updates = run.Platform.Get(window).Updates;
            for (var i = 1; i <= count; i++)
            {
                size.Value = GetSize(i);

                // The application asks for this size in its next turn. Nobody waits until the window has it.
                await Task.Yield();
            }

            await run.Until(() => window.Size == GetSize(count));
            await run.ShowsItsScene(window);
            CheckRun.AreEqual(GetSize(count), window.Size);

            // Not all of them have to come to the window. When it is behind, the application leaves some out.
            CheckRun.IsTrue(run.Platform.Get(window).Updates - updates is > count / 2 and <= count, "The application asks for many sizes.");
        });

        CheckRun.Start(options with { Name = $"{options.Name}-user" }, () => new Window("User") { Width = 200, Height = 100, Content = new Plate(new Button("Go")) }, async (run, window) =>
        {
            run.User.Resize(window, [.. Enumerable.Range(1, count).Select(GetSize)]);

            await run.Until(() => window.Size == GetSize(count));
            await run.ShowsItsScene(window);
            CheckRun.AreEqual(GetSize(count), window.Size);
        });

        // Larger and smaller in turn, as a list that opens and closes.
        static SizeF64 GetSize(int i) => i % 2 == 0 ? new SizeF64(200 + (i * 8), 100 + (i * 5)) : new SizeF64(480 - (i * 8), 320 - (i * 5));
    }

    /// <summary>A Wayland compositor ends an application whose window is maximized and has another size.</summary>
    private static void ChangesWhileItIsHiddenAndMaximized(CheckOptions options)
        => CheckRun.Start(options, () => new Window("Hidden") { Width = 320, Height = 160, Content = "Maximized" }, async (run, window) =>
        {
            var size = window.Size;
            window.State = WindowState.Maximized;
            await run.Until(() => (window.State & WindowState.Maximized) != 0 && window.Size.Width > size.Width);
            await run.Settle();
            var maximized = window.Size;

            window.State = WindowState.Hidden;
            await run.Until(() => run.Platform.Do(() => (SDL_GetWindowFlags(run.Platform.Get(window).Inner.NativeWindow) & SDL_WindowFlags.SDL_WINDOW_MINIMIZED) != 0).Result);
            (window.Title, window.MinWidth, window.MinHeight) = ("Another title", 200, 100);
            window.Resize(new SizeF64(400, 200));
            await run.Settle();

            // The compositor hears of a wrong size here.
            window.State = WindowState.Maximized;
            await run.Settle();
            CheckRun.AreEqual(maximized, window.Size);
            if (run.User.CanRestore)
            {
                await run.Until(() => (window.State & (WindowState.Maximized | WindowState.Hidden)) == WindowState.Maximized, $"{window.State}");
                window.State = WindowState.None;
                await run.Until(() => window.Size == size, $"{window.Size}");
                CheckRun.AreEqual((200, 100), run.Platform.Do(() => SDL_GetWindowMinimumSize(run.Platform.Get(window).Inner.NativeWindow, out var width, out var height) ? (width, height) : default).Result);
                await run.ShowsItsScene(window);
            }
        });

    /// <summary>The same when it is hidden first. SDL does not tell then that it is maximized.</summary>
    private static void ChangesAfterItWasMaximizedWhileHidden(CheckOptions options)
        => CheckRun.Start(options, () => new Window("Hidden") { Width = 320, Height = 160, Content = "Maximized" }, async (run, window) =>
        {
            await run.Settle();
            window.State = WindowState.Hidden;
            await run.Until(() => (window.State & WindowState.Hidden) != 0);
            window.State = WindowState.Maximized;
            await run.Settle();
            window.Title = "Another title";
            window.Resize(new SizeF64(400, 200));
            await run.Settle();
            window.State = WindowState.Maximized;
            await run.Settle();
            if (run.User.CanRestore)
            {
                await run.Until(() => (window.State & (WindowState.Maximized | WindowState.Hidden)) == WindowState.Maximized, $"{window.State}");
                await run.ShowsItsScene(window);
            }
        });

    /// <summary>
    /// States, sizes, limits and titles in any order, mostly before the window system has answered the one before. A Wayland compositor ends the application when one of them gives a
    /// maximized window another size. Not each one shows a hidden window again, so many windows get some steps each.
    /// </summary>
    private static void ChangesAtRandom(CheckOptions options)
        => CheckRun.Start(options, () => new Window("At random") { Width = 320, Height = 160, Content = "Any order" }, async (run, window) =>
        {
            var random = new Random(Environment.GetEnvironmentVariable("CHECK_SEED") is { Length: > 0 } seed ? int.Parse(seed, CultureInfo.InvariantCulture) : 1);
            var tells = Environment.GetEnvironmentVariable("CHECK_STEPS") is not null;

            // With X11 each step can take a tenth of a second, in which SDL waits for the window manager, and a wrong size ends nothing.
            var rounds = run.Platform.Driver == "wayland" ? 40 : 6;
            for (var round = 0; round < rounds; round++)
            {
                var other = new Window($"Window {round}") { Width = 320, Height = 160, Content = "Any order" };
                window.Application!.Show(other);
                await run.UntilFirstDrawn(() => other.Size.Width > 0);
                await Task.Delay(random.Next(60));
                for (var i = 0; i < 10; i++)
                {
                    var number = random.Next(8);
                    switch (number)
                    {
                        case 0:
                            other.State = WindowState.None;
                            break;
                        case 1 or 2:
                            other.State = WindowState.Maximized;
                            break;
                        case 3:
                            other.State = WindowState.Hidden;
                            break;
                        case 4:
                            other.Title = $"Step {i}";
                            break;
                        case 5:
                            (other.MinWidth, other.MinHeight) = (random.Next(100, 200), 100);
                            break;
                        default:
                            other.Resize(new SizeF64(random.Next(200, 900), random.Next(100, 600)));
                            break;
                    }

                    var pause = random.Next(2) == 0 ? random.Next(1, 60) : 0;
                    if (tells)
                    {
                        Console.WriteLine($"{round}.{i}: {number}, {other.State}, then {pause} ms");
                    }

                    if (pause > 0)
                    {
                        await Task.Delay(pause);
                    }
                }

                other.Close();
            }

            await run.Settle();
            await run.ShowsItsScene(window);
        });

    private static void ChangesItsState(CheckOptions options)
    {
        var measured = 0;
        var text = new State<string>("one");
        CheckRun.Start(options, () => new Window("States") { Width = 320, Height = 160, Content = new TextBlock(() => $"{text.Value} {++measured}") }, async (run, window) =>
        {
            var size = window.Size;
            window.State = WindowState.Maximized;
            await run.Until(() => window.Size.Width > size.Width);
            await run.Until(() => (window.State & WindowState.Maximized) != 0);
            await run.ShowsItsScene(window);
            window.State = WindowState.None;
            await run.Until(() => window.Size == size);

            window.State = WindowState.Hidden;
            await run.Until(() => run.Platform.Do(() => (SDL_GetWindowFlags(run.Platform.Get(window).Inner.NativeWindow) & SDL_WindowFlags.SDL_WINDOW_MINIMIZED) != 0).Result);
            await run.Settle();
            var (before, frames) = (measured, run.Platform.GetFrames(window));
            text.Value = "two";
            await Task.Delay(300);
            CheckRun.AreEqual(before, measured);
            CheckRun.AreEqual(frames, run.Platform.GetFrames(window));
            if (!run.User.CanRestore)
            {
                return;
            }

            window.State = WindowState.None;
            await run.Until(() => measured > before);
            await run.Until(() => run.Platform.GetFrames(window) > frames);
            await run.ShowsItsScene(window);

            if (!run.User.CanActivate)
            {
                // A Mac with a locked screen gives no window the whole display.
                return;
            }

            window.State = WindowState.FullScreen;
            await run.Until(() => window.Size.Width > size.Width);
            await run.ShowsItsScene(window);
            window.State = WindowState.None;
            await run.Until(() => window.Size == size);
            await run.ShowsItsScene(window);
        });
    }

    private static void OpensSeveral(CheckOptions options)
        => CheckRun.Start(options, () => new Window("First") { Width = 320, Height = 160, Content = new Button("Go") }, async (run, window) =>
        {
            var answers = new Queue<bool>([false, true]);
            var second = new Window("Second") { Width = 200, Height = 100, Owner = window, IsModal = true, Content = "Question" };
            second.Closing += e =>
            {
                e.IsCanceled = !answers.Dequeue();
                return default;
            };
            Application.Current.Show(second);
            await run.Until(() => run.Platform.GetFrames(second) > 0);
            await run.ShowsItsScene(second);
            run.User.Close(second);
            await run.Until(() => answers.Count == 1);
            await run.Settle();
            CheckRun.IsTrue(second.Application is not null);
            run.User.Close(second);
            await run.Until(() => second.Application is null);
            await run.Settle();
            run.User.Close(window);
            run.End();
            await run.Until(() => window.Application is null);
        });
}

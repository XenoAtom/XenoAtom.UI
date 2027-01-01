// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>What a click does in a window that is not the active one.</summary>
internal static class ActivationChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("click-inactive", ClicksInAnInactiveWindow), ("modal-owner", GivesTheKeyboardToTheModalWindow)];

    /// <summary>One click activates the window and presses the button, as in the other programs of the system.</summary>
    private static void ClicksInAnInactiveWindow(CheckOptions options)
    {
        var clicks = 0;
        var button = new Button("Go").Click(() => clicks++);
        CheckRun.Start(options, () => Create("First", button), async (run, window) =>
        {
            if (run.Platform.Driver is not ("windows" or "x11"))
            {
                throw new CheckSkippedException("No program can place the windows and click here.");
            }

            var other = Create("Second", new ZStack());
            window.Application!.Show(other);
            await run.UntilFirstDrawn(() => run.Platform.GetFrames(other) > 0);
            await Place(run, window, 50);
            await Place(run, other, 500);
            other.Activate();
            await run.Until(() => other.IsActive && !window.IsActive);
            run.User.Click(button);
            await run.Until(() => window.IsActive);
            await run.Until(() => clicks == 1);
        });
    }

    /// <summary>The owner of a modal window gives the keyboard on, however the user comes to it, and stays below. A window that has nothing to do with the two can be used.</summary>
    private static void GivesTheKeyboardToTheModalWindow(CheckOptions options)
    {
        var (ownClicks, otherClicks) = (0, 0);
        var ownButton = new Button("Own").Click(() => ownClicks++);
        CheckRun.Start(options, () => Create("Owner", new VStack(ownButton)), async (run, owner) =>
        {
            if (run.Platform.Driver is not ("windows" or "x11" or "cocoa"))
            {
                throw new CheckSkippedException("No program can place the windows and click here.");
            }

            if (!run.User.CanActivate)
            {
                await AsksOnce(run, owner);
                return;
            }

            var otherButton = new Button("Other").Click(() => otherClicks++);
            var other = Create("Other", new VStack(otherButton));
            var box = new TextBox();
            var question = new Window("Question") { Width = 200, Height = 100, Owner = owner, IsModal = true, Content = box };
            foreach (var next in (Window[])[other, question])
            {
                owner.Application!.Show(next);
                await run.UntilFirstDrawn(() => run.Platform.GetFrames(next) > 0);
            }

            await Place(run, owner, 50);
            await Place(run, other, 500);
            await Place(run, question, 200);
            box.Focus();

            // A press in its content, as most users do.
            await run.Until(() => question.IsActive);
            run.User.Click(ownButton);
            await HasTheKeyboard("a");

            // As with a click on the title of the system: the owner is active, and no press comes.
            var wasActive = false;
            owner.StateChanged += (_, _) => wasActive |= owner.IsActive;
            owner.Activate();
            await run.Until(() => wasActive, "The owner was active");
            await HasTheKeyboard("aa");

            if (run.Platform.Driver == "cocoa")
            {
                // A window manager of X11 can put the owner away together with it.
                question.State = WindowState.Hidden;
                await run.Until(() => (question.State & WindowState.Hidden) != 0 && !question.IsActive);
                await run.Settle();
                CheckRun.IsTrue((question.State & WindowState.Hidden) != 0, "It stays in the Dock.");
                run.User.Click(ownButton);
                await run.Until(() => (question.State & WindowState.Hidden) == 0);
                await HasTheKeyboard("aaa");
            }

            run.User.Click(otherButton);
            await run.Until(() => otherClicks == 1);
            await run.Settle();
            CheckRun.IsTrue(other.IsActive && !question.IsActive);
            CheckRun.AreEqual(0, ownClicks);

            async Task HasTheKeyboard(string text)
            {
                await run.Settle();
                await run.Until(() => question.IsActive && !owner.IsActive);
                var (below, above) = (run.Platform.Get(owner), run.Platform.Get(question));
                CheckRun.IsTrue(await run.Platform.Do(() => ReferenceEquals(below.FindWindow(new PointF64(200, 50), out _), above)), "The modal window lies above its owner.");
                run.User.Move(question, new PointF64(20, 80));
                run.User.Type(Key.A);
                await run.Until(() => box.Text.Length >= text.Length);
                CheckRun.AreEqual(text, box.Text.ToLowerInvariant());
            }
        });
    }

    /// <summary>
    /// While the screen is locked, AppKit gives no window the keyboard. So the owner hears here that it has it, and the system refuses it to the modal window: that one is asked for once each time.
    /// </summary>
    private static async Task AsksOnce(CheckRun run, Window owner)
    {
        if (run.User is not MacUser user)
        {
            throw new CheckSkippedException("No window can be active now.");
        }

        var question = new Window("Question") { Width = 200, Height = 100, Owner = owner, IsModal = true, Content = new TextBox() };
        owner.Application!.Show(question);
        await run.UntilFirstDrawn(() => run.Platform.GetFrames(question) > 0);
        await run.Settle();

        var watched = run.Platform.Get(question);
        var before = watched.Activations;
        for (var i = 1; i <= 2; i++)
        {
            user.TellActive(owner, true);
            await run.Until(() => watched.Activations > before + i - 1, "The modal window is asked for");
            await run.Settle();
            CheckRun.AreEqual(before + i, watched.Activations);
            CheckRun.IsTrue(owner.IsActive && !question.IsActive, "The system has refused it.");
            user.TellActive(owner, false);
            await run.Until(() => !owner.IsActive);
        }

        // Now the system gives it.
        user.TellActive(question, true);
        await run.Until(() => question.IsActive);
        await run.Settle();
        CheckRun.AreEqual(before + 2, watched.Activations);
    }

    private static Window Create(string title, Visual content) => new(title) { Width = 300, Height = 200, Content = content };

    private static async Task Place(CheckRun run, Window window, int left)
    {
        var handle = run.Platform.Get(window).Inner.NativeWindow;
        await run.Platform.Do(() => (bool)SDL_SetWindowPosition(handle, left, 75));
        await run.Settle();
    }
}

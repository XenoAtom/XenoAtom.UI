// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>What a click does in a window that is not the active one.</summary>
internal static class ActivationChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("click-inactive", ClicksInAnInactiveWindow)];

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

    private static Window Create(string title, Visual content) => new(title) { Width = 300, Height = 200, Content = content };

    private static async Task Place(CheckRun run, Window window, int left)
    {
        var handle = run.Platform.Get(window).Inner.NativeWindow;
        await run.Platform.Do(() => (bool)SDL_SetWindowPosition(handle, left, 75));
        await run.Settle();
    }
}

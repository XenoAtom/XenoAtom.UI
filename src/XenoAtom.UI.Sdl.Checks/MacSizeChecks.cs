// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>macOS changes the size of a window while a menu is open, so two of its loops meet: the one of the menu, and the event with the size.</summary>
internal static class MacSizeChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("system menu size", ChangesItsSizeWhileAMenuIsOpen)];

    private static void ChangesItsSizeWhileAMenuIsOpen(CheckOptions options)
    {
        if (!OperatingSystem.IsMacOS())
        {
            throw new CheckSkippedException("Only macOS has a menu bar for all apps.");
        }

        var progress = new ProgressBar { Value = 0 };
        var bar = new MenuBar(new MenuBarItem("File", new MenuItem("Open", static () => { })));
        CheckRun.Start(options, () => new Window("Menus") { Width = 200, Height = 100, Content = new VStack(bar, progress).Padding(8) }, async (run, window) =>
        {
            var user = (MacUser)run.User;
            await run.Until(() => user.ReadMenuBar().Contains("File(", StringComparison.Ordinal));
            var handle = run.Platform.Get(window).Inner.NativeWindow;
            _ = user.OpenMenu("File", TimeSpan.FromSeconds(20));
            await run.Until(() => user.IsMenuOpen);
            await run.Settle();

            // Each frame lets the loop run once, as a driver could, so a turn of the menu tries to come inside of the frame.
            run.Platform.Presenting = MacUser.RunLoop;
            for (var i = 1; i <= 20; i++)
            {
                var width = 200 + (10 * i);
                var done = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
                MacUser.RunLater(TimeSpan.Zero, () =>
                {
                    run.Platform.Sizes.Clear();
                    SDL_SetWindowSize(handle, width, 100);
                    var wanted = run.Platform.Sizes.Last(static size => !size.IsFrame).Size;
                    done.SetResult(run.Platform.Sizes.Count(size => size.IsFrame && size.Size == wanted));
                });
                var frames = await done.Task.WaitAsync(TimeSpan.FromSeconds(5));
                CheckRun.AreEqual(1, frames, $"The frames with the width {width} in its event");
                await run.Settle();
            }

            // The turns of the menu go on after that, so nothing is lost.
            var last = run.Platform.GetFrames(window);
            progress.Value = null;
            await run.Until(() => run.Platform.GetFrames(window) > last + 20);
            CheckRun.IsTrue(user.IsMenuOpen);
        });
    }
}

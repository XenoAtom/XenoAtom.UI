// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>A menu with a menu in it, each in a window of its own.</summary>
internal static class MenuChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("menu", OpensAMenuInAMenu)];

    private static void OpensAMenuInAMenu(CheckOptions options)
    {
        var log = new List<string>();
        var two = new MenuItem("Two", () => log.Add("two"));
        var recent = new MenuItem("Recent", new MenuItem("One", () => log.Add("one")), two);
        var menu = new Menu(new MenuItem("New", () => log.Add("new")), recent, new MenuSeparator(), new MenuItem("Quit", () => log.Add("quit")));
        var button = new Button("File");
        button.Click(() => menu.Open(button));
        CheckRun.Start(options, () => new Window("Menu") { Width = 200, Height = 100, Content = new VStack(button).Padding(8) }, async (run, window) =>
        {
            PopupChecks.RequirePopups(window);
            if (!run.User.CanActivate)
            {
                // Nobody plays the user with Wayland, so a tool opens the menus.
                menu.Open(button);
                await IsShown(run, window, 1);
                var inspector = AppInspector.Get(window.Application!);
                CheckRun.IsTrue(inspector.Perform(recent.GetNodeRef(), SemanticActions.Expand, default));
                await IsShown(run, window, 2);
                CheckRun.IsTrue(inspector.Perform(two.GetNodeRef(), SemanticActions.Press, default));
                await IsClosed(run, window);
                CheckRun.AreEqual("two", string.Join(", ", log));
                return;
            }

            // With the pointer.
            window.Activate();
            await run.Until(() => window.IsActive);
            run.User.Click(button);
            await IsShown(run, window, 1);
            run.User.Move(window, RealUser.GetCenter(recent));
            await IsShown(run, window, 2);
            CheckRun.IsTrue(window.IsActive, "The owner stays the active window.");
            run.User.Move(window, RealUser.GetCenter(two));
            await run.Until(() => two.IsHovered);
            CheckRun.IsTrue(menu.IsOpen && recent.IsSubmenuOpen, "The way into the inner menu closes nothing.");
            run.User.Click(two);
            await IsClosed(run, window);
            CheckRun.AreEqual("two", string.Join(", ", log));

            // With the keys, which go to the owner.
            CheckRun.IsTrue(button.IsFocused);
            run.User.Type(Key.Enter);
            await IsShown(run, window, 1);
            run.User.Type(Key.Down);
            await run.Until(() => recent.IsFocused);
            run.User.Type(Key.Right);
            await IsShown(run, window, 2);
            run.User.Type(Key.Left);
            await run.Until(() => !recent.IsSubmenuOpen);
            await IsShown(run, window, 1);
            run.User.Type(Key.Escape);
            await IsClosed(run, window);

            // A press beside both closes both, also on a button of the window, which does nothing else.
            run.User.Click(button);
            await IsShown(run, window, 1);
            run.User.Click(recent);
            await IsShown(run, window, 2);
            run.User.Click(window, new PointF64(190, 8));
            await IsClosed(run, window);
            CheckRun.AreEqual("two", string.Join(", ", log));
        });
    }

    /// <summary>
    /// Waits for a number of menus, and finds the last one on the screen as the application has drawn it. Its shadow lies over the others, and is not in their
    /// pictures.
    /// </summary>
    internal static async Task IsShown(CheckRun run, Window window, int count)
    {
        await run.Until(() => window.Layers.Count == count && window.Layers.All(layer => run.Platform.Get(layer) is { Frames: > 0 }), $"{count} menus are shown, and not {window.Layers.Count}");
        await run.Settle();
        var layer = window.Layers[^1];
        if (await PopupChecks.TakePopup(run, window, layer) is { } actual)
        {
            var expected = (await AppInspector.Get(window.Application!).RenderAsync(new PictureRequest { Target = layer.Content.GetNodeRef(), Padding = 0 })).Bitmap!;
            run.AreSame(WithoutCorners(expected), WithoutCorners(actual), "menu");
        }
    }

    // Beside the round corners the screen has what lies behind the menu.
    private static Bitmap WithoutCorners(Bitmap picture)
        => PopupChecks.Cut(picture, 8, 8, new Size32(picture.Size.Width - 16, picture.Size.Height - 16));

    private static async Task IsClosed(CheckRun run, Window window)
    {
        await run.Until(() => window.Layers.Count == 0);
        await run.ShowsItsScene(window);
    }
}

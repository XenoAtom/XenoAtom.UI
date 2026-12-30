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
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("menu", OpensAMenuInAMenu), ("system menu", ShowsMenusInTheMenuBar)];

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

    /// <summary>The menus of a bar are in the menu bar of macOS. This needs no window with the keyboard, so it also works while the screen is locked.</summary>
    private static void ShowsMenusInTheMenuBar(CheckOptions options)
    {
        if (!OperatingSystem.IsMacOS())
        {
            throw new CheckSkippedException("Only macOS has a menu bar for all apps.");
        }

        var log = new List<string>();
        var isOn = new State<bool>(false);
        var save = new Command("Save", () => log.Add("save")) { Gesture = KeyGesture.Primary(Key.J), CanExecute = () => isOn.Value };
        var bar = new MenuBar(
            new MenuBarItem("File", new MenuItem(save), new MenuSeparator(), new MenuItem("Recent", new MenuItem("One", () => log.Add("one")))),
            new MenuBarItem("Größe", new MenuItem(new Command("Details", () => isOn.Value = !isOn.Value) { CheckedWhen = () => isOn.Value, Gesture = KeyGesture.Primary(Key.F5, KeyModifiers.Shift) })));
        CheckRun.Start(options, () => new Window("Menus") { Width = 200, Height = 100, Content = new VStack(bar, new Button("Go")).Padding(8) }, async (run, window) =>
        {
            window.Commands.Add(save);
            var user = (MacUser)run.User;
            await run.Until(() => user.ReadMenuBar().Contains("File(Save! 8j, -, Recent(One)), Größe(Details 9\uF708)", StringComparison.Ordinal));
            var all = user.ReadMenuBar();
            CheckRun.IsTrue(all.IndexOf("File(", StringComparison.Ordinal) > all.IndexOf('('), "The menu of the app is the first one.");
            CheckRun.AreEqual(8d, window.Content!.Children[1].Position.Y);

            user.Choose("Größe", "Details");
            await run.Until(() => user.ReadMenuBar().Contains("File(Save 8j, -, Recent(One)), Größe(Details* 9\uF708)", StringComparison.Ordinal));
            user.Choose("File", "Recent", "One");
            user.Choose("File", "Save");
            await run.Until(() => log.Count == 2);
            CheckRun.AreEqual("one, save", string.Join(", ", log));

            // The window and its controls hear of a key first.
            var saves = 0;
            window.PreviewKeyDown += (Visual _, ref KeyEvent e) => saves += e.Key == Key.J ? 1 : 0;
            user.TypeShortcut(window, "j", 38);
            await run.Settle();
            CheckRun.AreEqual(2 + saves, log.Count);
            CheckRun.IsTrue(saves == 1 || !run.User.CanActivate, "The window gets the shortcut.");

            // Another window brings its own, and takes them with it.
            var other = new Window("Other") { Width = 100, Height = 60, Content = new MenuBar(new MenuBarItem("Other", new MenuItem("Go", () => log.Add("go")))) };
            Application.Current.Show(other);
            await run.Until(() => user.ReadMenuBar().Contains("Other(Go)", StringComparison.Ordinal) || !run.User.CanActivate);
            other.Close();
            await run.Until(() => !user.ReadMenuBar().Contains("Other(", StringComparison.Ordinal));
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

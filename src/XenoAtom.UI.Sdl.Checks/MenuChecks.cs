// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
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
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("menu", OpensAMenuInAMenu), ("system menu", ShowsMenusInTheMenuBar), ("system menu changes", RunsOnlyTheItemThatWasChosen), ("system menu open", RunsWhileAMenuIsOpen), ("menu bar", GoesThroughTheMenusOfABar), ("row menu", OpensTheMenuOfARow)];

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

    /// <summary>A bar on the title of a window, whose menus have windows of their own, with the pointer and with Alt.</summary>
    private static void GoesThroughTheMenusOfABar(CheckOptions options)
    {
        var log = new List<string>();
        var box = new TextBox { Name = "Text", Width = 100 };
        var file = new MenuBarItem("File", CreateItem("New"), new MenuItem("Recent", CreateItem("One")), CreateItem("Quit"));
        var edit = new MenuBarItem("Edit", CreateItem("Copy"), CreateItem("Paste"), CreateItem("Clear"));
        var bar = new MenuBar(file, edit);
        CheckRun.Start(options, () => new Window("Menus") { Width = 360, Height = 100, TitleBar = new TitleBar { Content = bar }, Content = new VStack(box).Padding(8) }, async (run, window) =>
        {
            PopupChecks.RequirePopups(window);
            var user = run.User;
            if (!user.CanHoldAlt)
            {
                throw new CheckSkippedException("No program presses Alt here.");
            }

            window.Activate();
            await run.Until(() => window.IsActive);
            box.Focus();

            // One press opens a menu, and the pointer alone goes on to the next one.
            user.Click(file);
            await IsShown(run, window, 1);
            CheckRun.IsTrue(file.IsOpen);
            user.Move(window, RealUser.GetCenter(edit));
            await run.Until(() => edit.IsOpen && !file.IsOpen);
            await IsShown(run, window, 1);
            user.Click(edit.Menu.Find(1));
            await IsClosed(run, window);
            CheckRun.AreEqual("Paste for Text", string.Join(", ", log));
            CheckRun.IsTrue(box.IsFocused);

            // With the button held all the way.
            log.Clear();
            user.Move(window, RealUser.GetCenter(edit));
            user.Press(PointerButton.Left);
            await IsShown(run, window, 1);
            user.Move(window, RealUser.GetCenter(edit.Menu.Find(2)));
            await run.Until(() => edit.Menu.Find(2).IsFocused);
            user.Release(PointerButton.Left);
            await IsClosed(run, window);
            CheckRun.AreEqual("Clear for Text", string.Join(", ", log));

            // Alt with a letter, and the arrows from one menu to the next.
            log.Clear();
            user.Type(Key.E, KeyModifiers.Alt);
            await IsShown(run, window, 1);
            await run.Until(() => edit.Menu.Find(0).IsFocused);
            user.Type(Key.Left);
            await run.Until(() => file.IsOpen && file.Menu.Find(0).IsFocused);
            await IsShown(run, window, 1);
            user.Type(Key.Enter);
            await IsClosed(run, window);
            CheckRun.AreEqual("New for Text", string.Join(", ", log));
            CheckRun.IsTrue(box.IsFocused);

            // Alt alone, and back.
            user.HoldAlt(true);
            await run.Until(() => bar.ShowsLetters);
            user.HoldAlt(false);
            await run.Until(() => file.IsFocused);
            user.HoldAlt(true);
            user.HoldAlt(false);
            await run.Until(() => box.IsFocused && !bar.ShowsLetters);

            // Another window gets the keyboard while Alt is down. The bar must not take it, or an edit in the field would end.
            var other = new Window("Other") { Width = 200, Height = 80, Content = new Button("Go") };
            Application.Current.Show(other);
            await run.Until(() => other.IsActive);
            window.Activate();
            await run.Until(() => window.IsActive);
            log.Clear();
            box.KeyUp += (Visual _, ref KeyEvent e) => log.Add($"{e.PhysicalKey} is up");
            user.HoldAlt(true);
            await run.Until(() => bar.ShowsLetters);
            other.Activate();
            await run.Until(() => other.IsActive && !window.IsActive);
            user.HoldAlt(false);
            await run.Settle();
            CheckRun.IsTrue(box.IsFocused && !bar.ShowsLetters);
            CheckRun.AreEqual("", string.Join(", ", log), "What the window hears after it has lost the keyboard");

            // A press on the title closes the menu.
            window.Activate();
            await run.Until(() => window.IsActive);
            user.Click(file);
            await IsShown(run, window, 1);
            user.Click(window, new PointF64(RealUser.GetCenter(edit).X + 60, RealUser.GetCenter(edit).Y));
            await IsClosed(run, window);
        });

        MenuItem CreateItem(string text) => new(new Command(text, context => log.Add($"{text} for {context.Source?.Name}")));
    }

    private static MenuItem Find(this Menu menu, int index) => ItemTree.Get<MenuItem>(menu.ItemsPart, index)!;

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

            // The active window and its controls hear of a key first, and the menu bar does not do it again.
            var saves = 0;
            window.PreviewKeyDown += (Visual _, ref KeyEvent e) => saves += e.Key == Key.J ? 1 : 0;
            user.TellActive(window, true);
            await run.Until(() => window.IsActive);
            user.TypeShortcut(window, "j", 38);
            await run.Settle();
            CheckRun.AreEqual((1, 3), (saves, log.Count));

            // While no window is active, such as when all are minimized, only the menu bar hears of it.
            user.TellActive(window, false);
            await run.Until(() => !window.IsActive);
            user.TypeShortcut(window, "j", 38);
            await run.Settle();
            CheckRun.AreEqual((1, 4), (saves, log.Count));

            // Another window brings its own, and takes them with it.
            var other = new Window("Other") { Width = 100, Height = 60, Content = new MenuBar(new MenuBarItem("Other", new MenuItem("Go", () => log.Add("go")))) };
            Application.Current.Show(other);
            await run.Until(() => user.ReadMenuBar().Contains("Other(Go)", StringComparison.Ordinal) || !run.User.CanActivate);
            other.Close();
            await run.Until(() => !user.ReadMenuBar().Contains("Other(", StringComparison.Ordinal));
        });
    }

    private static void RunsOnlyTheItemThatWasChosen(CheckOptions options)
    {
        if (!OperatingSystem.IsMacOS())
        {
            throw new CheckSkippedException("Only macOS has a menu bar for all apps.");
        }

        var log = new List<string>();
        var hasFirst = new State<bool>(true);
        var larger = new Command("Larger", () => log.Add("larger")) { Gesture = KeyGesture.Primary(Key.Plus) };
        var bar = new MenuBar(
            new MenuBarItem("First", new MenuItem("Go", () => log.Add("go"))).IsVisible(() => hasFirst.Value),
            new MenuBarItem("Second", new MenuItem("Open", () => log.Add("open")), new MenuItem("Close", () => log.Add("close")), new MenuItem(larger), new MenuItem(new Command("Remove", () => log.Add("remove")) { Gesture = new KeyGesture(Key.Delete) })));
        CheckRun.Start(options, () => new Window("Menus") { Width = 200, Height = 100, Content = new VStack(bar, new Button("Go")).Padding(8) }, async (run, window) =>
        {
            window.Commands.Add(larger);
            var user = (MacUser)run.User;

            await run.Until(() => user.ReadMenuBar().Contains("First(Go), Second(Open, Close, Larger 8+", StringComparison.Ordinal));

            // The menus change while AppKit still has the item that the user has chosen.
            var old = user.Hold("Second", "Open");
            hasFirst.Value = false;
            await run.Until(() => !user.ReadMenuBar().Contains("First(", StringComparison.Ordinal));
            user.ChooseHeld(old);
            await run.Settle();
            CheckRun.AreEqual("", string.Join(", ", log));
            user.Choose("Second", "Open");
            await run.Until(() => log.Count == 1);
            CheckRun.AreEqual("open", log[0]);

            // The sign is on a key with Shift. The window has got it, so the menu does not do it a second time.
            user.TellActive(window, true);
            await run.Until(() => window.IsActive);
            user.TypeShortcut(window, "+", 24, withShift: true);
            await run.Settle();
            CheckRun.AreEqual("open, larger", string.Join(", ", log));

            // A key without Command writes or goes somewhere, and the menu bar does not listen to it.
            var all = user.ReadMenuBar();
            CheckRun.IsTrue(all.Contains("Larger 8+, Remove)", StringComparison.Ordinal), all);
        });
    }

    /// <summary>AppKit has a loop of its own while a menu of the menu bar is open. The windows go on meanwhile.</summary>
    private static void RunsWhileAMenuIsOpen(CheckOptions options)
    {
        if (!OperatingSystem.IsMacOS())
        {
            throw new CheckSkippedException("Only macOS has a menu bar for all apps.");
        }

        var log = new List<string>();
        var hasMore = new State<bool>(false);
        var bar = new MenuBar(
            new MenuBarItem("More", new MenuItem("Go", () => log.Add("go"))).IsVisible(() => hasMore.Value),
            new MenuBarItem("File", new MenuItem("Open", () => log.Add("open")), new MenuItem("Close", () => log.Add("close"))));
        var progress = new ProgressBar { Name = "Copying", Value = 0 };
        var watch = new Stopwatch();
        CheckRun.Start(options, () => new Window("Menus") { Width = 200, Height = 100, Content = new VStack(bar, progress).Padding(8) }, async (run, window) =>
        {
            var user = (MacUser)run.User;
            await run.Until(() => user.ReadMenuBar().Contains("File(", StringComparison.Ordinal));

            // A change of the app is there at once, and what moves goes on.
            var frames = GetFrames();
            var open = user.OpenMenu("File", TimeSpan.FromSeconds(3));
            await run.Until(() => user.IsMenuOpen);
            progress.Value = null;
            await run.Until(() => GetFrames() > frames + 40);
            CheckRun.IsTrue(user.IsMenuOpen, "The frames come while the menu is open.");

            // Nothing runs while nothing changes.
            progress.Value = 1;
            await run.Settle();
            CheckRun.IsTrue(user.IsMenuOpen, "The window rests while the menu is open.");
            CheckRun.IsTrue(await open >= TimeSpan.FromSeconds(2.5), "Only the user closes the menu.");

            // The menus change while one is open. It stays, and what the user chooses in it is what runs.
            open = user.OpenMenu("File", TimeSpan.FromSeconds(30));
            await run.Until(() => user.IsMenuOpen);
            hasMore.Value = true;
            await run.Settle();
            CheckRun.IsTrue(user.IsMenuOpen, "The change does not close the menu.");
            MacUser.ChooseInMenu("File", "Close");
            await open;
            await run.Until(() => log.Count > 0 && user.ReadMenuBar().Contains("More(Go), File(", StringComparison.Ordinal));
            CheckRun.AreEqual("close", string.Join(", ", log));

            // The app ends, and does not wait until the user closes the menu.
            _ = user.OpenMenu("File", TimeSpan.FromSeconds(30));
            await run.Until(() => user.IsMenuOpen);
            watch.Start();

            int GetFrames() => run.Platform.GetFrames(window);
        });
        CheckRun.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(15), "The app ends while a menu is open.");
    }

    /// <summary>The buttons of a row are there when the pointer is over it, and stay while its menu is open in a window of its own.</summary>
    private static void OpensTheMenuOfARow(CheckOptions options)
    {
        var log = new List<string>();
        var delete = new List<MenuItem>();
        var tree = new TreeView<string, string>(new BindableList<string>("One Two Three".Split(' ')), static item => item, static _ => TreeItems<string>.None)
        {
            ItemText = static item => item,
            ItemEnd = static _ => "now",
            RowHeight = 28,
            Width = 240,
            Height = 120,
            ItemActions = [new("Star", Icons.Star, item => log.Add($"star {item}"))],
            ItemMenu = new(items =>
            {
                delete.Add(new MenuItem("Delete", () => log.Add($"delete {items[0]}")));
                return new Menu(delete[^1]);
            }),
        };
        CheckRun.Start(options, () => new Window("Row menu") { Width = 280, Height = 160, Content = new VStack(tree).Padding(8) }, async (run, window) =>
        {
            PopupChecks.RequirePopups(window);
            if (!run.User.CanActivate)
            {
                throw new CheckSkippedException("Nobody plays the user here.");
            }

            window.Activate();
            await run.Until(() => window.IsActive);
            var row = tree.Rows.Find(1)!;
            run.User.Move(window, RealUser.GetCenter(row));
            await run.Until(() => row.ShowsActions);
            await run.ShowsItsScene(window);
            var buttons = Find(row).ToArray();
            run.User.Click(buttons[0]);
            await run.Until(() => log.Count == 1);
            run.User.Click(buttons[^1]);
            await IsShown(run, window, 1);
            run.User.Move(window, RealUser.GetCenter(delete[0]));
            await run.Until(() => delete[0].IsHovered);
            CheckRun.IsTrue(row.ShowsActions, "The row with the open menu keeps its buttons.");
            run.User.Click(delete[0]);
            await IsClosed(run, window);

            // The other button opens the same menu, for the row below the pointer.
            run.User.Move(window, RealUser.GetCenter(tree.Rows.Find(2)!));
            run.User.Click(PointerButton.Right);

            // It fits into the window, so not every system gives it one of its own.
            await run.Until(() => window.Layers.Count == 1, "The other button opens the menu");
            await run.Settle();
            run.User.Click(delete[1]);
            await IsClosed(run, window);
            CheckRun.AreEqual("star Two, delete Two, delete Three", string.Join(", ", log));
        });

        static IEnumerable<Button> Find(Visual visual)
        {
            foreach (var child in visual.UntrackedChildren.ToArray())
            {
                foreach (var button in child is Button found ? [found] : Find(child))
                {
                    yield return button;
                }
            }
        }
    }

    /// <summary>
    /// Waits for a number of menus, and finds the last one on the screen as the application has drawn it. Its shadow lies over the others, and is not in their
    /// pictures.
    /// </summary>
    internal static async Task IsShown(CheckRun run, Window window, int count)
    {
        await run.Until(() => window.Layers.Count == count && window.Layers.All(layer => run.Platform.Get(layer) is { Frames: > 0 }), $"{count} menus are shown, each in a window of its own");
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

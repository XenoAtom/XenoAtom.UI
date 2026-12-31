// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>Panes that the user drags out of a window, and into another one.</summary>
internal static class DockChecks
{
    // Where the main window is on the screen, and a place beside it.
    private const int Left = 40, Top = 60, Width = 640, Height = 420;
    private static readonly PointF64 s_outside = new(Width + 150, 100);

    // Beside the pointer, because a screen has whole pixels.
    private const double Near = 1.5;

    public static (string Name, Action<CheckOptions> Run)[] All { get; } =
    [
        ("dock-window", TearsAPaneOut),
        ("dock-window-back", BringsAWindowBack),
        ("dock-window-escape", ComesBackWithEscape),
        ("dock-window-drop", OpensAtTheDrop),
    ];

    private static void TearsAPaneOut(CheckOptions options) => StartHeld(options, async (run, window, dock) =>
    {
        await Drag(run, window, GetGrip(dock, "outline"), s_outside);
        var own = await UntilOpen(run, dock, "outline");
        CheckRun.IsTrue(!own.IsActive, "The keyboard stays where it was until the drop.");
        await UntilHeld(run, window, own, dock, s_outside);
        await run.ShowsItsScene(own);

        // It goes with the hand, also when that is quick.
        var next = new PointF64(s_outside.X + 60, s_outside.Y + 180);
        await Move(run, window, s_outside, next);
        await UntilHeld(run, window, own, dock, next);
        CheckRun.IsTrue(dock.Layout.WindowOf("outline") is null, "Nothing has changed before the drop.");
        run.User.Release(PointerButton.Left);
        await run.Until(() => dock.Layout.WindowOf("outline") is not null);
        await run.Until(() => own.IsActive);
        await run.Until(() => window.Application!.Windows.Any(static open => open is { IsActive: true, FocusedVisual: Button { Name: "outline" } }));

        // The hand goes on without it.
        var place = await run.FindOnScreen(own);
        run.User.Move(window, new PointF64(next.X - 80, next.Y + 20));
        await run.Settle();
        CheckRun.AreEqual(place, await run.FindOnScreen(own));

        // Closing it closes the pane, and undo opens the window again.
        own.RequestClose();
        await run.Until(() => window.Application!.Windows.Count == 1);
        CheckRun.IsTrue(dock.Undo(), "The layout comes back.");
        await UntilOpen(run, dock, "outline");
        await run.ShowsItsScene(window);
    });

    private static void BringsAWindowBack(CheckOptions options) => StartHeld(options, async (run, window, dock) =>
    {
        await Drag(run, window, GetGrip(dock, "outline"), s_outside);
        var own = await UntilOpen(run, dock, "outline");
        run.User.Release(PointerButton.Left);
        await run.Until(() => own.IsActive);
        await run.Settle();

        // It is alone in its window, which goes with the pointer.
        var from = await GetGripOnScreen(run, window, own, dock, "outline");
        var beside = new PointF64(from.X + 40, from.Y + 120);
        await Drag(run, window, from, beside);
        await UntilHeld(run, window, own, dock, beside);

        // Over the main window it is a pane there, and its own window is not seen.
        var target = new PointF64(Width / 2, Height / 2);
        await Move(run, window, beside, target);
        await run.Until(() => ReferenceEquals(dock.Drag?.Ground?.SystemWindow, window));
        await run.Until(() => SDL_GetWindowOpacity(run.Platform.Get(own).Inner.NativeWindow) == 0);
        await run.Settle();
        CheckRun.IsTrue(dock.Drag is { IsLifted: true }, "Its tab is at the pointer.");
        await run.ShowsItsScene(window);
        run.User.Release(PointerButton.Left);
        await run.Until(() => window.Application!.Windows.Count == 1);
        CheckRun.IsTrue(dock.Layout.WindowOf("outline") is null, "It is in the main window.");
        await run.Until(() => window.IsActive);
        await run.Until(() => window.Application!.Windows.Any(static open => open is { IsActive: true, FocusedVisual: Button { Name: "outline" } }));
        await run.ShowsItsScene(window);
    });

    private static void ComesBackWithEscape(CheckOptions options) => StartHeld(options, async (run, window, dock) =>
    {
        var before = dock.Layout;
        await Drag(run, window, GetGrip(dock, "outline"), s_outside);
        await UntilOpen(run, dock, "outline");
        await run.Settle();
        run.User.Type(Key.Escape);
        await run.Until(() => window.Application!.Windows.Count == 1);
        run.User.Release(PointerButton.Left);
        await run.Settle();
        CheckRun.AreEqual(before.SideOf("outline"), dock.Layout.SideOf("outline"));
        CheckRun.IsTrue(window.IsActive, "The main window has the keyboard.");
        await run.ShowsItsScene(window);
    });

    /// <summary>With Wayland no window can go with the pointer.</summary>
    private static void OpensAtTheDrop(CheckOptions options) => Start(options, async (run, window, dock) =>
    {
        if (run.Platform.Driver != "wayland" || Environment.GetEnvironmentVariable("CHECK_PLACE") is null)
        {
            throw new CheckSkippedException("Here a window goes with the pointer, or no program moves it.");
        }

        // Escape brings it back, and nothing has opened.
        await Drag(run, window, GetGrip(dock, "outline"), s_outside);
        await run.Until(() => dock.Drag is { IsOutside: true });
        await run.Settle();
        CheckRun.AreEqual(1, window.Application!.Windows.Count);
        run.User.Type(Key.Escape);
        await run.Until(() => dock.Drag is null);
        run.User.Release(PointerButton.Left);
        await run.Settle();
        CheckRun.IsTrue(dock.Layout.WindowOf("outline") is null, "It is in the main window.");
        await run.ShowsItsScene(window);

        await Drag(run, window, GetGrip(dock, "outline"), s_outside);
        await run.Until(() => dock.Drag is { IsOutside: true });
        run.User.Release(PointerButton.Left);
        var own = await UntilOpen(run, dock, "outline");
        await run.Until(() => own.IsActive);
        await run.Until(() => window.Application!.Windows.Any(static open => open is { IsActive: true, FocusedVisual: Button { Name: "outline" } }));
        await run.ShowsItsScene(own);
        own.RequestClose();
        await run.Until(() => window.Application!.Windows.Count == 1);
        await run.ShowsItsScene(window);
    });

    private static void StartHeld(CheckOptions options, Func<CheckRun, Window, DockView, Task> script) => Start(options, async (run, window, dock) =>
    {
        if ((window.Application!.Features & PlatformFeatures.HeldWindows) == 0 || run.Platform.Driver != "x11")
        {
            throw new CheckSkippedException("No window goes with the pointer here, or no program moves it.");
        }

        var handle = run.Platform.Get(window).Inner.NativeWindow;
        await run.Platform.Do(() => (bool)SDL_SetWindowPosition(handle, Left, Top));
        await run.Settle();
        await script(run, window, dock);
    });

    private static void Start(CheckOptions options, Func<CheckRun, Window, DockView, Task> script)
    {
        DockView dock = null!;
        CheckRun.Start(options, Create, (run, window) => script(run, window, dock));

        Window Create()
        {
            dock = new DockView(static key => new DockPane(key.Name, () => new Button(key.Name) { Name = key.Name }) { IsDocument = key.Name.EndsWith(".cs", StringComparison.Ordinal) })
            {
                Layout = new DockLayout(new DockGroup("a.cs", "b.cs")).WithTools(DockSide.Left, new DockGroup("files", "outline"), 260).WithTools(DockSide.Bottom, new DockGroup("output"), 120),
            };
            return new Window("Dock") { Width = Width, Height = Height, Content = dock };
        }
    }

    private static PointF64 GetGrip(DockView dock, string name) => dock.Find(name)!.Tab!.GetPositionInWindow() + new SizeF64(20, 12);

    /// <summary>Gets the same for a tab in another window, in the units of the main one.</summary>
    private static async Task<PointF64> GetGripOnScreen(CheckRun run, Window window, Window own, DockView dock, string name)
    {
        var ((left, top), (ownLeft, ownTop)) = (await run.FindOnScreen(window), await run.FindOnScreen(own));
        var grip = GetGrip(dock, name);
        return new PointF64(grip.X + ((ownLeft - left) / window.Scale), grip.Y + ((ownTop - top) / window.Scale));
    }

    private static async Task<Window> UntilOpen(CheckRun run, DockView dock, string name)
    {
        await run.Until(() => dock.Find(name)?.Tab?.Window is { Title: var title } && title == name);
        var own = dock.Find(name)!.Tab!.Window!;
        await run.UntilFirstDrawn(() => run.Platform.GetFrames(own) > 0);
        return own;
    }

    /// <summary>Waits until the tab is below the pointer, where the hand has taken it.</summary>
    private static async Task UntilHeld(CheckRun run, Window window, Window own, DockView dock, PointF64 pointer)
    {
        await run.Settle();
        var grip = await GetGripOnScreen(run, window, own, dock, "outline");
        CheckRun.IsTrue(Math.Abs(grip.X - pointer.X) <= Near && Math.Abs(grip.Y - pointer.Y) <= Near, $"The pointer at {pointer} holds the tab at {grip}.");
    }

    private static async Task Drag(CheckRun run, Window window, PointF64 from, PointF64 to)
    {
        run.User.Move(window, from);
        run.User.Press(PointerButton.Left);
        await Move(run, window, from, to);
    }

    private static async Task Move(CheckRun run, Window window, PointF64 from, PointF64 to)
    {
        const int steps = 15;
        for (var i = 1; i <= steps; i++)
        {
            run.User.Move(window, new PointF64(from.X + ((to.X - from.X) * i / steps), from.Y + ((to.Y - from.Y) * i / steps)));
            await Task.Delay(15);
        }
    }
}

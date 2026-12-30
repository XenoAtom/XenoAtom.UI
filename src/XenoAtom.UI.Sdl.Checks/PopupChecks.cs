// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SDL3;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>Popups that are larger than their window.</summary>
internal static class PopupChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } =
    [
        ("popup", OpensAPopup),
        ("popup-corner", StaysOnTheDisplay),
        ("popup-scale", KeepsItsPlaceWithAnotherScale),
    ];

    private static readonly Shadow s_shadow = new() { Color = Color.Parse("#00000080"), Blur = 12, Offset = new SizeF64(0, 4) };

    private static void OpensAPopup(CheckOptions options)
    {
        var (opened, chosen) = (0, 0);
        var button = new Button("Menu").Click(() => opened++);
        CheckRun.Start(options, () => new Window("Popup") { Width = 240, Height = 100, Content = new VStack(button).Padding(16) }, async (run, window) =>
        {
            RequirePopups(window);
            var item = new Button("Item").Click(() => chosen++);
            var layer = new Layer { Content = new Plate(new VStack(item.Animate(Motion.Eighth))) { Height = 200, Width = 160 }, Anchor = button, IsDismissedOutside = true, Shadow = s_shadow, ShadowRadius = 8 };
            layer.SetTransition(Transition.Fade, Motion.Quarter, Motion.Quarter);
            if (run.User.CanActivate)
            {
                window.Activate();
                await run.Until(() => window.IsActive);
                button.Focus();
            }

            layer.Open(button);
            await run.Until(() => run.Platform.Get(layer) is { Frames: > 0 });
            await run.Settle();
            CheckRun.AreEqual(new SizeF64(160, 200), layer.Content.Size);
            var place = layer.Content.GetPositionInWindow();
            var anchor = button.GetPositionInWindow();
            CheckRun.IsTrue(Math.Abs(place.X - anchor.X) < 1);
            CheckRun.IsTrue(Math.Abs(place.Y - (anchor.Y + button.Size.Height)) < 1);
            await ShowsOnTheScreen(run, window, layer);

            // The content grows, and its anchor moves.
            layer.Content.Width = 200;
            window.Content!.Margin = new InsetsF64(20, 10, 0, 0);
            await run.Until(() => layer.Content.Size.Width == 200);
            await run.Settle();
            CheckRun.IsTrue(Math.Abs(layer.Content.GetPositionInWindow().X - button.GetPositionInWindow().X) < 1);
            await ShowsOnTheScreen(run, window, layer);

            // Something moves in the popup, and then both windows rest.
            var frames = (Owner: run.Platform.GetFrames(window), Popup: run.Platform.Get(layer)!.Frames);
            item.Margin = new InsetsF64(0, 60, 0, 0);
            await run.Until(() => run.Platform.Get(layer)!.Frames >= frames.Popup + 4);
            await run.Settle();
            await ShowsOnTheScreen(run, window, layer);
            CheckRun.IsTrue(run.Platform.GetFrames(window) <= frames.Owner + 2, "The owner does not draw for its popup.");
            if (!run.User.CanActivate)
            {
                return;
            }

            // The pointer goes to the popup, and the keys to the owner, which stays the active window.
            CheckRun.IsTrue(window.IsActive);
            run.User.Move(window, RealUser.GetCenter(item));
            await run.Until(() => item.IsHovered);
            CheckRun.IsTrue(!button.IsHovered);
            run.User.Click(item);
            await run.Until(() => chosen == 1);
            button.Focus();
            run.User.Type(Key.Enter);
            await run.Until(() => opened == 1);
            CheckRun.IsTrue(window.IsActive && layer.IsOpen);

            // A press on the window beside the popup closes it, and does nothing else.
            run.User.Click(window, new PointF64(230, 8));
            await run.Until(() => !layer.IsOpen);
            await run.Settle();
            CheckRun.AreEqual((1, 1), (opened, chosen));
            await run.ShowsItsScene(window);

            // So does the work with another window.
            layer.Open(button);
            await run.Until(() => run.Platform.Get(layer) is { Frames: > 0 });
            await run.Settle();
            var other = new Window("Other") { Width = 100, Height = 80, Content = "Other" };
            Application.Current.Show(other);
            await run.Until(() => run.Platform.GetFrames(other) > 0);
            other.Activate();
            await run.Until(() => other.IsActive);
            await run.Until(() => !layer.IsOpen);
        });
    }

    private static void StaysOnTheDisplay(CheckOptions options)
    {
        var button = new Button("Menu");
        CheckRun.Start(options, () => new Window("Corner") { Width = 240, Height = 100, Content = new VStack(button).Padding(16) }, async (run, window) =>
        {
            RequirePopups(window);
            if (SDL.GetCurrentVideoDriver() == "wayland")
            {
                throw new CheckSkippedException("Nobody knows with Wayland where a window is.");
            }

            // The owner goes to the lower right corner of the display. No application does this, but a person can.
            var handle = run.Platform.Get(window).Inner.NativeWindow;
            var room = await run.Platform.Do(() =>
            {
                SDL.GetDisplayUsableBounds(SDL.GetDisplayForWindow(handle), out var bounds);
                SDL.SetWindowPosition(handle, bounds.X + bounds.W - 240, bounds.Y + bounds.H - 100);
                return bounds;
            });
            await run.Settle();
            var layer = new Layer { Content = new Plate(new Button("Item")) { Height = 200, Width = 300 }, Anchor = button, Shadow = s_shadow };
            layer.Open(button);
            await run.Until(() => run.Platform.Get(layer) is { Frames: > 0 });
            await run.Settle();
            var units = run.Platform.Get(window).Inner.UnitsPerPoint;
            var (x, y) = await run.Platform.Do(() =>
            {
                SDL.GetWindowPosition(handle, out var left, out var top);
                return (left, top);
            });
            var place = new RectF64(layer.Content.GetPositionInWindow(), layer.Content.Size);
            CheckRun.AreEqual(new SizeF64(300, 200), place.Size);
            CheckRun.IsTrue(x + (place.Right / units) <= room.X + room.W + 1, $"{place} of a window at {x}, {y} ends in {room.X}, {room.Y}, {room.W}, {room.H}");
            CheckRun.IsTrue(place.Bottom <= button.GetPositionInWindow().Y + 1, "It opens above the button.");
            await ShowsOnTheScreen(run, window, layer);

            // The owner moves, and its popup with it.
            await run.Platform.Do(() => SDL.SetWindowPosition(handle, room.X + 300, room.Y + 400));
            await run.Settle();
            await ShowsOnTheScreen(run, window, layer);
        });
    }

    private static void KeepsItsPlaceWithAnotherScale(CheckOptions options)
    {
        var button = new Button("Menu");
        CheckRun.Start(options, () => new Window("Popup scale") { Width = 240, Height = 100, Content = new VStack(button).Padding(16) }, async (run, window) =>
        {
            RequirePopups(window);

            // It does not fit into its owner, and has room below it with each scale.
            var layer = new Layer { Content = new Plate(new Button("Item")) { Height = 150, Width = 160 }, Anchor = button, Shadow = s_shadow };
            layer.Open(button);
            await run.Until(() => run.Platform.Get(layer) is { Frames: > 0 });
            await run.Settle();
            var place = layer.Content.GetPositionInWindow();
            foreach (var scale in new[] { 2.0, 1 })
            {
                run.User.SetScale(scale);
                await run.Until(() => window.Scale == scale && window.Size == new SizeF64(240, 100), $"{scale}: {window.Size}");
                await run.Until(() => run.Platform.Get(layer)!.Inner.Metrics!.Value.Scale == scale, $"{scale}: {run.Platform.Get(layer)!.Inner.Metrics}");
                await run.Settle();
                CheckRun.AreEqual(new SizeF64(160, 150), layer.Content.Size);
                CheckRun.IsTrue(Math.Abs(layer.Content.GetPositionInWindow().Y - place.Y) < 1, $"{layer.Content.GetPositionInWindow()} and not {place}");
                await ShowsOnTheScreen(run, window, layer);
            }
        });
    }

    private static void RequirePopups(Window window)
    {
        if ((window.Application!.Features & PlatformFeatures.Popups) == 0)
        {
            throw new CheckSkippedException("This window system has no popups.");
        }
    }

    /// <summary>Finds the content of the popup on the screen, at its place, and its shadow around it.</summary>
    private static async Task ShowsOnTheScreen(CheckRun run, Window window, Layer layer)
    {
        if (run.User.TakeScreen() is not { } screen)
        {
            return;
        }

        var popup = run.Platform.Get(layer)!.Inner;
        var (x, y) = await run.Platform.Do(() =>
        {
            SDL.GetWindowPosition(run.Platform.Get(window).Inner.NativeWindow, out var left, out var top);
            return (left, top);
        });
        var place = layer.Content.GetPositionInWindow();
        var scale = window.Scale;
        var (left, top) = (x + (int)Math.Round(place.X * scale), y + (int)Math.Round(place.Y * scale));
        var size = new Size32((int)Math.Round(layer.Content.Size.Width * scale), (int)Math.Round(layer.Content.Size.Height * scale));
        run.Keep(screen, "screen");
        var expected = (await AppInspector.Get(window.Application!).RenderAsync(new PictureRequest { Target = layer.Content.GetNodeRef(), Padding = 0 })).Bitmap!;
        run.AreSame(expected, new Bitmap(size, screen.Format, screen.Alpha, screen.Pixels[((top * screen.Stride) + (left * 4))..], screen.Stride), "popup");

        // Beside the content is the white desktop, with the shadow over it where the window can be transparent. At an edge of the display it is on the left.
        var isTransparent = popup.Metrics!.Value.IsTransparent;
        var isLeft = left + size.Width + 40 >= screen.Width;
        var row = top + (size.Height / 2);
        var (beside, far) = isLeft ? (left - 3, left - 40) : (left + size.Width + 2, left + size.Width + 40);
        var (near, white) = (screen.GetRow(row).Slice(beside * 4, 3).ToArray(), screen.GetRow(row).Slice(far * 4, 3).ToArray());
        CheckRun.IsTrue(isTransparent ? near[0] is > 60 and < 250 && near[0] == near[1] : near[0] == 255, $"{(isTransparent ? "a" : "no")} shadow: {string.Join(", ", near)}");
        CheckRun.IsTrue(white[0] == 255, $"white: {string.Join(", ", white)}");
    }
}

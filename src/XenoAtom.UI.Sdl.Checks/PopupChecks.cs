// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Layout;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>Popups that are larger than their window.</summary>
internal static class PopupChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } =
    [
        ("popup", OpensAPopup),
        ("popup-corner", StaysOnTheDisplay),
        ("popup-scale", KeepsItsPlaceWithAnotherScale),
        ("popup-moved", ComesBackToItsPlace),
        ("popup-motion", FadesAndScrolls),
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

            // A press on the window beside the popup closes it, and does nothing else. Here it is on the button that closes the window.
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
            if (run.Platform.Driver == "wayland")
            {
                throw new CheckSkippedException("Nobody knows with Wayland where a window is.");
            }

            // The owner goes to the lower right corner of the display. No application does this, but a person can.
            var handle = run.Platform.Get(window).Inner.NativeWindow;
            var room = await run.Platform.Do(() =>
            {
                SDL_GetDisplayUsableBounds(SDL_GetDisplayForWindow(handle), out var bounds);
                SDL_SetWindowPosition(handle, bounds.x + bounds.w - 240, bounds.y + bounds.h - 100);
                return bounds;
            });
            await run.Settle();
            var layer = new Layer { Content = new Plate(new Button("Item")) { Height = 200, Width = 300 }, Anchor = button, Shadow = s_shadow };
            layer.Open(button);
            await run.Until(() => run.Platform.Get(layer) is { Frames: > 0 });
            await run.Settle();
            var (x, y, units) = await run.Platform.Do(() =>
            {
                SDL_GetWindowPosition(handle, out var left, out var top);
                return (left, top, run.Platform.Get(window).Inner.UnitsPerPoint);
            });
            var place = new RectF64(layer.Content.GetPositionInWindow(), layer.Content.Size);
            CheckRun.AreEqual(new SizeF64(300, 200), place.Size);
            CheckRun.IsTrue(x + (place.Right / units) <= room.x + room.w + 1, $"{place} of a window at {x}, {y} ends in {room.x}, {room.y}, {room.w}, {room.h}");
            CheckRun.IsTrue(place.Bottom <= button.GetPositionInWindow().Y + 1, "It opens above the button.");
            await ShowsOnTheScreen(run, window, layer);

            // The owner moves, and its popup with it.
            await run.Platform.Do(() => SDL_SetWindowPosition(handle, room.x + 300, room.y + 400));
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
            var layer = new Layer { Content = new Plate(new Button("Item")) { Height = 110, Width = 160 }, Anchor = button, Shadow = s_shadow };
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
                CheckRun.AreEqual(new SizeF64(160, 110), layer.Content.Size);
                CheckRun.IsTrue(Math.Abs(layer.Content.GetPositionInWindow().Y - place.Y) < 1, $"{layer.Content.GetPositionInWindow()} and not {place}");
                await ShowsOnTheScreen(run, window, layer);
            }
        });
    }

    /// <summary>With X11, SDL can move a popup to its last place but one, when its owner changes at the same time.</summary>
    private static void ComesBackToItsPlace(CheckOptions options)
    {
        var button = new Button("Menu");
        CheckRun.Start(options, () => new Window("Popup moved") { Width = 240, Height = 100, Content = new VStack(button).Padding(16) }, async (run, window) =>
        {
            RequirePopups(window);
            if (run.Platform.Driver != "x11")
            {
                throw new CheckSkippedException($"SDL does not move a popup by itself with {run.Platform.Driver}.");
            }

            var layer = new Layer { Content = new Plate(new Button("Item")) { Height = 150, Width = 160 }, Anchor = button, Shadow = s_shadow };
            layer.Open(button);
            await run.Until(() => run.Platform.Get(layer) is { Frames: > 0 });
            await run.Settle();
            var popup = run.Platform.Get(layer)!.Inner.NativeWindow;
            var place = await GetPlace();
            await run.Platform.Do(() => SDL_SetWindowPosition(popup, place.X + 40, place.Y + 30));
            await run.Settle();
            CheckRun.AreEqual(place, await GetPlace());
            await ShowsOnTheScreen(run, window, layer);

            Task<(int X, int Y)> GetPlace() => run.Platform.Do(() =>
            {
                SDL_GetWindowPosition(popup, out var x, out var y);
                return (x, y);
            });
        });
    }

    private static void FadesAndScrolls(CheckOptions options)
    {
        var button = new Button("Menu");
        CheckRun.Start(options, () => new Window("Popup motion") { Width = 240, Height = 100, Content = new VStack(button).Padding(16) }, async (run, window) =>
        {
            RequirePopups(window);

            // A picture of the screen takes some tenths of a second, so the fade is long.
            var viewer = new ScrollViewer(new Stripes());
            var layer = new Layer { Content = new Plate(viewer) { Height = 200, Width = 160, Padding = default }, Anchor = button, Shadow = s_shadow };
            layer.SetTransition(Transition.Fade, new Motion(TimeSpan.FromSeconds(3)), new Motion(TimeSpan.FromSeconds(3)));
            if (run.User.CanActivate)
            {
                // It can still be where the last check has left it, on a button of the window.
                run.User.Move(window, new PointF64(200, 80));
                await run.Settle();
            }

            var alone = run.User.TakePicture(window);

            // Lavapipe compiles its shaders in the first frame, and this can take longer than the fade.
            layer.Open(button);
            await run.Until(() => run.Platform.Get(layer) is { Frames: > 1 });
            layer.Close();
            await run.Settle();
            layer.Open(button);
            await run.Until(() => run.Platform.Get(layer) is { Frames: > 5 });
            await Task.Delay(500);
            var middle = await TakePopup(run, window, layer);
            CheckRun.IsTrue(run.Platform.Get(layer)!.Frames is var early && await Grows(early), "It still fades.");
            await run.Settle();
            await ShowsOnTheScreen(run, window, layer);
            if (middle is not null)
            {
                // The colors are strong, so a half of the fade is far from its end, and also from the white desktop and the window.
                var end = (await TakePopup(run, window, layer))!;
                run.Keep(middle, "middle");
                CheckRun.IsTrue(BitmapComparison.Compare(end, middle, tolerance: 16).DifferentPixels > 160 * 200 / 2, "The fade has a middle.");
                CheckRun.IsTrue(GetStrength(middle) is var strength && strength > GetStrength(end) / 20, $"Something is there in the middle: {strength} of {GetStrength(end)}");
            }

            // The content is at its new place at once.
            var frames = (Owner: 0, Popup: 0);
            if (run.User.CanActivate)
            {
                run.User.Move(window, RealUser.GetCenter(viewer));
                await run.Settle();
                await Scroll();
                CheckRun.IsTrue(run.Platform.Get(layer)!.Frames <= frames.Popup + 6, $"The content glides: {run.Platform.Get(layer)!.Frames - frames.Popup} frames for three turns of the wheel.");
                await ShowsOnTheScreen(run, window, layer);
            }

            // An app can want a soft wheel. Then it scrolls on the way to its place, and only its own window draws.
            window.Application!.Motions = MotionSettings.Default with { Scroll = Motion.Eighth };
            await run.Settle();
            await Scroll();
            CheckRun.IsTrue(run.Platform.Get(layer)!.Frames >= frames.Popup + 4, $"The content does not glide: {run.Platform.Get(layer)!.Frames - frames.Popup} frames.");
            CheckRun.IsTrue(run.Platform.GetFrames(window) <= frames.Owner + 2, $"The owner draws for its popup: {run.Platform.GetFrames(window) - frames.Owner} frames.");
            await ShowsOnTheScreen(run, window, layer);

            // The window of the popup goes at once, and the one below it never shows the picture that would fade.
            frames.Owner = run.Platform.GetFrames(window);
            layer.Close();
            await Task.Delay(300);
            var after = run.User.TakePicture(window);
            await Task.Delay(300);
            CheckRun.IsTrue(run.Platform.GetFrames(window) <= frames.Owner + 3, $"The owner draws for a popup that is closed: {run.Platform.GetFrames(window) - frames.Owner} frames.");
            if (alone is not null && after is not null)
            {
                run.AreSame(alone, after, "owner");
            }

            async Task Scroll()
            {
                frames = (run.Platform.GetFrames(window), run.Platform.Get(layer)!.Frames);
                var before = viewer.Offset.Y;
                if (run.User.CanActivate)
                {
                    run.User.Wheel(3);
                }
                else
                {
                    viewer.ScrollBy(0, 150, Motion.Quarter);
                }

                await run.Until(() => viewer.Offset.Y > before);
                await run.Settle();
            }

            async Task<bool> Grows(int count)
            {
                await Task.Delay(100);
                return run.Platform.Get(layer)!.Frames > count;
            }
        });
    }

    /// <summary>Gets how far the colors of a picture are from gray, for all pixels together.</summary>
    private static long GetStrength(Bitmap picture)
    {
        var strength = 0L;
        for (var y = 0; y < picture.Height; y++)
        {
            var row = picture.GetRow(y);
            for (var x = 0; x < picture.Width; x++)
            {
                var pixel = row.Slice(x * 4, 3);
                strength += Math.Max(pixel[0], Math.Max(pixel[1], pixel[2])) - Math.Min(pixel[0], Math.Min(pixel[1], pixel[2]));
            }
        }

        return strength;
    }

    internal static void RequirePopups(Window window)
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
        var (left, top, size) = await FindOnScreen(run, window, layer);
        run.Keep(screen, "screen");
        var expected = (await AppInspector.Get(window.Application!).RenderAsync(new PictureRequest { Target = layer.Content.GetNodeRef(), Padding = 0 })).Bitmap!;
        run.AreSame(expected, Cut(screen, left, top, size), "popup");

        // Beside the content is the white desktop, with the shadow over it where the window can be transparent. At an edge of the display it is on the left.
        var isTransparent = popup.Metrics!.Value.IsTransparent;
        var isLeft = left + size.Width + 40 >= screen.Width;
        var row = top + (size.Height / 2);
        var (beside, far) = isLeft ? (left - 3, left - 40) : (left + size.Width + 2, left + size.Width + 40);
        var (near, white) = (screen.GetRow(row).Slice(beside * 4, 3).ToArray(), screen.GetRow(row).Slice(far * 4, 3).ToArray());
        CheckRun.IsTrue(isTransparent ? near[0] is > 60 and < 250 && near[0] == near[1] : near[0] == 255, $"{(isTransparent ? "a" : "no")} shadow: {string.Join(", ", near)}");
        CheckRun.IsTrue(white[0] == 255, $"white: {string.Join(", ", white)}");
    }

    /// <summary>Takes a picture of the content of the popup from the screen, or gets <see langword="null"/> where a program cannot do it.</summary>
    internal static async Task<Bitmap?> TakePopup(CheckRun run, Window window, Layer layer)
    {
        if (run.User.TakeScreen() is not { } screen)
        {
            return null;
        }

        var (left, top, size) = await FindOnScreen(run, window, layer);
        return Cut(screen, left, top, size);
    }

    private static async Task<(int Left, int Top, Size32 Size)> FindOnScreen(CheckRun run, Window window, Layer layer)
    {
        var (x, y) = await run.Platform.Do(() =>
        {
            SDL_GetWindowPosition(run.Platform.Get(window).Inner.NativeWindow, out var left, out var top);
            return (left, top);
        });
        var (place, size, scale) = (layer.Content.GetPositionInWindow(), layer.Content.Size, window.Scale);
        return (x + (int)Math.Round(place.X * scale), y + (int)Math.Round(place.Y * scale), new Size32((int)Math.Round(size.Width * scale), (int)Math.Round(size.Height * scale)));
    }

    internal static Bitmap Cut(Bitmap screen, int left, int top, Size32 size)
        => new(size, screen.Format, screen.Alpha, screen.Pixels[((top * screen.Stride) + (left * 4))..], screen.Stride);

    /// <summary>Strong colors, each at another height.</summary>
    private sealed class Stripes : Visual
    {
        private static readonly Color[] s_colors = [Color.Parse("#D00000"), Color.Parse("#0040D0"), Color.Parse("#008000")];

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(160, 900));

        protected override void OnRender(DrawContext context)
        {
            for (var i = 0; i < 30; i++)
            {
                context.Recorder.FillRect(RectF64.FromSize(0, i * 30, context.Bounds.Width, 30), s_colors[i % s_colors.Length]);
            }
        }
    }
}

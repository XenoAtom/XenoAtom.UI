// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>Windows that are not like the others: a tool, one without a frame, one with a shape. And where a window opens.</summary>
internal static class KindChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } =
        [("kind-place", OpensAtItsOwner), ("kind-leave", LeavesItsArea), ("kind-flags", TellsTheSystem), ("kind-moved", MovesWithItsContent), ("kind-menu", HasTheMenuOfTheApp), ("kind-shape", ShowsWhatIsBehind), ("kind-shape-first", HasAShapeAsTheFirstWindow)];

    private static void OpensAtItsOwner(CheckOptions options)
    {
        var button = new Button("Tools");
        CheckRun.Start(options, () => CreateMain(button), async (run, window) =>
        {
            await run.ShowsItsScene(window);
            if (run.Platform.Driver == "wayland")
            {
                throw new CheckSkippedException("With Wayland the compositor chooses the place, and nobody learns it.");
            }

            var application = window.Application!;
            var main = await GetBounds(run, window);
            var question = new Window("Question") { Width = 200, Height = 100, Owner = window };
            application.Show(question);
            await run.ShowsItsScene(question);
            var asked = await GetBounds(run, question);
            CheckRun.IsTrue(IsNear(asked.X + (asked.Width / 2), main.X + (main.Width / 2)) && IsNear(asked.Y + (asked.Height / 2), main.Y + (main.Height / 2)), $"{asked} is in the middle of {main}");
            question.Close();

            var tool = new Window("Tools") { Width = 120, Height = 160, Owner = window, IsTool = true };
            application.Show(tool, button);
            await run.ShowsItsScene(tool);
            var (found, place) = (await GetBounds(run, tool), button.GetPositionInWindow());
            var steps = main.Width / window.Size.Width;
            CheckRun.IsTrue(IsNear(found.X, main.X + ((place.X + button.Size.Width) * steps)) && IsNear(found.Y, main.Y + (place.Y * steps)), $"{found} is beside the button at {place} of {main}");
        });
    }

    private static void LeavesItsArea(CheckOptions options)
    {
        var area = new WindowArea { Margin = new InsetsF64(30, 20, 10, 10) };
        CheckRun.Start(options, () => new Window("Main") { Width = 420, Height = 300, Content = area }, async (run, window) =>
        {
            await run.ShowsItsScene(window);
            if (run.Platform.Driver == "wayland")
            {
                throw new CheckSkippedException("With Wayland the compositor chooses the place, and nobody learns it.");
            }

            var letter = new Window("Letter") { FrameKind = WindowFrameKind.None };
            area.Show(letter);
            area.SetPlace(letter, RectF64.FromSize(100, 60, 200, 120));
            await run.ShowsItsScene(window);
            var main = await GetBounds(run, window);
            var (corner, steps) = (area.GetPositionInWindow(), main.Width / window.Size.Width);
            window.Application!.Show(letter);
            await run.ShowsItsScene(letter);
            var found = await GetBounds(run, letter);
            CheckRun.IsTrue(IsNear(found.X, main.X + ((corner.X + 100) * steps)) && IsNear(found.Y, main.Y + ((corner.Y + 60) * steps)), $"{found} is where the window was in {main}");
            CheckRun.IsTrue(IsNear(found.Width, 200 * steps) && IsNear(found.Height, 120 * steps), $"{found} has the size that the window had");

            // Beside its owner there is room for a tool.
            var tool = new Window("Tools") { Width = 120, Height = 160, Owner = window, IsTool = true, FrameKind = WindowFrameKind.None };
            window.Application!.Show(tool);
            await run.ShowsItsScene(tool);
            var side = await GetBounds(run, tool);
            CheckRun.IsTrue(side.X >= main.X + main.Width || side.X + side.Width <= main.X, $"{side} is beside {main}");
        });
    }

    private static void TellsTheSystem(CheckOptions options)
        => CheckRun.Start(options, () => CreateMain(new Button("Tools")), async (run, window) =>
        {
            await run.ShowsItsScene(window);
            var tool = new Window("Tools") { Width = 160, Height = 120, Owner = window, IsTool = true, CanResize = false, IsAlwaysOnTop = true };
            window.Application!.Show(tool);
            await run.ShowsItsScene(tool);
            CheckRun.AreEqual(SDL_WindowFlags.SDL_WINDOW_UTILITY | SDL_WindowFlags.SDL_WINDOW_ALWAYS_ON_TOP, await GetFlags());
            tool.CanResize = true;
            tool.IsAlwaysOnTop = false;
            // Wayland has no way to say that a window stays on top, and SDL keeps what it was told first.
            var changed = run.Platform.Driver == "wayland" ? SDL_WindowFlags.SDL_WINDOW_ALWAYS_ON_TOP : 0;
            await run.Until(() => (GetFlags().Result & ~changed) == (SDL_WindowFlags.SDL_WINDOW_UTILITY | SDL_WindowFlags.SDL_WINDOW_RESIZABLE));
            await run.ShowsItsScene(tool);

            Task<SDL_WindowFlags> GetFlags() => run.Platform.Do(() => SDL_GetWindowFlags(run.Platform.Get(tool).Inner.NativeWindow)
                & (SDL_WindowFlags.SDL_WINDOW_UTILITY | SDL_WindowFlags.SDL_WINDOW_ALWAYS_ON_TOP | SDL_WindowFlags.SDL_WINDOW_RESIZABLE));
        });

    private static void MovesWithItsContent(CheckOptions options)
    {
        var clicks = 0;
        var button = new Button("Stop").Click(() => clicks++);
        CheckRun.Start(options, () => new Window("Player") { Width = 240, Height = 120, TitleBar = null, FrameKind = WindowFrameKind.None, IsMovedByContent = true, Content = CreateContent(button) }, async (run, window) =>
        {
            await run.ShowsItsScene(window);
            if (!run.User.CanActivate)
            {
                return;
            }

            run.User.Click(button);
            await run.Until(() => clicks == 1);
            if (run.Platform.Driver == "wayland")
            {
                throw new CheckSkippedException("Nobody knows with Wayland where a window is.");
            }

            var before = await GetBounds(run, window);
            run.User.Move(window, new PointF64(180, 90));
            run.User.Press(PointerButton.Left);
            for (var i = 1; i <= 10; i++)
            {
                run.User.MoveOnScreen(before.X + 180 + (i * 6), before.Y + 90 + (i * 4));
                await Task.Delay(20);
            }

            run.User.Release(PointerButton.Left);
            await run.Until(() => GetBounds(run, window).Result != before);
            await run.Settle();
            var after = await GetBounds(run, window);
            CheckRun.IsTrue(Math.Abs(after.X - before.X - 60) <= 10 && Math.Abs(after.Y - before.Y - 40) <= 10, $"from {before} to {after}");
            CheckRun.AreEqual((before.Width, before.Height), (after.Width, after.Height));
            run.User.Click(button);
            await run.Until(() => clicks == 2);
        });
    }

    // The content moves this window and is no title, so a right click on it opens the menu of the app and not the one of the system.
    private static void HasTheMenuOfTheApp(CheckOptions options)
    {
        var text = new TextBlock("Now playing");
        var opened = 0;
        CheckRun.Start(options, () => new Window("Player") { Width = 240, Height = 160, IsMovedByContent = true, Content = text }.ContextMenu(CreateMenu), async (run, window) =>
        {
            await run.ShowsItsScene(window);
            if (!run.User.CanActivate)
            {
                return;
            }

            run.User.Move(window, RealUser.GetCenter(text));
            run.User.Press(PointerButton.Right);
            await run.Settle();
            run.User.Release(PointerButton.Right);
            await run.Until(() => opened == 1);
        });

        Menu CreateMenu()
        {
            opened++;
            return new Menu(new MenuItem("Next song", static () => { }));
        }
    }

    private static void ShowsWhatIsBehind(CheckOptions options)
        => CheckRun.Start(options, () => CreateMain(new Button("Shape")), async (run, window) =>
        {
            await run.ShowsItsScene(window);
            var shape = CreateShape();
            shape.Owner = window;
            window.Application!.Show(shape);
            await VerifyShape(run, shape);
        });

    private static void HasAShapeAsTheFirstWindow(CheckOptions options) => CheckRun.Start(options, CreateShape, VerifyShape);

    private static async Task VerifyShape(CheckRun run, Window shape)
    {
        await run.Settle();
        var isTransparent = run.Platform.Get(shape).Metrics!.Value.IsTransparent;
        Console.WriteLine($"         shape: transparent {isTransparent}.");
        CheckRun.AreEqual((shape.Application!.Features & PlatformFeatures.Transparency) != 0, isTransparent);
        if (run.User.TakeScreen() is not { } screen || run.Platform.Driver == "wayland")
        {
            return;
        }

        // The corner has what the screen has beside the window, and the middle has the plate.
        run.Keep(screen, "shape");
        var picture = screen.ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque);
        var place = await GetBounds(run, shape);
        CheckRun.AreEqual(GetPixel(place.X - 3, place.Y - 3), GetPixel(place.X + 3, place.Y + 3));
        CheckRun.IsTrue(GetPixel(place.X - 3, place.Y - 3) != GetPixel(place.X + (place.Width / 2), place.Y + (place.Height / 2)));

        uint GetPixel(int x, int y) => BitConverter.ToUInt32(picture.Pixels[((y * picture.Stride) + (x * 4))..]);
    }

    private static Window CreateShape() => new("Shape") { Width = 200, Height = 200, TitleBar = null, FrameKind = WindowFrameKind.None, IsTransparent = true, Content = new Disc { Width = 200, Height = 200 } };

    private static Window CreateMain(Visual content) => new("Main") { Width = 420, Height = 300, Content = CreateContent(content) };

    private static Grid CreateContent(Visual content) => new Grid().Columns(Track.Fixed(20), Track.Auto).Rows(Track.Fixed(20), Track.Auto).Cell(1, 1, content);

    private static bool IsNear(double a, double b) => Math.Abs(a - b) <= 2;

    private static Task<(int X, int Y, int Width, int Height)> GetBounds(CheckRun run, Window window) => run.Platform.Do(() =>
    {
        var handle = run.Platform.Get(window).Inner.NativeWindow;
        SDL_GetWindowPosition(handle, out var x, out var y);
        SDL_GetWindowSize(handle, out var width, out var height);
        return (x, y, width, height);
    });

    private sealed class Disc : Visual
    {
        protected override void OnRender(Rendering.DrawContext context) => context.Fill(new RectF64(default, Size), Size.Width / 2, ThemeColor.Accent);
    }
}

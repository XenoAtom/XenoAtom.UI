// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Studio;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Metal;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>The 3D scene of the gallery in a real window, with a button over it.</summary>
internal static class SceneChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("scene", ShowsAScene), ("scene-size", KeepsItsSize)];

    private static void ShowsAScene(CheckOptions options)
    {
        var (isRunning, clicks) = (new State<bool>(false), 0);
        var (view, state, getReport) = Create();
        view.CornerRadius = 16;
        view.IsRunning(() => isRunning.Value);
        var last = default(PointF64);
        view.PointerPressed += (_, ref e) => (e.IsHandled, last) = (true, e.GetPosition(view));
        view.PointerMoved += (_, ref e) =>
        {
            if (e.HeldButtons == PointerButtons.Left)
            {
                var next = e.GetPosition(view);
                state.Value = state.Peek() with { Camera = state.Peek().Camera.Orbit((next.X - last.X) * .01, 0) };
                last = next;
            }
        };
        var button = new Button("Over it") { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new InsetsF64(20) };
        button.Click(() => clicks++);
        CheckRun.Start(options, () => new Window("Scene") { Width = 560, Height = 360, Content = new ZStack(view, button) { Padding = new InsetsF64(10) } }, async (run, window) =>
        {
            if (run.IsSoftware)
            {
                await run.Until(() => view.Status == SceneStatus.NotSupported);
                await run.ShowsItsScene(window);
                return;
            }

            // The meshes come from another thread.
            await run.Until(() => getReport() is not null);
            CheckRun.AreEqual(SceneStatus.Shown, view.Status);
            await run.ShowsItsScene(window);
            state.Value = state.Peek() with { Selected = 2, Background = Color.FromSrgb(0x15, 0x17, 0x1C) };
            await run.ShowsItsScene(window);

            // It runs, and after a pause each image is the last one.
            var images = getReport()!.Images;
            isRunning.Value = true;
            await run.Until(() => getReport()!.Images > images + 3);
            isRunning.Value = false;
            await run.ShowsItsScene(window);
            if (run.User.CanActivate)
            {
                run.User.Click(button);
                await run.Until(() => clicks == 1);
                var yaw = state.Peek().Camera.Yaw;
                var place = view.GetPositionInWindow();
                run.User.Move(window, new PointF64(place.X + 60, place.Y + 60));
                run.User.Press(PointerButton.Left);
                run.User.Move(window, new PointF64(place.X + 120, place.Y + 60));
                run.User.Move(window, new PointF64(place.X + 160, place.Y + 60));
                await run.Until(() => Math.Abs(state.Peek().Camera.Yaw - yaw) > .9);
                run.User.Release(PointerButton.Left);
                await run.ShowsItsScene(window);
            }
        });
    }

    /// <summary>While somebody drags the edge of the window, each image has the size of its view.</summary>
    private static void KeepsItsSize(CheckOptions options)
    {
        var (view, _, getReport) = Create();
        CheckRun.Start(options, () => new Window("Scene size") { Width = 400, Height = 300, Content = view }, async (run, window) =>
        {
            if (run.IsSoftware)
            {
                throw new CheckSkippedException("There is no image without a GPU.");
            }

            await run.Until(() => getReport() is not null);
            if (run.User.CanActivate)
            {
                run.User.Resize(window, [new(430, 310), new(470, 330), new(520, 360), new(500, 340)]);
                await run.Until(() => window.Size == new SizeF64(500, 340));
            }

            await run.Settle();
            await run.Until(() => getReport()!.Size.Width == (int)Math.Round(view.Size.Width * window.Scale));
            await run.ShowsItsScene(window);

            // Half of the pixels in each direction
            view.ResolutionScale = .5;
            await run.Until(() => getReport()!.Size.Width == (int)Math.Round(view.Size.Width * window.Scale * .5));
        });
    }

    private static (SceneView<StudioState> View, State<StudioState> State, Func<StudioReport?> GetReport) Create()
    {
        StudioReport? report = null;
        var state = new State<StudioState>(new(StudioState.Items, 0, StudioState.Start, -55, true, true, Color.FromSrgb(0xEC, 0xEE, 0xF2), Color.FromSrgb(0x2F, 0x6B, 0xFF)));
        var vulkan = new VulkanStudio(value => report = value);
        var view = new SceneView<StudioState>(() => state.Value, MetalGraphics.IsSupported ? [new MetalStudio(value => report = value), vulkan] : [vulkan]) { Name = "Studio" };
        return (view, state, () => report);
    }
}

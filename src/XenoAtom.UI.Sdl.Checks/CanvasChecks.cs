// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>A canvas in a real window: what is drawn after a zoom and a move, and a pen that leaves the window.</summary>
internal static class CanvasChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("canvas", MovesAndZooms), ("canvas-pen", DrawsWithAPen)];

    private static void MovesAndZooms(CheckOptions options)
    {
        Card one = new("One") { Area = RectF64.FromSize(40, 40, 120, 60) }, two = new("Two") { Area = RectF64.FromSize(260, 160, 120, 60) };
        var canvas = new Canvas { Name = "Plan", CanNavigate = true, Nodes = { one, two }, Ground = context => context.Line(one.Area.Center, two.Area.Center, 2, ThemeColor.InkFaint) };
        CheckRun.Start(options, () => new Window("Canvas") { Width = 560, Height = 320, Content = canvas }, async (run, window) =>
        {
            await run.ShowsItsScene(window);
            (canvas.Zoom, canvas.Origin) = (1.7, new PointF64(20.3, 11.7));
            await run.ShowsItsScene(window);
            (canvas.Zoom, canvas.Origin) = (1, default);
            await run.Settle();
            if (!run.User.CanActivate)
            {
                // Nobody plays the user with Wayland.
                return;
            }

            await Drag(run, () => At(canvas, one.Area.Center), 80, 60);
            await run.Until(() => one.Area.TopLeft == new PointF64(120, 100) && !one.IsMoving);
            await run.ShowsItsScene(window);
            await Drag(run, () => At(canvas, new PointF64(400, 60)), -100, 20);
            await run.Until(() => canvas.Origin == new PointF64(100, -20));
            await run.ShowsItsScene(window);

            // The point below the pointer stays there.
            run.User.Move(window, At(canvas, canvas.ToView(two.Area.Center)));
            run.User.Wheel(-3);
            await run.Until(() => canvas.Zoom > 1.9);
            var place = canvas.ToView(two.Area.Center);
            CheckRun.IsTrue(Math.Abs(place.X - 220) <= 1 && Math.Abs(place.Y - 210) <= 1, $"The place below the pointer has moved to {place}.");
            await run.ShowsItsScene(window);

            async Task Drag(CheckRun run, Func<PointF64> from, double x, double y)
            {
                var start = from();
                run.User.Move(window, start);
                run.User.Press(PointerButton.Left);
                for (var i = 1; i <= 4; i++)
                {
                    run.User.Move(window, new PointF64(start.X + (x * i / 4), start.Y + (y * i / 4)));
                    await Task.Delay(30);
                }

                run.User.Release(PointerButton.Left);
            }
        });
    }

    /// <summary>The app takes the press, so it hears of the pointer until the button is up, also outside of the window.</summary>
    private static void DrawsWithAPen(CheckOptions options)
    {
        var (points, isDown) = (new BindableList<PointF64>(), false);
        var canvas = new Canvas
        {
            Name = "Page",
            Overlay = context =>
            {
                for (var i = 1; i < points.Count; i++)
                {
                    context.Line(points[i - 1], points[i], 4, ThemeColor.Accent);
                }
            },
        };
        canvas.PointerPressed += (_, ref e) => (e.IsHandled, isDown) = (true, true);
        canvas.PointerMoved += (_, ref e) =>
        {
            if (isDown)
            {
                points.Add(canvas.ToPlane(e.GetPosition(canvas)));
            }
        };
        canvas.PointerReleased += (_, ref _) => isDown = false;
        CheckRun.Start(options, () => new Window("Pen") { Width = 400, Height = 240, Content = canvas }, async (run, window) =>
        {
            await run.ShowsItsScene(window);
            if (!run.User.CanActivate)
            {
                points.AddRange([new(20, 20), new(200, 120), new(380, 30)]);
                await run.ShowsItsScene(window);
                return;
            }

            run.User.Move(window, At(canvas, new PointF64(60, 60)));
            run.User.Press(PointerButton.Left);
            foreach (var x in (ReadOnlySpan<double>)[120, 240, 360, 480])
            {
                run.User.Move(window, At(canvas, new PointF64(x, 60 + (x / 4))));
            }

            await run.Until(() => points.Count > 0 && points[^1].X > canvas.Size.Width);
            run.User.Release(PointerButton.Left);
            await run.Until(() => !isDown);
            await run.ShowsItsScene(window);
        });
    }

    private static PointF64 At(Canvas canvas, PointF64 place)
    {
        var origin = canvas.GetPositionInWindow();
        return new PointF64(origin.X + place.X, origin.Y + place.Y);
    }

    private sealed class Card : CanvasNode
    {
        public Card(string name) => (Name, CanMove, CornerRadius) = (name, true, 8);

        protected override void OnDraw(CanvasContext context)
        {
            context.Surface(context.Bounds, CornerRadius, ThemeColor.Float, Relief.Float);
            context.Text(Name, context.Bounds.Deflate(10), TextKind.LabelStrong, ThemeColor.Ink);
        }
    }
}

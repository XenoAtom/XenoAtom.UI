// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SDL3;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>A window that draws its own title.</summary>
internal static class TitleChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("title", MovesWithItsTitle)];

    private static void MovesWithItsTitle(CheckOptions options)
    {
        var clicks = 0;
        var button = new Button("Menu").Click(() => clicks++);
        CheckRun.Start(options, () => new Window("Title") { Width = 320, Height = 160, FrameKind = WindowFrameKind.Content, Content = new TitleBar(button) }, async (run, window) =>
        {
            var handle = run.Platform.Get(window).Inner.NativeWindow;
            CheckRun.IsTrue((window.Application!.Features & PlatformFeatures.WindowParts) != 0);
            CheckRun.AreEqual(new SizeF64(320, 160), window.Size);
            await run.ShowsItsScene(window);
            var isMac = OperatingSystem.IsMacOS();
            CheckRun.AreEqual(isMac, window.SystemButtons.Width > 0, $"SystemButtons {window.SystemButtons}");
            var borders = await run.Platform.Do(() =>
            {
                SDL.GetWindowBordersSize(handle, out var top, out var left, out var bottom, out var right);
                return (top, left, bottom, right);
            });
            CheckRun.AreEqual((0, 0, 0, 0), borders);
            CheckRun.IsTrue(button.GetPositionInWindow().X >= window.SystemButtons.Right);
            CheckRun.IsTrue(run.User.ReachesContent(window, RealUser.GetCenter(button)));
            CheckRun.IsTrue(!isMac || !run.User.ReachesContent(window, new PointF64(18, 14)), "The system takes its own buttons.");
            Console.WriteLine($"         title: the system has its buttons at {window.SystemButtons}.");
            if (!run.User.CanActivate)
            {
                return;
            }

            run.User.Click(button);
            await run.Until(() => clicks == 1);

            // The window follows the pointer at its title.
            var before = await GetPlace();
            await Drag(new PointF64(200, 15), new PointF64(260, 55));
            await run.Until(() => GetPlace().Result != before);
            await run.Settle();
            var after = await GetPlace();
            CheckRun.IsTrue(Math.Abs(after.X - before.X - 60) <= 10 && Math.Abs(after.Y - before.Y - 40) <= 10, $"from {before} to {after}");
            CheckRun.AreEqual(1, clicks);

            // And its size at the corner.
            await Drag(new PointF64(318, 158), new PointF64(378, 198));
            await run.Until(() => window.Size.Width > 340);
            await run.ShowsItsScene(window);

            Task<(int X, int Y)> GetPlace() => run.Platform.Do(() =>
            {
                SDL.GetWindowPosition(handle, out var x, out var y);
                return (x, y);
            });

            async Task Drag(PointF64 from, PointF64 to)
            {
                // The window moves meanwhile, so the way is one on the screen.
                var (x, y) = await GetPlace();
                run.User.Move(window, from);
                run.User.Press(PointerButton.Left);
                for (var i = 1; i <= 10; i++)
                {
                    run.User.MoveOnScreen(x + (int)(from.X + ((to.X - from.X) * i / 10)), y + (int)(from.Y + ((to.Y - from.Y) * i / 10)));
                    await Task.Delay(20);
                }

                run.User.Release(PointerButton.Left);
            }
        });
    }

    /// <summary>A title of 30 units with a button in it.</summary>
    private sealed class TitleBar : Visual
    {
        public TitleBar(Visual content)
        {
            (Height, HorizontalAlignment) = (30, HorizontalAlignment.Stretch);
            AddChild(content);
        }

        protected internal override bool IsPointerTarget => true;

        protected internal override WindowPart? WindowPart => Hosting.WindowPart.Title;

        protected override void OnArrange(ArrangeContext context)
        {
            foreach (var child in Children)
            {
                context.Arrange(child, context.Bounds.Deflate(new InsetsF64(Window!.SystemButtons.Right + 4, 1, 0, 1)));
            }
        }

        protected override void OnRender(DrawContext context)
        {
            context.Fill(context.Bounds, ThemeColor.PlateLow);
            base.OnRender(context);
        }
    }
}

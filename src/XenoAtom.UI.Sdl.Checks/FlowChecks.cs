// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>A long page in a real window: it scrolls, and somebody selects more than there is to see.</summary>
internal static class FlowChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("document-flow", ReadsAndSelects)];

    private static void ReadsAndSelects(CheckOptions options)
    {
        var flow = new DocumentFlow { Name = "Page" };
        for (var i = 0; i < 2000; i++)
        {
            flow.Parts.Add((i % 10) switch
            {
                0 => new TextPart($"Chapter {i / 10}") { Kind = TextKind.Heading },
                4 => new CodePart($"var part = {i};\nShow(part);") { Title = "C#" },
                7 => new VisualPart(() => new Button("In the page")),
                _ => new TextPart($"Part {i} has some words, and as many of them as two lines need at the width of this window, which is not large."),
            });
        }

        CheckRun.Start(options, () => new Window("Page") { Width = 520, Height = 360, Content = flow }, async (run, window) =>
        {
            await run.ShowsItsScene(window);
            flow.GoTo(flow.Parts[1200]);
            await run.Until(() => flow.TopPart == flow.Parts[1200]);
            await run.ShowsItsScene(window);
            if (!run.User.CanActivate)
            {
                // Nobody plays the user with Wayland.
                return;
            }

            run.User.Move(window, new PointF64(200, 180));
            run.User.Wheel(5);
            await run.Until(() => flow.TopPart is { } top && flow.Parts.IndexOf(top) > 1200);
            await run.ShowsItsScene(window);

            // Below the window it goes on by itself, as long as the button is down.
            var first = flow.TopPart!;
            run.User.Move(window, new PointF64(200, 180));
            run.User.Press(PointerButton.Left);
            for (var y = 200; y <= 440; y += 40)
            {
                run.User.Move(window, new PointF64(220, y));
                await Task.Delay(20);
            }

            await run.Until(() => flow.Parts.IndexOf(flow.TopPart!) > flow.Parts.IndexOf(first) + 12);
            run.User.Release(PointerButton.Left);
            await run.Settle();
            var text = flow.GetSelectedText();
            CheckRun.IsTrue(text.Split('\n').Length > 12, $"Only this is selected: {text}");
            await run.ShowsItsScene(window);
            run.User.Type(Key.C, KeyModifiers.Control);
            await run.Settle();
            CheckRun.AreEqual(text, run.User.Clipboard);

            run.User.Type(Key.Home);
            await run.Until(() => flow.TopPart == flow.Parts[0]);
            await run.ShowsItsScene(window);
        });
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.Drawing;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Benchmarks;

/// <summary>What a long page costs when it scrolls and when a text in it grows, and a canvas when somebody moves a node or zooms.</summary>
internal static class Pages
{
    private const string Words = "Some words that are long enough for two lines of the page, because most paragraphs have more than one of them, and end somewhere.";

    public static void Run()
    {
        Console.WriteLine("| Change | Update, median | p99 | Frame, median | All, median | p99 | Allocated | Times |");
        Console.WriteLine("| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        Benchmark.Run("A page of 100,000 parts: 40 further", 500, () =>
        {
            var (page, step) = (CreatePage(100_000), 0);
            return (page, _ => page.ScrollPart.ScrollTo(new PointF64(0, ++step % 200 * 40), Motion.None));
        });
        Benchmark.Run("A page of 100,000 parts: somewhere else", 300, () =>
        {
            var (page, step) = (CreatePage(100_000), 0);
            return (page, _ => page.GoTo(page.Parts[++step * 7919 % 100_000]));
        });
        Benchmark.Run("A page of 100,000 parts: a text at its end grows", 300, () =>
        {
            var (page, step) = (CreatePage(100_000), 0);
            page.FollowsEnd = true;
            var last = new TextPart();
            page.Parts.Add(last);
            var texts = Enumerable.Range(1, 40).Select(static count => (IReadOnlyList<ParagraphRun>)[string.Join(' ', Enumerable.Repeat("word", count * 5))]).ToArray();
            return (page, _ => last.Runs = texts[step++ % texts.Length]);
        });
        Benchmark.Run("A canvas with 500 nodes: one moves", 1000, () =>
        {
            var (canvas, step) = (CreateCanvas(), 0);
            return (canvas, _ => canvas.Nodes[250].Area = RectF64.FromSize(200 + (++step % 100), 200, 60, 30));
        });
        Benchmark.Run("A canvas with 500 nodes: a zoom", 500, () =>
        {
            var (canvas, step) = (CreateCanvas(), 0);
            return (canvas, _ => canvas.Zoom = 1 + (++step % 50 * .01));
        });

        var start = Stopwatch.GetTimestamp();
        var all = CreatePage(100_000);
        Console.WriteLine($"100,000 parts are made in {Stopwatch.GetElapsedTime(start).TotalMilliseconds:N0} ms: {all.Parts.Count}");
    }

    private static DocumentFlow CreatePage(int count)
    {
        var page = new DocumentFlow();
        for (var i = 0; i < count; i++)
        {
            page.Parts.Add(i % 10 == 0 ? new TextPart("A chapter") { Kind = TextKind.Heading } : new TextPart(Words));
        }

        return page;
    }

    private static Canvas CreateCanvas()
    {
        var canvas = new Canvas { CanNavigate = true };
        for (var i = 0; i < 500; i++)
        {
            canvas.Nodes.Add(new Card { Name = "Card", Area = RectF64.FromSize(i % 25 * 70, i / 25 * 40, 60, 30) });
        }

        return canvas;
    }

    private sealed class Card : CanvasNode
    {
        protected override void OnDraw(Rendering.CanvasContext context)
        {
            context.Surface(context.Bounds, 6, ThemeColor.Float, Relief.Float);
            context.Text(Name, context.Bounds.Deflate(6), TextKind.Label, ThemeColor.Ink);
        }
    }
}

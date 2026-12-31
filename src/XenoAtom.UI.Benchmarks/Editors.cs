// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Benchmarks;

/// <summary>What an editor costs that shows a file of 100 MB in a window of 1500 x 900.</summary>
internal static class Editors
{
    private static readonly SizeF64 s_size = new(1500, 900);

    public static void Run()
    {
        Texts.WithFile(static path =>
        {
            for (var i = 0; i < 5; i++)
            {
                Open(path, i);
            }

            Console.WriteLine();
            Console.WriteLine("| Change | Update, median | p99 | Frame, median | All, median | p99 | Allocated | Times |");
            Console.WriteLine("| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
            var content = Texts.ReadAsync(path).GetAwaiter().GetResult();
            foreach (var wraps in new[] { false, true })
            {
                var end = wraps ? ", with wrapping" : "";
                foreach (var (name, part) in new[] { ("start", 0.0), ("middle", .5), ("end", 1) })
                {
                    Run($"A letter at the {name}{end}", content, wraps, 1000, editor =>
                    {
                        editor.GoTo((int)(part * (editor.Document.LineCount - 1)) + 1);
                        return _ => editor.Write("x");
                    });
                }

                Run($"Scroll by 3 lines{end}", content, wraps, 2000, static editor =>
                {
                    editor.GoTo(1_000_000);
                    return i => editor.ScrollPart.ScrollBy(0, 57, Motion.None);
                });
                Run($"Scroll by a page{end}", content, wraps, 500, static editor =>
                {
                    editor.GoTo(1_000_000);
                    return i => editor.ScrollPart.ScrollBy(0, 860, Motion.None);
                });
                Run($"Go to any line{end}", content, wraps, 500, static editor =>
                {
                    var random = new Random(1);
                    return _ => editor.GoTo(random.Next(editor.Document.LineCount) + 1);
                });
            }

            var line = new TextContent(new TextSnapshot(string.Concat(Enumerable.Repeat("{\"id\":12345}, ", 750_000))), content.Format);
            foreach (var wraps in new[] { false, true })
            {
                Run($"A letter in a line of 10 MB{(wraps ? ", with wrapping" : "")}", line, wraps, 500, static editor =>
                {
                    editor.GoTo(1, 5_000_000);
                    return _ => editor.Write("x");
                });
            }
        });
    }

    private static void Run(string name, TextContent content, bool wraps, int count, Func<DocumentEditor, Action<int>> prepare)
        => Benchmark.Run(name, count, s_size, () =>
        {
            var editor = new CodeEditor(new TextDocument(content)) { WrapsLines = wraps };
            Action<int>? change = null;
            var i = 0;
            return (editor, _ => (change ??= prepare(editor))(i++));
        });

    /// <summary>Opens the file, and measures when the first page is there and how long a turn of the app takes while the rest is read.</summary>
    private static void Open(string path, int round)
    {
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        var memory = Environment.WorkingSet;
        using var app = new BenchmarkApplication(new Window("Benchmark") { Width = s_size.Width, Height = s_size.Height, Content = new CodeEditor(new TextDocument("A text before it, so the fonts are there.")) }, drawsPixels: false);
        var start = Stopwatch.GetTimestamp();
        var document = TextDocument.Open(new FileGrant(path));
        app.Window.Content = new CodeEditor(document);
        while (document.Length == 0)
        {
            app.TurnOnce();
        }

        app.TurnOnce();
        var first = Stopwatch.GetElapsedTime(start);
        var read = document.Length;
        var longest = TimeSpan.Zero;
        while (document.IsLoading)
        {
            var turn = Stopwatch.GetTimestamp();
            app.TurnOnce();
            longest = TimeSpan.FromTicks(Math.Max(longest.Ticks, Stopwatch.GetElapsedTime(turn).Ticks));
        }

        var all = Stopwatch.GetElapsedTime(start);
        document.Loading.GetAwaiter().GetResult();
        Console.WriteLine($"Open {round + 1}: the first page after {first.TotalMilliseconds:F1} ms with {read / 1e6:F1} MB, all after {all.TotalMilliseconds:F0} ms, the longest turn {longest.TotalMilliseconds:F1} ms, {(Environment.WorkingSet - memory) / 1e6:F0} MB more in memory for {new FileInfo(path).Length / 1e6:F0} MB");
    }
}

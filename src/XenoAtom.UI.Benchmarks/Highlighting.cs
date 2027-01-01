// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using Gallery.Code;
using Tint.Grammars;
using Tint.Themes;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Text;
using XenoAtom.UI.Tint;

namespace XenoAtom.UI.Benchmarks;

/// <summary>Separates the cost on the tokenizer thread from that on the thread of the editor.</summary>
internal static class Highlighting
{
    private const string Code = """
        public static string Describe(int count)
        {
            /* The name can go
               over several lines. */
            return $"{count} samples";
        }
        """;

    public static void Run()
    {
        var lines = Code.ReplaceLineEndings("\n").Split('\n');
        var spans = new List<TextColorSpan>();
        Console.WriteLine("| C# | First line | Warm µs/line | Bytes/line | State only µs/line | Bytes/line |");
        Console.WriteLine("| :--- | ---: | ---: | ---: | ---: | ---: |");
        Measure("Gallery", static () => CSharpColorizer.Default);
        Measure("Tint", static () => new TintColorizer(TintGrammars.CSharp));
        Measure("Tint Dark+", static () => new TintColorizer(TintGrammars.CSharp, TintThemes.DarkPlus));

        Console.WriteLine();
        Console.WriteLine("| UI change | Update, median | p99 | Frame, median | All, median | p99 | Allocated | Times |");
        Console.WriteLine("| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        var colorizer = new TintColorizer(TintGrammars.CSharp);
        foreach (var count in new[] { 1_000, 100_000, 1_000_000 })
        {
            var text = new TextDocument(string.Join('\n', Enumerable.Repeat("var sample = Get(42); // audio", count)));
            Benchmark.Run($"Type at the middle of {count:N0} lines", 250, () =>
            {
                var editor = new CodeEditor(text) { Colorizer = colorizer };
                editor.GoTo(count / 2);
                return (editor, _ => editor.Write("x"));
            });
            Benchmark.Run($"Jump in {count:N0} lines", 250, () =>
            {
                var editor = new CodeEditor(text) { Colorizer = colorizer };
                var random = new Random(1);
                return (editor, _ => editor.GoTo(random.Next(count) + 1));
            });
        }

        void Measure(string name, Func<ITextColorizer> create)
        {
            var start = Stopwatch.GetTimestamp();
            var scanner = create();
            scanner.ColorLine(lines[0], default, new TextColorSpans(spans));
            var first = Stopwatch.GetElapsedTime(start);
            _ = Scan(scanner, true);
            var paint = Scan(scanner, true);
            var state = Scan(scanner, false);
            Console.WriteLine($"| {name} | {first.TotalMilliseconds:F2} ms | {paint.Time:F2} | {paint.Bytes:F1} | {state.Time:F2} | {state.Bytes:F1} |");
        }

        (double Time, double Bytes) Scan(ITextColorizer scanner, bool paint)
        {
            const int Repeats = 2000;
            var sink = new TextColorSpans(paint ? spans : null);
            var state = default(TextColorState);
            var bytes = GC.GetAllocatedBytesForCurrentThread();
            var start = Stopwatch.GetTimestamp();
            for (var i = 0; i < Repeats; i++)
            {
                foreach (var line in lines)
                {
                    spans.Clear();
                    state = scanner.ColorLine(line, state, sink);
                }
            }

            var time = Stopwatch.GetElapsedTime(start);
            var count = Repeats * lines.Length;
            return (time.TotalMicroseconds / count, (GC.GetAllocatedBytesForCurrentThread() - bytes) / (double)count);
        }
    }
}

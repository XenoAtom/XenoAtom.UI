// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Benchmarks;

/// <summary>What a log costs that gets 100,000 lines each second, in a window of 1920 x 1080. This is 1,667 lines for each frame, so all rows show other lines each time.</summary>
internal static class Log
{
    private const int LinesInFrame = 1667;
    private static readonly SizeF64 s_size = new(1920, 1080);

    private static readonly string[] s_texts =
    [
        "Address 192.168.1.24 from the router, valid for 86400 seconds, and the next question comes after half of it",
        "GET /api/v2/packages/xenoatom.ui/versions 200 in 12.4 ms, 18211 bytes",
        "\e[32mok\e[0m \e[1mLayoutTests\e[0m.Grid_SharesItsRoom \e[90m[3 ms]\e[0m",
        "Wi-Fi: joined \"cedar\", channel 36",
    ];

    public static void Run()
    {
        RunWriter(1);
        RunWriter(8);
        Console.WriteLine();
        Console.WriteLine($"| Change | Update, median | p99 | Frame, median | All, median | p99 | Allocated | Times |");
        Console.WriteLine($"| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        Run("1,667 new lines", static view => view);
        Run("1,667 new lines, that wrap", static view => view.Wrapping(TextWrapping.Wrap));
        Run("1,667 new lines, half of them hidden", static view => view.Filter(static line => (line.Number & 1) == 0));
        Run("1,667 new lines, while somebody reads old ones", static view => view.IsFollowing(false));
        Run("One new line", static view => view, linesInFrame: 1);

        // Nothing is found, so it looks at each line of 64 MiB.
        Benchmark.Run("A search through the whole log", 100, s_size, static () =>
        {
            var view = new LogView(CreateFull()) { SearchText = "nowhere" };
            return (view, _ => view.FindNext());
        });
    }

    private static void Run(string name, Func<LogView, LogView> prepare, int linesInFrame = LinesInFrame) => Benchmark.Run(name, 600, s_size, () =>
    {
        var document = CreateFull();
        var view = prepare(new LogView(document));
        var last = -1L;
        return (view, app =>
        {
            Write(document, linesInFrame);
            app.Show();
            var number = document[document.Count - 1].Number;
            if (number == last)
            {
                throw new InvalidOperationException("The lines have not come.");
            }

            last = number;
        });
    });

    private static LogDocument CreateFull()
    {
        var document = new LogDocument();
        while (document.Count == 0 || document[0].Number == 0)
        {
            Write(document, 10_000);
        }

        return document;
    }

    private static void Write(LogDocument document, int count)
    {
        for (var i = 0; i < count; i++)
        {
            document.Add((i % 50) == 0 ? LogSeverity.Warning : LogSeverity.Info, "network", s_texts[i % s_texts.Length]);
        }
    }

    /// <summary>Measures how long a thread needs for a line.</summary>
    private static void RunWriter(int threads)
    {
        const int Lines = 1_000_000;
        var document = CreateFull();
        var start = Stopwatch.GetTimestamp();
        var writers = Enumerable.Range(0, threads).Select(_ => new Thread(() => Write(document, Lines / threads))).ToArray();
        foreach (var writer in writers)
        {
            writer.Start();
        }

        foreach (var writer in writers)
        {
            writer.Join();
        }

        Console.WriteLine($"{threads} threads write {Lines:N0} lines: {Stopwatch.GetElapsedTime(start).TotalNanoseconds / Lines:N0} ns for each line");
    }
}

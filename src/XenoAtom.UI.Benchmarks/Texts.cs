// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Benchmarks;

/// <summary>What the steps of an editor cost in a text of 100 MB, without a view.</summary>
internal static class Texts
{
    private const int Length = 100_000_000;

    public static void Run() => WithFile(Run);

    /// <summary>Makes a file of 100 MB, which looks like code, and removes it again.</summary>
    public static void WithFile(Action<string> action)
    {
        var path = Path.Combine(Path.GetTempPath(), $"xaui-{Environment.ProcessId}.txt");
        try
        {
            Write(path);
            action(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static void Run(string path)
    {
        var before = GetMemory();
        TextContent content = null!;
        Console.WriteLine("| Text of 100 MB | Median | p99 | Allocated |");
        Console.WriteLine("| :--- | ---: | ---: | ---: |");
        Measure("Read the file", 5, _ => content = ReadAsync(path).GetAwaiter().GetResult());
        var document = new TextDocument(content);
        content = null!;
        Console.WriteLine($"| Memory, of {new FileInfo(path).Length / 1e6:F0} MB | {(GetMemory() - before) / 1e6:F0} MB | | |");

        var random = new Random(1);
        Measure("Find a line", 20_000, _ => document.GetLine(random.Next(document.LineCount)));
        Measure("Find the line of a place", 20_000, _ => document.GetLineIndex(random.Next(document.Length)));
        var buffer = new char[200];
        Measure("Copy a line", 20_000, _ =>
        {
            var line = document.GetLine(random.Next(document.LineCount));
            document.CopyTo(line.Start, buffer.AsSpan(0, Math.Min(line.Length, buffer.Length)));
        });
        foreach (var (name, place) in new[] { ("start", 0), ("middle", document.Length / 2), ("end", document.Length) })
        {
            Measure($"Insert a letter at the {name}", 2_000, i => document.Insert(place + i, "x"));
        }

        Measure("Insert a letter anywhere", 20_000, _ => document.Insert(random.Next(document.Length), "x"));
        Measure("A snapshot, and a letter after it", 2_000, i =>
        {
            _ = document.CurrentSnapshot;
            document.Insert(document.Length / 2, "x");
        });
        Measure("Undo", 5_000, _ => document.Undo());
        Measure("Redo", 5_000, _ => document.Redo());
        Measure("Look at each line for a word", 5, _ => Search(document.CurrentSnapshot));
        foreach (var (name, search) in new[]
        {
            ("a word", new TextSearch("nowhere", TextSearchOptions.MatchesCase)),
            ("a word, large or small", new TextSearch("nowhere", TextSearchOptions.None)),
            ("a pattern", new TextSearch(@"nowhere\d+", TextSearchOptions.Pattern)),
        })
        {
            Measure($"Search for {name}", 5, _ => search.FindNext(document.CurrentSnapshot, 0));
        }

        var many = new TextSearch("value", TextSearchOptions.MatchesCase);
        var matches = new List<TextRange>(100_000);
        Measure("Find 100,000 matches", 5, _ =>
        {
            matches.Clear();
            many.FindAll(document.CurrentSnapshot, 0, document.Length, matches, 100_000);
        });
        Measure("Save the file", 5, _ =>
        {
            using var stream = File.Create(path);
            new TextContent(document.CurrentSnapshot, document.Format).WriteAsync(stream).GetAwaiter().GetResult();
        });
    }

    private static int Search(TextSnapshot snapshot)
    {
        var count = 0;
        using var lines = snapshot.ReadLines(0);
        while (lines.MoveNext())
        {
            count += lines.Text.Contains("nowhere", StringComparison.Ordinal) ? 1 : 0;
        }

        return count;
    }

    public static async Task<TextContent> ReadAsync(string path)
    {
        await using var stream = await new FileGrant(path).OpenReadAsync();
        return await TextContent.ReadAsync(stream);
    }

    private static void Write(string path)
    {
        using var writer = new StreamWriter(path);
        for (var (line, length) = (0, 0); length < Length; line++)
        {
            var text = (line % 5) switch
            {
                0 => "",
                1 => "    /// <summary>Gets the number of characters of a line, without its line break.</summary>",
                2 => "    {",
                3 => $"        var value{line} = Compute(source, {line}, \"text\");",
                _ => "        return value.Length > 0 ? value : throw new InvalidOperationException(\"There is none.\");",
            };
            writer.Write(text);
            writer.Write('\n');
            length += text.Length + 1;
        }
    }

    private static long GetMemory()
    {
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        return GC.GetTotalMemory(forceFullCollection: true);
    }

    private static void Measure(string name, int count, Action<int> action)
    {
        var times = new double[count];
        action(0);
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < count; i++)
        {
            var start = Stopwatch.GetTimestamp();
            action(i);
            times[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
        }

        allocated = (GC.GetAllocatedBytesForCurrentThread() - allocated) / count;
        Array.Sort(times);
        Console.WriteLine($"| {name} | {Show(times[count / 2])} | {Show(times[Math.Min(count - 1, count * 99 / 100)])} | {allocated:N0} B |");

        static string Show(double time) => time < 1000 ? $"{time:F2} us" : $"{time / 1000:F1} ms";
    }
}

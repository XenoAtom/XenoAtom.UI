// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Benchmarks;

/// <summary>What the rows of a sheet cost: a million of them, of which 100,000 have a size of their own, and 100,000 merged cells.</summary>
internal static class CellAxes
{
    private const int Rows = 1_000_000;
    private const int Times = 200_000;

    public static void Run()
    {
        var before = GC.GetTotalMemory(forceFullCollection: true);
        var rows = new CellAxis(Rows, 24);
        for (var i = 0; i < 100_000; i++)
        {
            rows.SetSize(i * 10, 1, 30 + (i % 7));
        }

        var bytes = GC.GetTotalMemory(forceFullCollection: true) - before;
        Console.WriteLine("| A million rows, 100,000 with an own size | Each |");
        Console.WriteLine("| :--- | ---: |");
        Console.WriteLine($"| Memory for each own size | {Format(bytes / 100_000d)} bytes |");
        var random = new Random(1);
        var length = rows.GetStart(Rows);
        var sum = 0d;
        Measure("Find a row", () => sum += rows.Find(random.NextDouble() * length));
        Measure("Where a row is", () => sum += rows.GetStart(random.Next(Rows)));
        Measure("Insert a row and remove it", () =>
        {
            var at = random.Next(Rows);
            rows.Insert(at, 1);
            rows.Remove(at, 1);
        });
        var (merges, found) = (new CellMerges(rows, new CellAxis(100, 80)), new List<CellRange>());
        for (var i = 0; i < 100_000; i++)
        {
            merges.Add(new CellRange(i * 10, i % 90, 2, 3));
        }

        Measure("Merged cells in 40 rows, of 100,000", () =>
        {
            found.Clear();
            merges.FindIn(new CellRange(random.Next(Rows), 0, 40, 20), found);
        });
        GC.KeepAlive(sum);

        static void Measure(string name, Action action)
        {
            for (var i = 0; i < Times; i++)
            {
                action();
            }

            var start = Stopwatch.GetTimestamp();
            for (var i = 0; i < Times; i++)
            {
                action();
            }

            Console.WriteLine($"| {name} | {Format(Stopwatch.GetElapsedTime(start).TotalMicroseconds / Times * 1000)} ns |");
        }

        static string Format(double value) => value.ToString("N0", CultureInfo.InvariantCulture);
    }
}

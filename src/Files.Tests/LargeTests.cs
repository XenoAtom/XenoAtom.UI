// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using Files.Sources;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;

namespace Files.Tests;

/// <summary>A folder with 100,000 files.</summary>
[TestClass]
[DoNotParallelize]
public class LargeTests
{
    private const int Count = 100_000;

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void AScroll_AllocatesNothing()
    {
        using var bench = CreatePractice();
        bench.App.Find(Role.TreeItem, "Many").Click();
        bench.PassUntil(() => bench.Names.Length == Count);
        var grid = bench.App.Find(Role.Grid, "Files");
        Scroll();
        Scroll();
        var bytes = bench.App.Allocations(() =>
        {
            for (var i = 0; i < 20; i++)
            {
                bench.App.Run(() => bench.Files.Grid.ScrollPart.ScrollTo(new PointF64(0, 40_000 + (i * 500)), Motion.None));
            }
        });
        TestContext.WriteLine($"{bytes} bytes for 20 scrolls");
        Assert.AreEqual(0, bytes);
        Assert.IsNotNull(grid);

        void Scroll()
        {
            for (var i = 0; i < 60; i++)
            {
                bench.App.Run(() => bench.Files.Grid.ScrollPart.ScrollTo(new PointF64(0, 20_000 + (i * 500)), Motion.None));
            }
        }
    }

    /// <summary>The first files are there long before the last one, and no turn of the UI thread waits for the disk or for a sort.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AllIsThereSoon_AndTheWindowGoesOn(bool isReal)
    {
        using var temp = isReal ? new TempFolder() : null;
        if (temp is not null)
        {
            Directory.CreateDirectory(temp.Get("Many"));
            Parallel.For(0, Count, i => File.Create(temp.Get($"Many/File {i * 7919 % Count}.txt")).Dispose());
        }

        using var bench = temp is null ? CreatePractice() : new FilesBench(create: _ => new ComputerFiles(null, temp.Path));
        var begin = Stopwatch.GetTimestamp();
        var longest = TimeSpan.Zero;
        bench.App.Run(() => bench.Session.Open(bench.Session.Find(Path.Join(bench.Session.Places[0].Path, "Many"))!));
        Play(() => bench.Session.View.Items.Count > 0);
        var (first, count) = (Stopwatch.GetElapsedTime(begin), bench.Session.View.Items.Count);
        Play(() => !bench.Session.View.IsReading && bench.Session.View.Items.Count == Count);
        var (all, longestRead) = (Stopwatch.GetElapsedTime(begin), longest);
        (begin, longest) = (Stopwatch.GetTimestamp(), TimeSpan.Zero);
        bench.App.Find(Role.ColumnHeader, "Name").Click();
        Play(() => bench.Session.View.Items[0].Name == $"File {Count - 1}.txt");
        var sorted = Stopwatch.GetElapsedTime(begin);
        TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{count} files after {first.TotalMilliseconds:0} ms, all after {all.TotalMilliseconds:0} ms with a longest turn of {longestRead.TotalMilliseconds:0.0} ms, sorted after {sorted.TotalMilliseconds:0} ms with one of {longest.TotalMilliseconds:0.0} ms"));
        Assert.IsLessThan(Count, count);
        CollectionAssert.AreEqual(Enumerable.Range(0, Count).Select(static i => $"File {Count - 1 - i}.txt").ToArray(), bench.Names);

        void Play(Func<bool> condition)
        {
            var start = Stopwatch.GetTimestamp();
            while (!condition())
            {
                Assert.IsLessThan(30, Stopwatch.GetElapsedTime(start).TotalSeconds);
                var turn = Stopwatch.GetTimestamp();
                bench.App.Turn();
                var time = Stopwatch.GetElapsedTime(turn);
                longest = time > longest ? time : longest;
                Thread.Sleep(1);
            }
        }
    }

    private static FilesBench CreatePractice() => new(create: static time =>
    {
        var disk = new PracticeFiles(time);
        for (var i = 0; i < Count; i++)
        {
            disk.AddFile($"Many/File {i * 7919L % Count}.txt", i);
        }

        return disk;
    });
}

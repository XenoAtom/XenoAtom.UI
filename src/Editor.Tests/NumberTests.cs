// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Text;
using Editor.Model;
using Editor.Sources;
using XenoAtom.UI;
using XenoAtom.UI.Input;

namespace Editor.Tests;

/// <summary>How fast it is, with the code of XenoAtom.UI. The numbers go to the output of the test. The limits are wide, because a computer that runs tests has other work too.</summary>
[TestClass]
[DoNotParallelize]
public class NumberTests
{
    private static readonly SizeF64 s_size = new(1500, 900);

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public void TheCodeOfTheLibrary_IsOpenAtOnce_AndSearched()
    {
        var root = PictureTests.FindRoot();
        var before = GC.GetTotalMemory(forceFullCollection: true);
        var watch = Stopwatch.StartNew();
        using var bench = new EditorBench(s_size, disk: new ComputerDisk(null), folder: "");
        Tell("window without a folder", watch);
        bench.App.Run(() => bench.Editor.OpenFolder(root));
        var file = bench.Get(() => bench.Editor.Open(Path.Join(root, "src/XenoAtom.UI/Window.cs")));
        bench.App.WaitUntil(() => !file.View.Text.Document.IsReadOnly);
        var opened = Tell("folder and the first file that can be written", watch);
        bench.App.WaitUntil(() => bench.Folder.Files.IsThere, TimeSpan.FromSeconds(30));
        Tell($"names of {bench.Get(() => bench.Folder.Files.Files.Length)} files", watch);

        foreach (var word in (string[])["CanExecute", "the", "nothing has this text"])
        {
            using var search = new SearchRun(bench, word);
            var found = Tell($"find \"{word}\": {search.Search.MatchCount} matches in {search.Search.Files.Count} files", search.Watch);
            Assert.IsLessThan(10_000, found);
        }

        foreach (var way in bench.Get(() => bench.Folder.Files.Files).Where(static file => file.Way.StartsWith("src/XenoAtom.UI/Controls/", StringComparison.Ordinal)).Take(20))
        {
            bench.Open(way.Way);
        }

        bench.App.Run(() => bench.Editor.Find.Ask("", replaces: false));
        TestContext.WriteLine($"{(GC.GetTotalMemory(forceFullCollection: true) - before) / 1024 / 1024} MB with 21 files, their undo and the list of names");
        Assert.IsLessThan(3_000, opened);
    }

    [TestMethod]
    public void AKey_InTenThousandLines_IsThereInItsFrame()
    {
        using var bench = Open(out var text);
        bench.App.Run(() => bench.View.Editor.GoTo(5000, 1));
        bench.App.Type("warm up ");
        var times = new List<double>();
        foreach (var letter in "var tides = stations.Select(station => station.GetTides(from, days)).ToList(); // and so on")
        {
            var watch = Stopwatch.StartNew();
            bench.App.Type(letter.ToString());
            times.Add(watch.Elapsed.TotalMilliseconds);
        }

        times.Sort();
        TestContext.WriteLine($"a key in {bench.Get(() => text.Document.LineCount)} lines: {times[times.Count / 2]:0.00} ms in the middle, {times[^2]:0.00} ms for the slowest but one");
        Assert.IsLessThan(50, times[times.Count / 2]);
    }

    [TestMethod]
    public void Scrolling_AllocatesNothing()
    {
        using var bench = Open(out _);
        var editor = bench.View.Editor;
        Action down = () => editor.ScrollPart.ScrollBy(0, 57, Motion.None);
        Action up = () => editor.ScrollPart.ScrollBy(0, -57, Motion.None);
        bench.App.Run(() => editor.GoTo(5000, 1));
        bench.App.Advance(TimeSpan.FromSeconds(2));
        bench.App.FinishMotion();
        var watch = Stopwatch.StartNew();
        Scroll();
        TestContext.WriteLine($"a frame that scrolls: {watch.Elapsed.TotalMilliseconds / 40:0.00} ms");
        Assert.AreEqual(0, bench.App.Allocations(Scroll));

        void Scroll()
        {
            for (var i = 0; i < 40; i++)
            {
                bench.App.Run(i < 20 ? down : up);
            }
        }
    }

    private static EditorBench Open(out OpenText text)
    {
        var disk = new PracticeDisk(TimeProvider.System);
        var code = new StringBuilder("namespace Tideline;\n\npublic class Large\n{\n");
        for (var i = 0; i < 1250; i++)
        {
            code.Append($"    /// <summary>Gets the tide {i}.</summary>\n    public double GetTide{i}(double hour)\n    {{\n        var level = Math.Sin(hour / 12.42 * {i}); // \"M2\"\n        return level > 0 ? level : -level;\n    }}\n\n\n");
        }

        disk.Write(Path.Join(PracticeDisk.Root, "work", "Large.cs"), code.Append("}\n").ToString());
        var bench = new EditorBench(s_size, disk: disk, folder: Path.Join(PracticeDisk.Root, "work"));
        text = bench.Open("Large.cs").Text;
        return bench;
    }

    private double Tell(string what, Stopwatch watch)
    {
        TestContext.WriteLine($"{watch.Elapsed.TotalMilliseconds,8:0} ms  {what}");
        return watch.Elapsed.TotalMilliseconds;
    }

    private sealed class SearchRun : IDisposable
    {
        public SearchRun(EditorBench bench, string word)
        {
            var folder = bench.Folder;
            bench.App.Run(() => Search = FolderSearch.Start(new SearchQuestion(word, default), bench.Disk, folder.Path, new Dictionary<string, XenoAtom.UI.Text.TextSnapshot>()));
            bench.App.WaitUntil(() => !Search.IsRunning, TimeSpan.FromSeconds(60));
            Watch.Stop();
        }

        public Stopwatch Watch { get; } = Stopwatch.StartNew();

        public FolderSearch Search { get; private set; } = null!;

        public void Dispose() => Search.Cancel();
    }
}

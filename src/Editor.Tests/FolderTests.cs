// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using Editor.Sources;
using XenoAtom.UI.Text;

namespace Editor.Tests;

/// <summary>The tree and the search, when files and rules change while they read, and when a file is an odd one.</summary>
[TestClass]
public sealed class FolderTests
{
    private static readonly string s_root = Path.Join(PracticeDisk.Root, "work");

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnotherRule_CountsInAllFoldersThatAreOpen(bool readsAll)
    {
        var disk = CreateDisk((".gitignore", "*.tmp"), ("src/a.txt", ""), ("src/inner/b.txt", ""), ("src/inner/c.cs", ""), ("src/inner/d.tmp", ""));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        bench.Expand("src/", "src/inner/");
        disk.Write(Get(".gitignore"), "*.txt");
        if (readsAll)
        {
            bench.App.Run(bench.Folder.Refresh);
        }
        else
        {
            bench.Wait(() => bench.Folder.RefreshAsync(""));
        }

        bench.App.WaitUntil(() => bench.Get(() => bench.Folder.Find("src/inner/b.txt") is null && bench.Folder.Find("src/inner/d.tmp") is not null));
        Assert.IsNull(bench.Get(() => bench.Folder.Find("src/a.txt")));
        Assert.IsNotNull(bench.Get(() => bench.Folder.Find("src/inner/c.cs")));
    }

    [TestMethod]
    public void AFolderThatIsReadTwiceAtOnce_ShowsTheLastAnswer()
    {
        var disk = CreateDisk(("a.txt", ""), (".gitignore", "*.tmp"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        using var isReading = new ManualResetEventSlim();
        using var goesOn = new ManualResetEventSlim();

        // The first one knows the names of before, and waits for a file with rules.
        disk.Reading = path =>
        {
            if (!isReading.IsSet)
            {
                isReading.Set();
                goesOn.Wait(TimeSpan.FromSeconds(20));
            }
        };
        var first = bench.Get(() => bench.Folder.RefreshAsync(""));
        bench.App.WaitUntil(() => isReading.IsSet);
        disk.Write(Get("new.txt"), "");
        bench.Wait(() => bench.Folder.RefreshAsync(""));
        Assert.IsNotNull(bench.Get(() => bench.Folder.Find("new.txt")));
        goesOn.Set();
        bench.App.WaitUntil(() => first.IsCompleted);
        Assert.IsNotNull(bench.Get(() => bench.Folder.Find("new.txt")));
    }

    [TestMethod]
    [DataRow("a\r\nb", "\n", 1)]
    [DataRow("a\r\n\r\nb\r\n", "\n", 3)]
    [DataRow("a\r\nb", "\r\n", 1)]
    [DataRow("a\nb", "\n", 1)]
    [DataRow("a\r\nb", "\nb", 1)]
    public void ALineBreak_CanBeFoundAndReplaced(string text, string question, int count)
    {
        var disk = CreateDisk(("a.txt", text));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var search = Search(bench, question);
        Assert.AreEqual((count, null), bench.Get(() => (search.MatchCount, search.Error)));
        bench.Wait(() => FolderReplacement.RunAsync(bench.Session, search, search.Files.OfType<FoundFile>().SelectMany(static file => file.Lines).OfType<FoundLine>(), "|", null, CancellationToken.None));
        Assert.AreEqual(text.Replace(question, "|", StringComparison.Ordinal), disk.TryRead(Get("a.txt")));
    }

    [TestMethod]
    public void ASearchThatFails_Ends()
    {
        var disk = CreateDisk([.. Enumerable.Range(0, 3000).Select(static i => ($"{i}.txt", "word"))]);
        using var bench = new EditorBench(disk: disk, folder: s_root);
        disk.Reading = _ => throw new InvalidOperationException("A fault of the app.");
        var search = bench.Get(() => FolderSearch.Start(new SearchQuestion("word", TextSearchOptions.None), disk, s_root, new Dictionary<string, TextSnapshot>()));
        bench.App.WaitUntil(() => bench.Get(() => !search.IsRunning));
        Assert.IsTrue(search.Completion.IsFaulted);
    }

    [TestMethod]
    public void AFileWithoutBytes_IsNeverOpened()
    {
        // A pipe looks like one, and waits for ever for somebody who writes into it.
        var disk = CreateDisk(("a.txt", ""), ("b.txt", "word"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var read = new List<string>();
        disk.Reading = path =>
        {
            lock (read)
            {
                read.Add(Path.GetFileName(path));
            }
        };
        var search = Search(bench, "word");
        Assert.AreEqual(1, bench.Get(() => search.MatchCount));
        CollectionAssert.AreEqual((string[])["b.txt"], read);
    }

    private static string Get(string way) => Path.Join(s_root, way);

    private static PracticeDisk CreateDisk(params ReadOnlySpan<(string Way, string Text)> files)
    {
        var disk = new PracticeDisk(TimeProvider.System);
        foreach (var (way, text) in files)
        {
            disk.Write(Get(way), text);
        }

        return disk;
    }

    private static FolderSearch Search(EditorBench bench, string text)
    {
        var search = bench.Get(() => FolderSearch.Start(new SearchQuestion(text, TextSearchOptions.None), bench.Disk, s_root, new Dictionary<string, TextSnapshot>()));
        bench.App.WaitUntil(() => bench.Get(() => !search.IsRunning));
        return search;
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using Editor.Model;
using Editor.Sources;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace Editor.Tests;

/// <summary>Another text in many files is one step, and touches only what somebody has seen.</summary>
[TestClass]
public class ReplaceTests
{
    private static readonly string s_root = Path.Join(PracticeDisk.Root, "work");

    [TestMethod]
    public void AllFilesHaveTheNewText_AndGetTheOldOneBack()
    {
        // Each has something of its own: line breaks, a mark at the start, no last line break, letters of Latin-1.
        var disk = new PracticeDisk(TimeProvider.System);
        disk.Write(Get("a.cs"), "var tide = 1;\r\nvar other = tide + tide;\r\n");
        disk.Write(Get("b.txt"), [0xEF, 0xBB, 0xBF, .. "high tide"u8]);
        disk.Write(Get("c.txt"), Encoding.Latin1.GetBytes("mar\u00e9e tide \u00e0 5 h\n"));
        disk.Write(Get("open.cs"), "// tide\n");
        disk.Write(Get("mine.cs"), "// tide\n");
        disk.Write(Get("none.cs"), "// nothing\n");
        var before = Read(disk);
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var open = bench.Open("open.cs").Text;
        var mine = bench.Open("mine.cs").Text;
        bench.App.Type("x");
        bench.Find("tide");

        var done = Replace(bench, "wave");
        Assert.AreEqual((5, 7), (done.FileCount, done.MatchCount));
        Assert.IsEmpty(done.Left);
        Assert.AreEqual("var wave = 1;\r\nvar other = wave + wave;\r\n", disk.TryRead(Get("a.cs")));
        CollectionAssert.AreEqual((byte[])[0xEF, 0xBB, 0xBF, .. "high wave"u8], disk.TryReadBytes(Get("b.txt")));
        CollectionAssert.AreEqual(Encoding.Latin1.GetBytes("mar\u00e9e wave \u00e0 5 h\n"), disk.TryReadBytes(Get("c.txt")));
        Assert.AreEqual("// wave\n", disk.TryRead(Get("open.cs")));
        Assert.AreEqual("// wave\n", bench.GetText(open));
        Assert.IsFalse(bench.Get(() => open.IsChanged));

        // The user has not saved this one, so the app does not either.
        Assert.AreEqual("// tide\n", disk.TryRead(Get("mine.cs")));
        Assert.AreEqual("x// wave\n", bench.GetText(mine));
        Assert.AreEqual(0, bench.Get(() => bench.Editor.Find.Search!.Files.Count));

        Assert.IsEmpty(bench.Wait(done.UndoAsync));
        Assert.AreEqual("x// tide\n", bench.GetText(mine));
        Assert.AreEqual("// tide\n", bench.GetText(open));
        AssertSame(before, Read(disk));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFileWhoseNewTextLooksLikeAnotherEncoding_GetsItsBytesBack(bool isOpenedAgain)
    {
        var disk = new PracticeDisk(TimeProvider.System);
        var before = Encoding.Latin1.GetBytes("a \u00e9 b \u00e9 c\n");
        disk.Write(Get("a.txt"), before);
        using var bench = new EditorBench(disk: disk, folder: s_root);
        bench.Find("\u00e9");

        // In Latin-1 these two are the bytes of one letter in UTF-8.
        var done = Replace(bench, "\u00c3\u00a9");
        Assert.AreEqual(1, done.FileCount);
        if (isOpenedAgain)
        {
            bench.Open("a.txt");
        }

        var left = bench.Wait(done.UndoAsync);
        CollectionAssert.AreEqual(left.Count == 0 ? before : Encoding.Latin1.GetBytes("a \u00c3\u00a9 b \u00c3\u00a9 c\n"), disk.TryReadBytes(Get("a.txt")));
        Assert.AreEqual(isOpenedAgain, left.Count == 1, "In a tab the app has read it as another text.");
    }

    [TestMethod]
    [DataRow("src/, !src/gen/", "src/a.cs src/ui/a.cs src/ui/b.txt")]
    [DataRow("src/, !gen/, !*.txt", "src/a.cs src/ui/a.cs")]
    [DataRow("!src/ui/", "a.cs gen/a.cs src/a.cs src/gen/a.cs")]
    [DataRow("*.cs, !src/", "a.cs gen/a.cs")]
    [DataRow("src/ui/, gen/", "gen/a.cs src/gen/a.cs src/ui/a.cs src/ui/b.txt")]
    [DataRow("!gen/, src/gen/, *.cs", "a.cs src/a.cs src/ui/a.cs")]
    public void TheFilesOfAQuestion_AreThoseThatSomebodyNames(string files, string expected)
    {
        var disk = new PracticeDisk(TimeProvider.System);
        foreach (var way in (string[])["a.cs", "gen/a.cs", "src/a.cs", "src/gen/a.cs", "src/ui/a.cs", "src/ui/b.txt"])
        {
            disk.Write(Path.Join([s_root, .. way.Split('/')]), "tide\n");
        }

        using var bench = new EditorBench(disk: disk, folder: s_root);
        var search = bench.Get(() => FolderSearch.Start(new SearchQuestion("tide", TextSearchOptions.None, files), disk, s_root, new Dictionary<string, TextSnapshot>()));
        bench.App.WaitUntil(() => !search.IsRunning);
        Assert.AreEqual(expected, bench.Get(() => string.Join(' ', search.Files.Select(static file => ((FoundFile)file).Way).Order(StringComparer.Ordinal))));
    }

    [TestMethod]
    public void AnotherQuestion_ReplacesNothingBeforeItsAnswerIsThere()
    {
        var disk = new PracticeDisk(TimeProvider.System);
        disk.Write(Get("a.txt"), "tide wave\n");
        using var bench = new EditorBench(disk: disk, folder: s_root);
        bench.App.PressKey(Key.H, KeyModifiers.Control | KeyModifiers.Shift);
        bench.App.Type("tide");
        bench.App.Advance(TimeSpan.FromMilliseconds(300));
        bench.App.WaitUntil(() => bench.Editor.Find.Search is { IsRunning: false, Files.Count: 1 });
        var button = bench.App.Find(Role.Button, "Replace all");
        Assert.IsTrue(button.IsEnabled);
        bench.App.Run(() => bench.Editor.Find.Ask("wave", replaces: true));
        Assert.IsFalse(button.IsEnabled, "The list is still the one of the question before.");
        bench.App.Advance(TimeSpan.FromMilliseconds(300));
        bench.App.WaitUntil(() => bench.Editor.Find.Search is { IsRunning: false, Files.Count: 1 });
        bench.App.WaitUntil(() => button.IsEnabled);
    }

    [TestMethod]
    public void ALineThatIsTakenOut_StaysAsItIs()
    {
        var disk = new PracticeDisk(TimeProvider.System);
        disk.Write(Get("a.txt"), "tide 1\ntide 2 tide\ntide 3\n");
        disk.Write(Get("b.txt"), "tide\n");
        using var bench = new EditorBench(disk: disk, folder: s_root);
        bench.Find("tide");
        bench.App.Run(() =>
        {
            var search = bench.Editor.Find.Search!;
            search.TakeOut(new HashSet<FoundLine> { (FoundLine)((FoundFile)search.Files[0]).Lines[1], (FoundLine)((FoundFile)search.Files[1]).Lines[0] });
            Assert.AreEqual((2, 1), (search.MatchCount, search.Files.Count));
        });
        Assert.AreEqual(2, Replace(bench, "wave").MatchCount);
        Assert.AreEqual("wave 1\ntide 2 tide\nwave 3\n", disk.TryRead(Get("a.txt")));
        Assert.AreEqual("tide\n", disk.TryRead(Get("b.txt")));
    }

    [TestMethod]
    public void AFileThatHasChangedSinceTheSearch_IsTouchedOnlyWhereSomebodyHasLooked()
    {
        var disk = new PracticeDisk(TimeProvider.System);
        disk.Write(Get("moved.txt"), "one\ntide\n");
        disk.Write(Get("more.txt"), "tide\n");
        disk.Write(Get("other.txt"), "high tide\n");
        disk.Write(Get("gone.txt"), "tide\n");
        using var bench = new EditorBench(disk: disk, folder: s_root);
        bench.Find("tide");
        disk.Write(Get("moved.txt"), "zero\nsome more\none\ntide\n");
        disk.Write(Get("more.txt"), "tide\ntide of somebody else\n");
        disk.Write(Get("other.txt"), "low tide\n");
        disk.Delete(Get("gone.txt"));

        var done = Replace(bench, "wave");
        Assert.AreEqual("zero\nsome more\none\nwave\n", disk.TryRead(Get("moved.txt")));
        Assert.AreEqual("tide\ntide of somebody else\n", disk.TryRead(Get("more.txt")));
        Assert.AreEqual("low tide\n", disk.TryRead(Get("other.txt")));
        Assert.IsNull(disk.TryRead(Get("gone.txt")));
        CollectionAssert.AreEquivalent((string[])["more.txt", "other.txt", "gone.txt"], done.Left.Select(static file => file.Way).ToArray());

        // What was not replaced is still in the list.
        Assert.AreEqual(3, bench.Get(() => bench.Editor.Find.Search!.Files.Count));
    }

    [TestMethod]
    public void AFileThatIsNotWritten_IsNamed_AndItsTabHasNoChange()
    {
        var disk = new PracticeDisk(TimeProvider.System);
        foreach (var name in (string[])["a.txt", "b.txt", "c.txt", "d.txt"])
        {
            disk.Write(Get(name), "tide\n");
        }

        using var bench = new EditorBench(disk: disk, folder: s_root);
        var (a, b) = (bench.Open("a.txt").Text, bench.Open("b.txt").Text);
        bench.Find("tide");
        disk.Writing = path =>
        {
            if (Path.GetFileName(path) is "a.txt" or "c.txt")
            {
                throw new IOException("The disk is full.");
            }

            if (Path.GetFileName(path) == "b.txt")
            {
                disk.Write(path, "theirs\n");
            }
        };
        var done = Replace(bench, "wave");
        disk.Writing = null;
        CollectionAssert.AreEquivalent((string[])["a.txt", "b.txt", "c.txt"], done.Left.Select(static file => file.Way).ToArray());
        Assert.Contains("full", done.Left[0].Reason);
        CollectionAssert.AreEqual((string[])["tide\n", "theirs\n", "tide\n", "wave\n"], ((string[])["a.txt", "b.txt", "c.txt", "d.txt"]).Select(name => disk.TryRead(Get(name))).ToArray());
        Assert.AreEqual("tide\n", bench.GetText(a));
        Assert.IsFalse(bench.Get(() => a.IsChanged || b.IsChanged));
        Assert.AreEqual("theirs\n", bench.GetText(b));
    }

    [TestMethod]
    public void UndoTakesBackOnlyWhatIsStillTheSame()
    {
        var disk = new PracticeDisk(TimeProvider.System);
        foreach (var name in (string[])["a.txt", "b.txt", "c.txt", "d.txt", "e.txt"])
        {
            disk.Write(Get(name), "tide\n");
        }

        using var bench = new EditorBench(disk: disk, folder: s_root);
        bench.Open("c.txt");
        bench.Open("d.txt");
        bench.App.Type("x");
        bench.Find("tide");
        var done = Replace(bench, "wave");
        disk.Write(Get("b.txt"), "wave and more\n");
        var c = bench.Open("c.txt");
        bench.App.Type("y");
        var d = bench.Open("d.txt");
        bench.App.Type("z");
        var left = bench.Wait(done.UndoAsync);
        CollectionAssert.AreEquivalent((string[])["b.txt", "c.txt", "d.txt"], left.Select(static file => file.Way).ToArray());
        CollectionAssert.AreEqual((string[])["tide\n", "wave and more\n", "wave\n", "tide\n", "tide\n"], ((string[])["a.txt", "b.txt", "c.txt", "d.txt", "e.txt"]).Select(name => disk.TryRead(Get(name))).ToArray());
        Assert.AreEqual("wave\n", bench.GetText(c.Text).Replace("y", "", StringComparison.Ordinal));
        Assert.AreEqual("xwave\n", bench.GetText(d.Text).Replace("z", "", StringComparison.Ordinal));
    }

    [TestMethod]
    public void WhileFilesAreRead_ThePanelSaysThatItIsNotTheEnd()
    {
        var disk = new PracticeDisk(TimeProvider.System);
        disk.Write(Get("a.txt"), "tide\n");
        disk.Write(Get("b.txt"), "tide\n");
        using var isSeen = new ManualResetEventSlim();
        disk.Reading = path =>
        {
            if (path.EndsWith("b.txt", StringComparison.Ordinal))
            {
                isSeen.Wait(TimeSpan.FromSeconds(20));
            }
        };
        using var bench = new EditorBench(disk: disk, folder: s_root);
        bench.App.Run(() => bench.Editor.Context.Commands.FindInFiles.Execute());
        bench.App.Type("tide");
        bench.App.Advance(TimeSpan.FromMilliseconds(300));
        bench.App.WaitUntil(() => bench.Editor.Find.Search is { Files.Count: 1 });
        bench.App.Find(Role.Text, "1 match in 1 file so far");
        isSeen.Set();
        bench.App.WaitUntil(() => bench.Editor.Find.Search is { IsRunning: false });
        bench.App.Find(Role.Text, "2 matches in 2 files");
    }

    [TestMethod]
    public void ThePanelShowsWhatWillBe_AndHasTheWayBack()
    {
        var disk = new PracticeDisk(TimeProvider.System);
        disk.Write(Get("a.cs"), "    Read(tide, 1);\n    Read(wave, 2);\n");
        using var bench = new EditorBench(disk: disk, folder: s_root);
        bench.App.PressKey(Key.H, KeyModifiers.Control | KeyModifiers.Shift);
        bench.App.Type("Read\\((\\w+), (\\d)\\)");
        bench.App.Find(Role.ToggleButton, "The text is a pattern of .NET").Toggle();
        bench.App.Run(() => bench.App.Find(Role.TextBox, "Replace with").Focus());
        bench.App.Type("Get($2, $1)");
        bench.App.Advance(TimeSpan.FromMilliseconds(300));
        bench.App.WaitUntil(() => bench.Editor.Find.Search is { IsRunning: false });
        bench.App.FinishMotion();
        var line = bench.Get(() => (FoundLine)((FoundFile)bench.Editor.Find.Search!.Files[0]).Lines[0]);
        var preview = bench.Get(() => line.GetPreview(bench.Editor.Find.Search!.Matcher!, "Get($2, $1)", 100));
        Assert.AreEqual("Read(tide, 1)Get(1, tide);", preview.Text);
        CollectionAssert.AreEqual((string[])["Read(tide, 1)", "Get(1, tide)"], preview.Parts.Select(part => preview.Text[part.Range.Start..part.Range.End]).ToArray());

        bench.App.Find(Role.Button, "Replace all").Press();
        bench.App.WaitUntil(() => bench.Editor.Find.Replacement is not null);
        bench.App.FinishMotion();
        Assert.AreEqual("    Get(1, tide);\n    Get(2, wave);\n", disk.TryRead(Get("a.cs")));
        bench.App.Find(Role.Button, "Undo").Press();
        bench.App.WaitUntil(() => bench.Editor.Find.Replacement is null);
        Assert.AreEqual("    Read(tide, 1);\n    Read(wave, 2);\n", disk.TryRead(Get("a.cs")));
    }

    [TestMethod]
    public void RandomFiles_AreAsASimpleModelSays()
    {
        for (var seed = 0; seed < 12; seed++)
        {
            var random = new Random(seed);
            var disk = new PracticeDisk(TimeProvider.System);
            string[] words = ["tide", "Tide", "tidetide", "ti", "de", " ", ".", "wave", "\u00e4", "\ud83c\udf0a"];
            var files = new Dictionary<string, string[]>();
            for (var i = 0; i < 12; i++)
            {
                var name = $"{(char)('a' + i)}.txt";
                files[name] = [.. Enumerable.Range(0, random.Next(1, 12)).Select(_ => string.Concat(Enumerable.Range(0, random.Next(8)).Select(_ => words[random.Next(words.Length)])))];
                disk.Write(Get(name), string.Join(seed % 2 == 0 ? "\n" : "\r\n", files[name]));
            }

            var before = Read(disk);
            var replacement = ((string[])["", "tide", "wave", "atideb"])[seed % 4];
            using var bench = new EditorBench(disk: disk, folder: s_root);
            bench.Find("tide");

            // Some lines are taken out, and some files are open.
            var taken = new HashSet<FoundLine>();
            var stays = new HashSet<(string, int)>();
            bench.App.Run(() =>
            {
                foreach (var line in bench.Editor.Find.Search!.Files.OfType<FoundFile>().SelectMany(static file => file.Lines).OfType<FoundLine>())
                {
                    if (random.Next(4) == 0)
                    {
                        taken.Add(line);
                        stays.Add((line.File.Way, line.Index));
                    }
                }

                bench.Editor.Find.Search!.TakeOut(taken);
            });
            foreach (var name in files.Keys.Where(_ => random.Next(3) == 0).ToArray())
            {
                bench.Open(name);
            }

            var done = Replace(bench, replacement);
            Assert.IsEmpty(done.Left);
            foreach (var (name, lines) in files)
            {
                var expected = lines.Select((line, index) => stays.Contains((name, index)) ? line : line.Replace("tide", replacement, StringComparison.OrdinalIgnoreCase));
                Assert.AreEqual(string.Join(seed % 2 == 0 ? "\n" : "\r\n", expected), disk.TryRead(Get(name)), $"seed {seed}, {name}");
            }

            Assert.IsEmpty(bench.Wait(done.UndoAsync));
            AssertSame(before, Read(disk));
        }
    }

    private static FolderReplacement Replace(EditorBench bench, string replacement)
    {
        var search = bench.Get(() => bench.Editor.Find.Search!);
        var done = bench.Wait(() => FolderReplacement.RunAsync(bench.Session, search, [.. search.Files.OfType<FoundFile>().SelectMany(static file => file.Lines).OfType<FoundLine>()], replacement, null, CancellationToken.None));
        bench.App.Run(() => search.TakeOut(done.Lines));
        return done;
    }

    private static string Get(string name) => Path.Join(s_root, name);

    private static Dictionary<string, byte[]> Read(PracticeDisk disk) => disk.Read(s_root).ToDictionary(static entry => entry.Name, entry => disk.TryReadBytes(Get(entry.Name))!);

    private static void AssertSame(Dictionary<string, byte[]> expected, Dictionary<string, byte[]> actual)
    {
        CollectionAssert.AreEquivalent(expected.Keys, actual.Keys);
        foreach (var (name, bytes) in expected)
        {
            CollectionAssert.AreEqual(bytes, actual[name], name);
        }
    }
}

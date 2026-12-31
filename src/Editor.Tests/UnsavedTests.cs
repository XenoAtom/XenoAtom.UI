// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Globalization;
using Editor.Model;
using Editor.Sources;
using XenoAtom.UI;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace Editor.Tests;

/// <summary>What nobody has saved is there again, whatever has ended the app.</summary>
[TestClass]
public class UnsavedTests
{
    private const string Way = "src/Tideline/Station.cs";

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public void AKeptText_IsReadAsItWas_AndNeverWhenItIsBroken()
    {
        var random = new Random(7);
        foreach (var length in (int[])[0, 1, 1000, 32 * 1024, (32 * 1024) + 1, 70_000])
        {
            foreach (var most in (int[])[128, 256, char.MaxValue + 1])
            {
                // Also half a letter, which no encoding has.
                var letters = new char[length];
                foreach (ref var letter in letters.AsSpan())
                {
                    letter = (char)random.Next(most);
                }

                var kept = new KeptText("id", most == 128 ? null : "/some/ä.cs", "ä.cs", most == 256 ? new FileStamp(12, new DateTimeOffset(2026, 12, 31, 1, 2, 3, TimeSpan.Zero).AddTicks(7)) : null, new TextFormat(TextEncoding.Utf16, true, LineBreak.CarriageReturnLineFeed), new TextSnapshot(letters));
                using var stream = new MemoryStream();
                kept.Write(stream);
                var bytes = stream.ToArray();
                var read = KeptText.Read(new MemoryStream(bytes));
                Assert.AreEqual(kept with { Text = read.Text }, read);
                Assert.IsTrue(read.Text.ToString().AsSpan().SequenceEqual(letters));

                for (var i = 0; i < 40; i++)
                {
                    Assert.ThrowsExactly<InvalidDataException>(() => KeptText.Read(new MemoryStream(bytes, 0, random.Next(bytes.Length))));
                    var wrong = bytes.ToArray();
                    wrong[random.Next(wrong.Length)] ^= (byte)(1 << random.Next(8));
                    Assert.ThrowsExactly<InvalidDataException>(() => KeptText.Read(new MemoryStream(wrong)));
                }
            }
        }
    }

    [TestMethod]
    public void NobodyElse_CanReadWhatIsKept()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("Windows has other rights and no limit for files.");
            return;
        }

        using var folder = new TempFolder();
        var own = Path.Join(folder.Path, "own");

        // An older version, or the user, can have made the folder with other rights.
        Directory.CreateDirectory(own, (UnixFileMode)0b111_111_111);
        Directory.CreateDirectory(Path.Join(own, "unsaved"), (UnixFileMode)0b111_111_111);

        // Two of these: the texts of the second one move into the first one.
        foreach (var name in (string[])["one", "two"])
        {
            var old = Path.Join(own, "unsaved", name);
            Directory.CreateDirectory(old, (UnixFileMode)0b111_101_101);
            var file = Path.Join(old, $"{name}.text");
            using (var stream = File.Create(file))
            {
                CreateKept(name, "secret").Write(stream);
            }

            File.SetUnixFileMode(file, (UnixFileMode)0b110_100_100);
        }

        using (var store = new EditorStore(own))
        {
            Assert.HasCount(2, store.Unsaved.Open());
            store.Unsaved.Write(CreateKept("a", "secret"));
            store.Write("{}");
            var paths = Directory.GetFileSystemEntries(own, "*", SearchOption.AllDirectories).Append(own).ToArray();
            Assert.IsGreaterThan(4, paths.Length);
            foreach (var path in paths)
            {
                Assert.AreEqual((UnixFileMode)0, File.GetUnixFileMode(path) & (UnixFileMode)0b000_111_111, path);
            }
        }
    }

    [TestMethod]
    public void AProcessThatRuns_KeepsItsTexts_AndTheNextOneTakesThoseOfTheOthers()
    {
        using var folder = new TempFolder();
        using var first = new UnsavedStore(folder.Path);
        Assert.IsEmpty(first.Open());
        first.Write(CreateKept("a", "1"));
        var second = new UnsavedStore(folder.Path);
        Assert.IsEmpty(second.Open());
        second.Write(CreateKept("b", "2"));
        first.Write(CreateKept("a", "3"));
        first.Dispose();
        second.Dispose();

        // What was not whole when the process has ended is nothing, and what somebody has broken is not deleted.
        File.WriteAllText(Path.Join(second.Folder, "c.text.part"), "half");
        File.WriteAllText(Path.Join(second.Folder, "d.text"), "wrong");
        using var third = new UnsavedStore(folder.Path);
        Assert.AreEqual("a=3 b=2", string.Join(' ', third.Open().OrderBy(static text => text.Id).Select(static text => $"{text.Id}={text.Text}")));
        Assert.HasCount(1, Directory.GetDirectories(folder.Path));
        Assert.HasCount(1, Directory.GetFiles(third.Folder!, "*.broken"));
        Assert.IsEmpty(Directory.GetFiles(third.Folder!, "*.part"));
    }

    [TestMethod]
    public void AfterAStart_AllIsThereAgain_AndUndoShowsTheFile()
    {
        using var folder = new TempFolder();
        PracticeDisk disk;
        string path, before, mine;
        using (var bench = new EditorBench(store: new EditorStore(folder.Path)))
        {
            disk = (PracticeDisk)bench.Disk;
            path = bench.Folder.GetPath(Way);
            before = disk.TryRead(path)!;
            bench.Open("readme.md");
            var view = bench.Open(Way);
            bench.App.Run(() => view.Editor.GoTo(5, 3));
            bench.App.Type("mine ");
            mine = bench.GetText(view.Text);
            bench.App.Run(() => bench.Editor.Context.Commands.NewText.Execute());
            bench.App.FinishMotion();
            bench.App.Type("an idea →");
        }

        using (var bench = new EditorBench(disk: disk, folder: "", store: new EditorStore(folder.Path)))
        {
            Assert.AreEqual("Tideline", bench.Get(() => bench.Folder.Name));
            Assert.AreEqual("readme.md Station.cs* New text*", GetTabs(bench));
            Assert.AreEqual("an idea →", bench.GetText(bench.View.Text));
            var view = bench.Open(Way);
            Assert.AreEqual(mine, bench.GetText(view.Text));
            Assert.AreEqual((5, 8), bench.Get(() => (view.Editor.Line, view.Editor.Column)));
            Assert.AreEqual(OutsideChange.None, bench.Get(() => view.Text.Outside));
            Assert.AreEqual(before, disk.TryRead(path));
            bench.App.Run(() => view.Text.Document.Undo());
            Assert.AreEqual(before, bench.GetText(view.Text));
            Assert.IsFalse(bench.Get(() => view.Text.IsChanged));
        }

        // What was taken back is not kept any more.
        using (var bench = new EditorBench(disk: disk, folder: "", store: new EditorStore(folder.Path)))
        {
            Assert.AreEqual("readme.md Station.cs New text*", GetTabs(bench));
        }
    }

    /// <summary>The end of the application asks nobody, and <see cref="Window.Close"/> does not either.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void HoweverTheWindowCloses_TheLastLettersAreKept_AndNothingWatchesTheDisk(bool closes)
    {
        using var folder = new TempFolder();
        PracticeDisk disk;
        string mine;
        FolderSearch search;
        EditorSession session;
        using (var bench = new EditorBench(store: new EditorStore(folder.Path)))
        {
            (disk, session) = ((PracticeDisk)bench.Disk, bench.Session);
            var view = bench.Open(Way);
            Assert.AreNotEqual(0, disk.WatcherCount);
            bench.Find("station");
            search = bench.Get(() => bench.Editor.Find.Search!);
            bench.App.Run(() => view.Editor.GoTo(5, 3));
            bench.App.Run(() => view.Editor.Focus());

            // No time goes by after the last letter, so neither the text nor the memory was written before the end.
            bench.App.Type("mine ");
            mine = bench.GetText(view.Text);
            if (closes)
            {
                bench.App.Run(bench.App.Window.Close);
            }
        }

        Assert.IsTrue(session.HasEnded);
        Assert.IsTrue(search.Completion.Wait(TimeSpan.FromSeconds(10), TestContext.CancellationToken));
        Assert.AreEqual(0, disk.WatcherCount);

        using (var bench = new EditorBench(disk: disk, folder: "", store: new EditorStore(folder.Path)))
        {
            Assert.AreEqual(mine, bench.GetText(bench.View.Text));
            Assert.AreEqual((5, 8), bench.Get(() => (bench.View.Editor.Line, bench.View.Editor.Column)));
        }
    }

    [TestMethod]
    public void AFileThatChangesWhileTheAppIsAway_IsAskedAbout_AlsoAfterASecondStart()
    {
        using var folder = new TempFolder();
        PracticeDisk disk;
        string path;
        using (var bench = new EditorBench(store: new EditorStore(folder.Path)))
        {
            disk = (PracticeDisk)bench.Disk;
            path = bench.Folder.GetPath(Way);
            bench.Open(Way);
            bench.App.Type("mine ");
        }

        disk.Write(path, "theirs\n");
        for (var i = 0; i < 2; i++)
        {
            using var bench = new EditorBench(disk: disk, folder: "", store: new EditorStore(folder.Path));
            var text = bench.View.Text;
            Assert.AreEqual(OutsideChange.Changed, bench.Get(() => text.Outside));
            bench.Wait(text.CheckAsync);
            Assert.AreEqual(OutsideChange.Changed, bench.Get(() => text.Outside));
            Assert.IsFalse(bench.Wait(() => text.SaveAsync()));
            Assert.AreEqual("theirs\n", disk.TryRead(path));
            Assert.StartsWith("mine ", bench.GetText(text));
        }

        disk.Delete(path);
        using (var bench = new EditorBench(disk: disk, folder: "", store: new EditorStore(folder.Path)))
        {
            var text = bench.View.Text;
            Assert.AreEqual(OutsideChange.Gone, bench.Get(() => text.Outside));
            Assert.IsTrue(bench.Wait(() => text.SaveAsync()));
            Assert.StartsWith("mine ", disk.TryRead(path)!);
        }
    }

    [TestMethod]
    public void ATextThatIsSaved_IsNotKept_AndOneThatCannotBeKeptIsAskedAbout()
    {
        using var folder = new TempFolder();
        var store = new EditorStore(folder.Path);
        using var bench = new EditorBench(store: store);
        var text = bench.Open(Way).Text;
        bench.App.Type("mine ");
        bench.App.Advance(TimeSpan.FromSeconds(1.1));
        bench.App.WaitUntil(() => GetKept(store) == 1);
        Assert.IsTrue(bench.Wait(() => text.SaveAsync()));
        bench.App.WaitUntil(() => GetKept(store) == 0);

        // Without the folder nothing can be kept. The user hears it once.
        store.Unsaved.Dispose();
        bench.App.Type("more ");
        bench.App.Advance(TimeSpan.FromSeconds(1.1));
        bench.App.WaitUntil(() => bench.Told.Count == 1);
        Assert.Contains("cannot be kept", bench.Told[0]);
        Assert.HasCount(1, bench.Wait(() => bench.Session.KeepAllAsync()));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhatAnInputMethodHides_IsKept_UntilItsResultIsThere(bool isFile)
    {
        using var folder = new TempFolder();
        var store = new EditorStore(folder.Path);
        using var bench = new EditorBench(store: store);
        if (isFile)
        {
            bench.Open(Way);
        }
        else
        {
            bench.App.Run(() => bench.Editor.Context.Commands.NewText.Execute());
            bench.App.FinishMotion();
        }

        bench.App.Type("an idea ");
        var text = bench.GetText(bench.View.Text);
        bench.App.Advance(TimeSpan.FromSeconds(1.1));
        bench.App.WaitUntil(() => GetKept(store) == 1);

        // The letter in work stands in the place of all of it, and only its result takes the text away. The last word was not kept before.
        bench.App.Type("more ");
        text = "an idea more " + text["an idea ".Length..];
        bench.App.Run(() => bench.View.Editor.SelectRange(0, bench.View.Text.Document.Length));
        bench.App.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "\u00b4", Caret = 1 });
        Assert.AreEqual(0, bench.Get(() => bench.View.Text.Document.Length));
        bench.App.Advance(TimeSpan.FromSeconds(2.1));
        Assert.IsEmpty(bench.Wait(() => bench.Session.KeepAllAsync()));
        Assert.AreEqual(text, Read());

        bench.App.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "\u00e9" });
        bench.App.Advance(TimeSpan.FromSeconds(2.1));
        bench.App.WaitUntil(() => Read() == "\u00e9");

        string? Read()
        {
            if (Directory.GetFiles(store.Unsaved.Folder!, "*.text") is not [var file])
            {
                return null;
            }

            using var stream = File.OpenRead(file);
            return KeptText.Read(stream).Text.ToString();
        }
    }

    [TestMethod]
    [Timeout(120_000)]
    public void AFullDisk_LeavesTheFile_AndSaysSo()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("Windows has other rights and no limit for files.");
            return;
        }

        using var folder = new TempFolder();
        var file = folder.Write($"work/{ChildApp.Numbers}", "all of it\n");
        using var child = ChildApp.Start(folder.Path, "full", mostBytes: 128 * 1024);
        var said = child.StandardOutput.ReadToEnd();
        child.WaitForExit();
        Assert.AreEqual(0, child.ExitCode, said);
        Assert.Contains("saved False", said);
        Assert.Contains("numbers.txt is not saved.", said);
        Assert.Contains("cannot be kept", said);
        Assert.AreEqual("all of it\n", File.ReadAllText(file));

        // Nothing that is not whole stays behind.
        Assert.HasCount(1, Directory.GetFiles(ChildApp.GetWork(folder.Path)));
        Assert.IsEmpty(Directory.GetFiles(ChildApp.GetOwn(folder.Path), "*.part", SearchOption.AllDirectories));
    }

    /// <summary>Kills the process at random moments. EDITOR_KILLS says how often.</summary>
    [TestMethod]
    [Timeout(1_800_000)]
    public void AProcessThatIsKilled_LosesTwoSecondsAtMost()
    {
        var count = Environment.GetEnvironmentVariable("EDITOR_KILLS") is { Length: > 0 } text ? int.Parse(text, CultureInfo.InvariantCulture) : 8;
        var ages = new ConcurrentBag<long>();
        Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => ages.Add(KillOnce(i)));
        var sorted = ages.Order().ToArray();
        TestContext.WriteLine($"{count} times killed. Lost: {sorted[count / 2]} ms in the middle, {sorted[^1]} ms at most.");
    }

    private static long KillOnce(int seed)
    {
        var random = new Random(seed);
        using var folder = new TempFolder();
        var file = folder.Write($"work/{ChildApp.Numbers}", ChildApp.Tail);
        var scene = seed % 2 == 0 ? "write" : "save";
        using var child = ChildApp.Start(folder.Path, scene);
        var typed = new List<(int Number, long Time)>();
        using var began = new ManualResetEventSlim();
        child.OutputDataReceived += (_, e) =>
        {
            if (e.Data?.Split(' ') is [var number, var time])
            {
                lock (typed)
                {
                    typed.Add((int.Parse(number, CultureInfo.InvariantCulture), long.Parse(time, CultureInfo.InvariantCulture)));
                }

                began.Set();
            }
        };
        child.BeginOutputReadLine();
        try
        {
            Assert.IsTrue(began.Wait(TimeSpan.FromSeconds(60)), "The process does not write.");
            Thread.Sleep(random.Next(4000));
        }
        finally
        {
            child.Kill();
            child.WaitForExit();
        }

        // The file of the user is always whole, and so is what was kept.
        var saved = GetLast(File.ReadAllText(file));
        using var store = new EditorStore(ChildApp.GetOwn(folder.Path));
        var texts = store.Unsaved.Open();
        Assert.IsEmpty(Directory.GetFiles(store.Unsaved.Folder!, "*.broken"));
        Assert.IsLessThanOrEqualTo(1, texts.Count);
        var kept = texts.Count > 0 ? GetLast(texts[0].Text.ToString()) : 0;
        var last = Math.Max(saved, kept);
        var (_, end) = typed[^1];
        return typed.FirstOrDefault(entry => entry.Number > last) is { Number: > 0 } lost ? AssertAge(end - lost.Time) : 0;

        long AssertAge(long age)
        {
            Assert.IsLessThan(2000, age, $"Kill {seed} ({scene}): the file has {saved}, the kept text {kept}, and {typed[^1].Number} were typed.");
            return age;
        }
    }

    /// <summary>Gets the last number of a text, and looks whether all before it and the rest are there.</summary>
    private static int GetLast(string text)
    {
        Assert.EndsWith(ChildApp.Tail, text);
        var numbers = text[..^ChildApp.Tail.Length].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < numbers.Length; i++)
        {
            Assert.AreEqual((i + 1).ToString(CultureInfo.InvariantCulture), numbers[i]);
        }

        return numbers.Length;
    }

    private static int GetKept(EditorStore store) => Directory.GetFiles(store.Unsaved.Folder!, "*.text").Length;

    private static string GetTabs(EditorBench bench) => bench.Get(() => string.Join(' ', bench.Editor.Sides.SelectMany(static side => side.Files).Select(static tab => tab.View.Text.Name + (tab.View.Text.IsChanged ? "*" : ""))));

    private static KeptText CreateKept(string id, string text) => new(id, null, id, null, new TextFormat(TextEncoding.Utf8, false, LineBreak.LineFeed), new TextSnapshot(text));
}

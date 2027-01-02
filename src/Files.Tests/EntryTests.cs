// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Files.Model;
using Files.Sources;

namespace Files.Tests;

/// <summary>How files are read, sorted and compared, without a window.</summary>
[TestClass]
public class EntryTests
{
    private static readonly CompareInfo s_language = CultureInfo.InvariantCulture.CompareInfo;

    /// <summary>What the list gets is the same as if somebody sorted and filtered all files each time, whatever has changed before.</summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void Arranged_IsTheSameAsAFreshSort(int seed)
    {
        var random = new Random(seed);
        var table = new EntryTable("/x");
        var arranged = new ArrangedEntries();
        var items = new List<FileEntry>();
        var files = new Dictionary<string, (FileKind Kind, long Size)>();
        var (order, filter) = (new FileOrder(FileColumn.Name, false, s_language), new FileFilter("", false, s_language));
        var edits = 0;
        for (var round = 0; round < 1200; round++)
        {
            for (var i = random.Next(random.Next(10) == 0 ? 200 : 5); i > 0; i--)
            {
                var name = $"{(random.Next(8) == 0 ? "." : "")}{(char)('a' + random.Next(4))}{random.Next(60)}";
                if (random.Next(3) == 0)
                {
                    files.Remove(name);
                }
                else
                {
                    files[name] = random.Next(5) == 0 ? (FileKind.Folder, 0) : (FileKind.File, random.Next(20));
                }
            }

            if (random.Next(6) == 0)
            {
                order = order with { Column = (FileColumn)random.Next(4), IsDescending = random.Next(2) == 0 };
            }

            if (random.Next(6) == 0)
            {
                filter = filter with { Term = random.Next(2) == 0 ? "" : ((char)('a' + random.Next(4))).ToString(), ShowsHidden = random.Next(2) == 0, Type = random.Next(4) == 0 ? (FileType)random.Next(FileTypes.Count) : null, IsLarge = random.Next(4) == 0 };
            }

            table.Begin("/x");
            foreach (var (name, (kind, size)) in files)
            {
                table.Take(name, kind, size, DateTime.UnixEpoch.AddDays(size), name[0] == '.' ? FileMarks.Hidden : 0);
            }

            table.End();
            var update = arranged.Update(table.TakeChange() is { } change ? [change] : [], order, filter);
            Apply(items, update);
            edits += update.Edits is { Length: > 0 } ? 1 : 0;
            var expected = table.All.Where(entry => filter.MatchesName(entry) && filter.MatchesChoice(entry, FileTypes.Get(entry))).Order(order).ToArray();
            CollectionAssert.AreEqual(expected, items);
            Assert.AreEqual(files.Count, update.TotalCount);
        }

        Assert.IsGreaterThan(100, edits);
    }

    /// <summary>Many files are sorted by keys, and few by their names. Both give the same order.</summary>
    [TestMethod]
    [DataRow("")]
    [DataRow("sv")]
    public void Keys_GiveTheSameOrder(string culture)
    {
        var random = new Random(5);
        string[] parts = ["a", "A", "ä", "z", "å", "10", "9", "007", " ", "-", "_", ".", "é", "e\u0301", "ß", "字", "😀"];
        var entries = Enumerable.Range(0, 5000).Select(i => new FileEntry(i, "/x", string.Concat(Enumerable.Range(0, 1 + random.Next(5)).Select(_ => parts[random.Next(parts.Length)])), random.Next(9) == 0 ? FileKind.Folder : FileKind.File, random.Next(9), default, 0)).ToArray();
        foreach (var column in Enum.GetValues<FileColumn>())
        {
            var order = new FileOrder(column, random.Next(2) == 0, CultureInfo.GetCultureInfo(culture).CompareInfo);
            FileEntry[] expected = [.. entries];
            Array.Sort(expected, order);
            CollectionAssert.AreEqual(expected, order.Sort(entries), $"{column}");
        }
    }

    [TestMethod]
    public void AFile_KeepsItsNumber_WhenItGrows()
    {
        var table = new EntryTable("/x");
        table.Begin("/x");
        var first = table.Take("a", FileKind.File, 1, default, 0);
        table.End();
        table.TakeChange();
        table.Begin("/x");
        Assert.AreSame(first, table.Take("a", FileKind.File, 1, default, 0));
        table.End();
        Assert.IsNull(table.TakeChange());
        table.Begin("/x");
        var larger = table.Take("a", FileKind.File, 2, default, 0);
        Assert.AreEqual(first.Id, larger.Id);
        Assert.AreNotEqual(first.Id, table.Take("a", FileKind.Folder, 0, default, 0).Id);
    }

    [TestMethod]
    public void Names_AreSortedAsPeopleCount()
    {
        string[] names = ["file 10", "File 9", "file 1", "émile", "Zoe", "adam"];
        Assert.AreEqual("adam, émile, file 1, File 9, file 10, Zoe", string.Join(", ", names.Order(Comparer<string>.Create((a, b) => FileOrder.CompareNames(a, b, s_language)))));
    }

    [TestMethod]
    public void ThePracticeRoot_HasNoParentButItsChildrenCanBeWatched()
    {
        var disk = new PracticeFiles(TimeProvider.System);
        var hints = 0;
        using var watch = disk.Watch(PracticeFiles.Root, _ => hints++);
        Assert.IsNotNull(watch);
        disk.AddFolder(PracticeFiles.Root);
        Assert.AreEqual(0, hints);
        disk.Write("note.txt", "hello");
        Assert.AreEqual(1, hints);
        disk.AddDisk("usb");
        Assert.IsNotNull(disk.Look(Path.Join(PracticeFiles.Root, "usb")));
        Assert.ThrowsExactly<DirectoryNotFoundException>(() => disk.Remove(PracticeFiles.Root));
    }

    [TestMethod]
    public void TemporaryNames_UseTheSeparatorsOfTheComputer()
    {
        using var temp = new TempFolder();
        Assert.AreEqual(Path.Join(temp.Path, "folder", "note.txt"), temp.Get("folder/note.txt"));
    }

    [TestMethod]
    public void ARealFolder_IsReadAsItIs()
    {
        using var temp = new TempFolder();
        temp.Write("a.txt", "hello");
        temp.Write(".hidden", "");
        temp.Write("folder/deep.txt", "x");

        // Windows tells the time of a folder later to the list in which it stands, when only a file in it has changed.
        Directory.SetLastWriteTimeUtc(temp.Get("folder"), new DateTime(2026, 5, 4, 3, 2, 1, DateTimeKind.Utc));
        File.CreateSymbolicLink(temp.Get("link"), temp.Get("a.txt"));
        File.CreateSymbolicLink(temp.Get("lost link"), temp.Get("nothing"));
        Directory.CreateSymbolicLink(temp.Get("folder link"), temp.Get("folder"));
        var source = new ComputerFiles(null, temp.Path);
        var table = new EntryTable(temp.Path);
        var entries = source.Read(temp.Path, table).ToDictionary(static entry => entry.Name);
        Assert.HasCount(6, entries);
        Assert.AreEqual((FileKind.File, 5L), (entries["a.txt"].Kind, entries["a.txt"].Size));
        Assert.AreEqual(FileKind.Folder, entries["folder"].Kind);
        Assert.AreEqual(FileKind.Link, entries["link"].Kind);
        Assert.AreEqual(FileKind.Link, entries["lost link"].Kind);
        Assert.AreEqual(FileKind.FolderLink, entries["folder link"].Kind);
        Assert.AreEqual(!OperatingSystem.IsWindows(), (entries[".hidden"].Marks & FileMarks.Hidden) != 0);
        foreach (var entry in entries.Values)
        {
            var stamp = source.Look(entry.Path)!.Value;
            Assert.AreEqual(entry.Kind == FileKind.FolderLink ? FileKind.Link : entry.Kind, stamp.Kind, entry.Name);
            Assert.AreEqual(entry.Modified, stamp.Modified, entry.Name);
        }

        Assert.AreEqual(entries["a.txt"].Size, source.Look(temp.Get("a.txt"))!.Value.Size);
    }

    [TestMethod]
    public void TheNumber_StaysWithTheFile()
    {
        using var temp = new TempFolder();
        var source = new ComputerFiles(null, temp.Path);
        var number = source.Look(temp.Write("a.txt", "x"))!.Value.Number;
        File.Move(temp.Get("a.txt"), temp.Get("b.txt"));
        Assert.AreEqual(number, source.Look(temp.Get("b.txt"))!.Value.Number);
        Assert.IsNull(source.Look(temp.Get("a.txt")));
        Assert.IsNull(source.Look(temp.Get("b.txt/c")));
        Assert.AreNotEqual(number, source.Look(temp.Write("a.txt", "x"))!.Value.Number);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public void APipe_IsNoFile()
    {
        using var temp = new TempFolder();
        using var process = System.Diagnostics.Process.Start("mkfifo", [temp.Get("pipe")]);
        process.WaitForExit();
        Assert.AreEqual(FileKind.Other, new ComputerFiles(null, temp.Path).Look(temp.Get("pipe"))!.Value.Kind);
    }

    [TestMethod]
    [DataRow(new byte[] { 0x61, 0x62 }, true, "ab")]
    [DataRow(new byte[] { 0x61, 0xC3 }, false, "a", DisplayName = "A letter that is cut")]
    [DataRow(new byte[] { 0x61, 0xC3 }, true, null, DisplayName = "Half a letter at the end of a file")]
    [DataRow(new byte[] { 0x61, 0x00 }, true, null, DisplayName = "A zero")]
    [DataRow(new byte[] { 0xFF, 0xFE, 0x61, 0x00, 0x62 }, false, "a", DisplayName = "UTF-16")]
    [DataRow(new byte[] { 0xEF, 0xBB, 0xBF, 0x61 }, true, "a", DisplayName = "UTF-8 with a mark")]
    [DataRow(new byte[0], true, "")]
    public void ATextIsWhatCanBeRead(byte[] bytes, bool isWhole, string? expected) => Assert.AreEqual(expected, FilePreview.GetText(bytes, isWhole));

    [TestMethod]
    [DataRow(0L, "0 B")]
    [DataRow(999L, "999 B")]
    [DataRow(1000L, "1.0 KB")]
    [DataRow(99_949L, "99.9 KB")]
    [DataRow(99_950L, "100 KB")]
    [DataRow(999_499L, "999 KB")]
    [DataRow(999_500L, "1.0 MB")]
    [DataRow(long.MaxValue, "9.2 EB")]
    public void Sizes(long size, string expected)
    {
        var last = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Assert.AreEqual(expected, Views.FileTexts.GetSize(size));
        CultureInfo.CurrentCulture = last;
    }

    private static void Apply(List<FileEntry> items, EntryUpdate update)
    {
        if (update.Edits is null)
        {
            items.Clear();
            items.AddRange(update.Shown);
            return;
        }

        foreach (var (kind, index, entry) in update.Edits)
        {
            switch (kind)
            {
                case EntryEditKind.Insert:
                    items.Insert(index, entry);
                    break;
                case EntryEditKind.Remove:
                    Assert.AreSame(entry, items[index]);
                    items.RemoveAt(index);
                    break;
                default:
                    Assert.AreEqual(entry.Id, items[index].Id);
                    items[index] = entry;
                    break;
            }
        }
    }
}

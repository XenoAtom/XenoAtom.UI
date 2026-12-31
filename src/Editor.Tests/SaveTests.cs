// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using Editor.Sources;
using XenoAtom.UI.Text;

namespace Editor.Tests;

/// <summary>A file never loses what somebody has written, whoever that was.</summary>
[TestClass]
public class SaveTests
{
    private const string Way = "src/Tideline/Station.cs";

    [TestMethod]
    public void AChangeFromOutside_IsNotOverwritten_BeforeSomebodyAnswers()
    {
        using var bench = new EditorBench();
        var (disk, path, text) = Change(bench);
        disk.Write(path, "theirs\n");

        // Whoever presses the keys twice has not answered.
        for (var i = 1; i <= 2; i++)
        {
            Assert.IsFalse(bench.Wait(() => text.SaveAsync()));
            Assert.HasCount(i, bench.Told);
            Assert.Contains("Station.cs is not saved", bench.Told[^1]);
        }

        Assert.AreEqual(OutsideChange.Changed, bench.Get(() => text.Outside));
        Assert.AreEqual("theirs\n", disk.TryRead(path));

        Assert.IsTrue(bench.Wait(() => text.SaveAsync(replacesChanges: true)));
        Assert.StartsWith("mine ", disk.TryRead(path)!);
        Assert.IsFalse(bench.Get(() => text.IsChanged));
    }

    [TestMethod]
    public void AChangeBetweenTheLookAndTheWrite_IsNotOverwritten()
    {
        using var bench = new EditorBench();
        var (disk, path, text) = Change(bench);
        disk.Writing = _ =>
        {
            disk.Writing = null;
            disk.Write(path, "theirs\n");
        };
        Assert.IsFalse(bench.Wait(() => text.SaveAsync()));
        Assert.AreEqual("theirs\n", disk.TryRead(path));
        Assert.AreEqual(OutsideChange.Changed, bench.Get(() => text.Outside));
        Assert.StartsWith("mine ", bench.GetText(text));
    }

    [TestMethod]
    public void AFileThatHasGone_IsSeen_AndWrittenAgain()
    {
        using var bench = new EditorBench();
        var (disk, path, text) = Open(bench);
        disk.Delete(path);
        bench.Wait(text.CheckAsync);
        Assert.AreEqual(OutsideChange.Gone, bench.Get(() => text.Outside));
        Assert.IsTrue(bench.Get(() => text.IsChanged), "The only copy of the text is here.");

        // Somebody else can be faster.
        disk.Write(path, "theirs\n");
        Assert.IsFalse(bench.Wait(() => text.SaveAsync()));
        Assert.AreEqual("theirs\n", disk.TryRead(path));

        disk.Delete(path);
        bench.Wait(text.CheckAsync);
        Assert.IsTrue(bench.Wait(() => text.SaveAsync()));
        Assert.AreEqual(bench.GetText(text), disk.TryRead(path));
        Assert.AreEqual(OutsideChange.None, bench.Get(() => text.Outside));
    }

    [TestMethod]
    public void AnotherName_NeverTakesAFileThatIsThere()
    {
        using var bench = new EditorBench();
        var (disk, path, text) = Change(bench);
        var other = bench.Folder.GetPath("readme.md");
        var before = disk.TryRead(other);
        Assert.IsFalse(bench.Wait(() => text.SaveAsync(other, replacesChanges: false)));
        Assert.AreEqual(before, disk.TryRead(other));
        Assert.AreEqual(path, bench.Get(() => text.Path));

        // Two tabs with two texts for one file would write over each other.
        bench.Open("readme.md");
        Assert.IsFalse(bench.Wait(() => text.SaveAsync(other, replacesChanges: true)));
        Assert.AreEqual(before, disk.TryRead(other));
    }

    [TestMethod]
    public void TheTextOfAnotherProgram_IsAStepThatUndoTakesBack()
    {
        using var bench = new EditorBench();
        var (disk, path, text) = Change(bench);
        var mine = bench.GetText(text);
        disk.Write(path, "theirs\n");
        bench.Wait(text.CheckAsync);
        Assert.AreEqual(OutsideChange.Changed, bench.Get(() => text.Outside));
        bench.Wait(text.ReloadAsync);
        Assert.AreEqual("theirs\n", bench.GetText(text));
        Assert.IsFalse(bench.Get(() => text.IsChanged));
        bench.App.Run(() => text.Document.Undo());
        Assert.AreEqual(mine, bench.GetText(text));
    }

    [TestMethod]
    public void ACharacterThatTheEncodingDoesNotHave_LeavesTheFile_AndSaysSo()
    {
        using var bench = new EditorBench();
        var disk = (PracticeDisk)bench.Disk;
        var path = bench.Folder.GetPath("old.txt");
        disk.Write(path, [.. "caf"u8, 0xE9, (byte)'\n']);
        var text = bench.Open("old.txt").Text;
        Assert.AreEqual(TextEncoding.Latin1, bench.Get(() => text.Document.Format.Encoding));
        bench.App.Type("→");
        Assert.IsFalse(bench.Wait(() => text.SaveAsync()));
        Assert.HasCount(5, disk.TryReadBytes(path)!);
        Assert.IsTrue(bench.Get(() => text.IsChanged));
    }

    [TestMethod]
    public void ASaveDuringASave_IsNotForgotten()
    {
        using var bench = new EditorBench();
        var (disk, path, text) = Change(bench);
        using var gate = new ManualResetEventSlim();
        disk.Writing = _ => gate.Wait(TimeSpan.FromSeconds(30));
        Task<bool> first = null!, second = null!;
        bench.App.Run(() => first = text.SaveAsync());
        bench.App.Type("more ");
        bench.App.Run(() => second = text.SaveAsync());
        gate.Set();
        bench.App.WaitUntil(() => first.IsCompleted && second.IsCompleted);
        Assert.IsTrue(first.Result && second.Result);
        Assert.StartsWith("mine more ", disk.TryRead(path)!);
        Assert.IsFalse(bench.Get(() => text.IsChanged || text.IsSaving));
    }

    [TestMethod]
    public void ADiskThatDoesNotTakeIt_LeavesTheFile_AndTheTextStaysChanged()
    {
        using var bench = new EditorBench();
        var (disk, path, text) = Change(bench);
        var before = disk.TryRead(path);
        disk.Writing = _ => throw new IOException("No space is left on the disk.");
        Assert.IsFalse(bench.Wait(() => text.SaveAsync()));
        Assert.AreEqual(before, disk.TryRead(path));
        Assert.IsTrue(bench.Get(() => text.IsChanged));
        Assert.Contains("No space is left", string.Join('\n', bench.Told));

        disk.Writing = null;
        Assert.IsTrue(bench.Wait(() => text.SaveAsync()));
        Assert.StartsWith("mine ", disk.TryRead(path)!);
    }

    private static (PracticeDisk Disk, string Path, OpenText Text) Open(EditorBench bench) => ((PracticeDisk)bench.Disk, bench.Folder.GetPath(Way), bench.Open(Way).Text);

    private static (PracticeDisk Disk, string Path, OpenText Text) Change(EditorBench bench)
    {
        var opened = Open(bench);
        bench.App.Type("mine ");
        return opened;
    }
}

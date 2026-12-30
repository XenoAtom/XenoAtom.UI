// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;

namespace Files.Tests;

/// <summary>Copies and moves to disks that are full, strict, pulled out or without a trash.</summary>
[TestClass]
public sealed class OtherDiskTests
{
    /// <summary>A folder on another disk of this computer, for the tests that need one. Without it they do not run.</summary>
    private const string OtherDisk = "FILES_OTHER_DISK";

    [TestMethod]
    public void ADiskThatGetsFull_KeepsNoPart_AndTheSourceStays()
    {
        using var bench = WorkBench.Create(isReal: false);
        var usb = bench.Disk.AddDisk("usb");
        bench.With("a/one=1234567890", "a/two=1234567890", "small=1");
        var before = bench.GetAll();
        usb.Capacity = 15;
        foreach (var isMove in (bool[])[true, false])
        {
            var run = bench.Fail(bench.CreateTransfer("a", "usb", isMove).Run, "no room");
            Assert.IsEmpty(run.Steps);
            bench.AssertAll(before);
            Assert.AreEqual(0, usb.Used);
        }

        // What fits is there all the same.
        bench.Fail(bench.CreateTransfer("a small", "usb", isMove: true).Run, "no room");
        bench.AssertAll("a/one=1234567890", "a/two=1234567890", "usb/small=1");
    }

    [TestMethod]
    public void ACopyThatIsDamaged_DoesNotDeleteTheSource()
    {
        using var bench = WorkBench.Create(isReal: false);
        bench.Disk.AddDisk("usb");
        bench.With("a/one=right");
        bench.Disk.OnStep = (step, path) =>
        {
            if (step == "Flush")
            {
                // As long as the right one, with the date of the right one.
                var date = bench.Source.Look(path)!.Value.Modified;
                bench.Disk.OnStep = null;
                bench.Disk.Write(path, "wrong");
                bench.Disk.SetNode(path, modified: date);
            }
        };
        bench.Fail(bench.CreateTransfer("a", "usb", isMove: true).Run, "is not the same");
        Assert.AreEqual("right", bench.TryRead("a/one"));
    }

    [TestMethod]
    public void ADiskThatIsPulledOut_LeavesTheSource_AndSaysWhatIsLeft()
    {
        using var bench = WorkBench.Create(isReal: false);
        var usb = bench.Disk.AddDisk("usb");
        bench.With("a/one=1", "a/two=2");
        var count = 0;
        bench.Disk.OnStep = (step, _) => usb.IsAway |= step == "CopyPart" && ++count == 6;
        var run = bench.Fail(bench.CreateTransfer("a", "usb", isMove: true).Run, "could not be deleted");
        Assert.IsTrue(run.HasLeftovers);
        usb.IsAway = false;
        Assert.AreEqual("1 2", string.Join(' ', bench.TryRead("a/one"), bench.TryRead("a/two")));
    }

    [TestMethod]
    public void NamesThatTheDiskDoesNotAllow_AreAskedAbout()
    {
        foreach (var isMove in (bool[])[false, true])
        {
            using var bench = WorkBench.Create(isReal: false);
            bench.Disk.AddDisk("usb").IsStrict = true;
            bench.With("what?=1", "a/12:30.txt=2", "a/CON=3", "a/fine=4");
            var asked = new List<string>();
            bench.OnName = possible =>
            {
                asked.Add(possible);
                return possible;
            };
            bench.Do(bench.CreateTransfer("what? a", "usb", isMove).Run);
            Assert.AreEqual("12_30.txt _CON what_", string.Join(' ', asked.Order(StringComparer.Ordinal)));
            CollectionAssert.IsSubsetOf((string[])["usb/what_=1", "usb/a/12_30.txt=2", "usb/a/_CON=3", "usb/a/fine=4"], bench.GetAll());
            Assert.HasCount(isMove ? 4 : 8, bench.GetAll());
        }

        // One that is left out of a move keeps the folder at its place.
        using var other = WorkBench.Create(isReal: false);
        other.Disk.AddDisk("usb").IsStrict = true;
        other.With("a/12:30.txt=2", "a/fine=4");
        var before = other.GetAll();
        other.OnName = static _ => null;
        other.Fail(other.CreateTransfer("a", "usb", isMove: true).Run, "was left out");
        other.AssertAll(before);
        other.Do(other.CreateTransfer("a", "usb", isMove: false).Run);
        other.AssertAll([.. before.Except(["usb/"]), "usb/a/fine=4"]);
    }

    [TestMethod]
    public void TwoNamesThatAreOneForTheDisk_AreBothThere()
    {
        foreach (var isMove in (bool[])[false, true])
        {
            using var bench = WorkBench.Create(isReal: false);
            bench.Disk.AddDisk("usb", isCaseSensitive: false);
            bench.With("a/letter.txt=1", "a/LETTER.TXT=2");
            var run = bench.Do(bench.CreateTransfer("a", "usb", isMove).Run);
            var copies = bench.GetAll("usb/a");
            Assert.HasCount(2, copies);
            Assert.HasCount(1, run.Notes);
            CollectionAssert.AreEquivalent((string[])["1", "2"], copies.Select(static file => file[^1..]).ToArray());
            bench.Undo(run);
        }
    }

    [TestMethod]
    public void WithoutATrash_TheOldFileGoesOnlyAfterAQuestion_AndOnlyWhenTheNewOneIsThere()
    {
        for (var step = 0; ; step++)
        {
            using var bench = WorkBench.Create(isReal: false);
            var usb = bench.Disk.AddDisk("usb");
            usb.HasTrash = false;
            bench.With("a=new", "usb/a=old");
            bench.OnConflict = static _ => new ConflictAnswer(ConflictChoice.Replace, false);
            bench.OnDelete = static _ => false;
            bench.Do(bench.CreateTransfer("a", "usb", isMove: true).Run);
            bench.AssertAll("a=new", "usb/a=old");

            bench.OnDelete = static _ => true;
            var count = 0;
            bench.Disk.OnStep = (_, _) =>
            {
                if (count++ == step)
                {
                    throw new IOException("This step fails.");
                }
            };
            var (run, error) = bench.Try(bench.CreateTransfer("a", "usb", isMove: true).Run);
            bench.Disk.OnStep = null;
            var now = string.Join('\n', bench.GetAll());
            StringAssert.Contains(now, "=new");
            if (!now.Contains("usb/a=new", StringComparison.Ordinal))
            {
                StringAssert.Contains(now, "=old", $"The old one has gone, and the new one is not there. Step {step}");
            }

            if (count <= step)
            {
                Assert.IsNull(error);
                bench.AssertAll("usb/a=new");
                bench.Fail(new UndoEntry("It", run.Steps).Run, "was deleted for good");
                return;
            }
        }
    }

    [TestMethod]
    public void WhatHasNoContent_IsLeftOutOfACopy_AndStopsAMove()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("Windows has no pipes among the files.");
        }

        using var bench = WorkBench.Create(isReal: true).With("a/one=1", "c/");
        Assert.AreEqual(0, MakePipe(bench.Get("a/pipe")));
        var run = bench.Copy("a", "c");
        Assert.HasCount(1, run.Notes);
        Assert.AreEqual("c/a/one=1", string.Join(' ', bench.GetAll("c").Select(static file => "c/" + file)));
        bench.Fail(bench.CreateTransfer("a/pipe", "c", isMove: false).Run, "no content");

        // On the same disk it is only another name.
        bench.Move("a/pipe", "c");
        Assert.AreEqual(FileKind.Other, bench.Source.Look(bench.Get("c/pipe"))!.Value.Kind);
    }

    [TestMethod]
    public void TwoRealDisks_MoveAndComeBack()
    {
        if (Environment.GetEnvironmentVariable(OtherDisk) is not { Length: > 0 } place)
        {
            Assert.Inconclusive($"{OtherDisk} names no folder on another disk.");
            return;
        }

        var other = Directory.CreateDirectory(Path.Join(place, $"xaui-files-{Guid.NewGuid():N}")).FullName;
        try
        {
            using var bench = WorkBench.Create(isReal: true).With("a/in/one=1", "a/two=2", "a/zero=", "a/empty/", "large=" + new string('x', 5_000_000));
            var before = bench.GetAll();
            var date = File.GetLastWriteTimeUtc(bench.Get("a/two"));
            var run = bench.Do(new FileTransfer([bench.Get("a"), bench.Get("large")], other, isMove: true).Run);
            Assert.IsEmpty(bench.GetAll());
            Assert.AreEqual("2", File.ReadAllText(Path.Join(other, "a", "two")));

            // Some disks write a date in steps of two seconds.
            Assert.IsLessThanOrEqualTo(2, Math.Abs((File.GetLastWriteTimeUtc(Path.Join(other, "a", "two")) - date).TotalSeconds));
            Assert.IsInstanceOfType<UndoStep.MovedAcross>(run.Steps[0]);
            bench.Undo(run);
            bench.AssertAll(before);
            Assert.IsEmpty(Directory.GetFileSystemEntries(other));

            run = bench.Do(new FileTransfer([bench.Get("a")], other, isMove: false).Run);
            Assert.HasCount(1, bench.Source.Read(other, new EntryTable(other)).ToArray());
            Assert.IsTrue(Directory.Exists(Path.Join(other, "a", "empty")));
            bench.AssertAll(before);
        }
        finally
        {
            Assert.StartsWith("xaui-files-", Path.GetFileName(other));
            Directory.Delete(other, recursive: true);
        }
    }

    private static int MakePipe(string path)
    {
        using var process = System.Diagnostics.Process.Start("mkfifo", [path]);
        process.WaitForExit();
        return process.ExitCode;
    }
}

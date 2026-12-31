// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.Versioning;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>The trash of Linux, in folders of the test. It works on macOS in the same way.</summary>
[TestClass]
[UnsupportedOSPlatform("windows")]
public sealed class TrashTests
{
    private string _folder = "";
    private string _trash = "";

    [TestInitialize]
    public void CreateFolder()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("Windows has no such trash.");
        }

        // The system can have a link on the way to it, as macOS does.
        _folder = Directory.CreateTempSubdirectory("xaui-trash-").FullName;
        _folder = Directory.Exists("/private" + _folder) ? "/private" + _folder : _folder;
        _trash = Path.Combine(_folder, "data", "Trash");
    }

    [TestCleanup]
    public void DeleteFolder()
    {
        if (_folder.Length > 0)
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [TestMethod]
    public void AFile_GoesIntoTheTrash_WithItsPlace()
    {
        var path = Write("a é%.txt", "one");
        Move(path);
        Assert.IsFalse(File.Exists(path));
        Assert.AreEqual("one", File.ReadAllText(Path.Combine(_trash, "files", "a é%.txt")));
        var text = File.ReadAllLines(Path.Combine(_trash, "info", "a é%.txt.trashinfo"));
        Assert.AreEqual("[Trash Info]", text[0]);
        Assert.AreEqual($"Path={_folder}/a%20%C3%A9%25.txt", text[1]);
        Assert.IsTrue(DateTime.TryParseExact(text[2], "'DeletionDate='yyyy-MM-ddTHH:mm:ss", null, default, out var time));
        Assert.IsTrue(Math.Abs((DateTime.Now - time).TotalMinutes) < 5);
        Assert.AreEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(_trash));
    }

    [TestMethod]
    public void TheSameName_GetsANumber()
    {
        for (var i = 1; i <= 3; i++)
        {
            Move(Write("a.tar.gz", $"{i}"));
        }

        // A file without its text has a name too.
        Directory.CreateDirectory(Path.Combine(_folder, "b"));
        File.WriteAllText(Path.Combine(_trash, "files", "b"), "lost");
        Move(Path.Combine(_folder, "b"));
        CollectionAssert.AreEqual(new[] { "a.tar.2.gz=2", "a.tar.3.gz=3", "a.tar.gz=1", "b=lost" }, Directory.GetFiles(Path.Combine(_trash, "files")).Select(static file => $"{Path.GetFileName(file)}={File.ReadAllText(file)}").Order(StringComparer.Ordinal).ToArray());
        Assert.IsTrue(Directory.Exists(Path.Combine(_trash, "files", "b.2")));
        Assert.IsTrue(File.Exists(Path.Combine(_trash, "info", "b.2.trashinfo")));
    }

    [TestMethod]
    public void AFile_ComesBack_AndNeverReplacesAnother()
    {
        var path = Write("a.txt", "one");
        var place = new FolderTrash { Home = _trash }.Move(path);
        Assert.AreEqual(Path.Combine(_trash, "files", "a.txt"), place);
        Write("a.txt", "two");
        Assert.ThrowsExactly<IOException>(() => FolderTrash.Restore(place, path));
        Assert.AreEqual("two", File.ReadAllText(path));
        Assert.AreEqual("one", File.ReadAllText(place));
        File.Delete(path);
        FolderTrash.Restore(place, path);
        Assert.AreEqual("one", File.ReadAllText(path));
        Assert.IsEmpty(Directory.GetFileSystemEntries(Path.Combine(_trash, "files")));
        Assert.IsEmpty(Directory.GetFileSystemEntries(Path.Combine(_trash, "info")));
        Assert.ThrowsExactly<IOException>(() => FolderTrash.Restore(place, path));
    }

    [TestMethod]
    public void ARename_NeverReplacesWhatIsThere()
    {
        // As when another program puts a file there between the look and the move.
        var (from, to) = (Write("from", "mine"), Write("to", "not mine"));
        Assert.AreEqual(17, FolderTrash.Rename(from, to));
        Assert.AreEqual("mine", File.ReadAllText(from));
        Assert.AreEqual("not mine", File.ReadAllText(to));
        Assert.AreEqual(0, FolderTrash.Rename(from, to + "2"));
        Assert.AreEqual("mine", File.ReadAllText(to + "2"));
    }

    [TestMethod]
    public void AFolder_AndALink_GoThemselves()
    {
        var file = Write("folder/inside.txt", "stays inside");
        var kept = Write("kept.txt", "kept");
        File.CreateSymbolicLink(Path.Combine(_folder, "link"), kept);
        File.CreateSymbolicLink(Path.Combine(_folder, "broken"), Path.Combine(_folder, "nothing"));
        var results = MoveAll(Path.GetDirectoryName(file)! + "/", Path.Combine(_folder, "link"), Path.Combine(_folder, "broken"));
        Assert.IsTrue(results.All(static result => result.IsMoved), string.Join("\n", results));
        Assert.AreEqual("kept", File.ReadAllText(kept));
        Assert.AreEqual("stays inside", File.ReadAllText(Path.Combine(_trash, "files", "folder", "inside.txt")));
        Assert.AreEqual(kept, new FileInfo(Path.Combine(_trash, "files", "link")).LinkTarget);
        Assert.IsNotNull(new FileInfo(Path.Combine(_trash, "files", "broken")).LinkTarget);
    }

    [TestMethod]
    public void WhatFails_StaysWhereItIs_AndStopsNothing()
    {
        var (first, last) = (Write("first", "1"), Write("last", "2"));
        var results = MoveAll(first, Path.Combine(_folder, "nothing"), _trash, _folder, "/", last);
        CollectionAssert.AreEqual(new[] { true, false, false, false, false, true }, results.Select(static result => result.IsMoved).ToArray(), string.Join("\n", results));
        Assert.IsInstanceOfType<FileNotFoundException>(results[1].Error);
        CollectionAssert.AreEqual(new[] { "first", "last" }, GetNames("files"));
        CollectionAssert.AreEqual(new[] { "first.trashinfo", "last.trashinfo" }, GetNames("info"), "No text stays for a file that is not there.");

        // What is in the trash stays as it is.
        Assert.IsFalse(MoveAll(Path.Combine(_trash, "files", "first"))[0].IsMoved);
        CollectionAssert.AreEqual(new[] { "first", "last" }, GetNames("files"));
    }

    [TestMethod]
    public void AfterACancel_TheOthersStay()
    {
        var paths = new[] { Write("a", ""), Write("b", ""), Write("c", "") };
        using var source = new CancellationTokenSource();
        var trash = new FolderTrash { Home = _trash };
        var results = new SystemTrash(path =>
        {
            var place = trash.Move(path);
            source.Cancel();
            return place;
        }, FolderTrash.Restore).MoveAsync(new FileList(paths), source.Token).AsTask().GetAwaiter().GetResult();
        CollectionAssert.AreEqual(new[] { true, false, false }, results.Select(static result => result.IsMoved).ToArray());
        Assert.IsInstanceOfType<OperationCanceledException>(results[2].Error);
        Assert.IsTrue(File.Exists(paths[1]) && File.Exists(paths[2]));
    }

    [TestMethod]
    public void ALongName_IsCut()
    {
        var name = new string('é', 120) + ".txt";
        Move(Write(name, "long"));
        Move(Write(name, "long"));
        Assert.HasCount(2, GetNames("files"));
        StringAssert.Contains(File.ReadAllText(Directory.GetFiles(Path.Combine(_trash, "info"))[0]), Uri.EscapeDataString(name));
    }

    [TestMethod]
    public void AFileWithoutAPath_HasAnError()
    {
        var result = new SystemTrash(static _ => throw new AssertFailedException(), FolderTrash.Restore).MoveAsync(new FileList([new Token()])).AsTask().GetAwaiter().GetResult().Single();
        Assert.IsInstanceOfType<NotSupportedException>(result.Error);
    }

    [TestMethod]
    public void TheDisk_IsTheLongestPlace()
    {
        string[] lines =
        [
            "22 1 8:1 / / rw,relatime shared:1 - ext4 /dev/sda1 rw",
            "23 22 8:2 / /home rw - ext4 /dev/sda2 rw",
            @"24 22 8:3 / /media/My\040disk rw - vfat /dev/sdb1 rw",
            "short",
        ];
        Assert.AreEqual("/", FolderTrash.FindMount(lines, "/homes/ada"));
        Assert.AreEqual("/home", FolderTrash.FindMount(lines, "/home/ada"));
        Assert.AreEqual("/home", FolderTrash.FindMount(lines, "/home"));
        Assert.AreEqual("/media/My disk", FolderTrash.FindMount(lines, "/media/My disk/photos"));
        Assert.IsNull(FolderTrash.FindMount([], "/home"));
    }

    private string Write(string name, string text)
    {
        var path = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    private void Move(string path) => Assert.IsNull(MoveAll(path)[0].Error);

    private ImmutableArray<TrashResult> MoveAll(params string[] paths)
        => new SystemTrash(new FolderTrash { Home = _trash, FindDisk = static _ => null }.Move, FolderTrash.Restore).MoveAsync(new FileList(paths)).AsTask().GetAwaiter().GetResult();

    private string[] GetNames(string folder) => [.. Directory.GetFileSystemEntries(Path.Combine(_trash, folder)).Select(static path => Path.GetFileName(path)!).Order(StringComparer.Ordinal)];

    private sealed class Token() : FileGrant("token.txt", path: null);
}

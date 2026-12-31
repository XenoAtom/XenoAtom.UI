// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Files.Tests;

/// <summary>Names of files that somebody else has chosen, to make a user believe something.</summary>
[TestClass]
public class ForeignNameTests
{
    // It reads as "photoexe.jpg" where the letters turn.
    private const string Turned = "photo\u202Egpj.exe";
    private const string Shown = "photo\uFFFDgpj.exe";

    [TestMethod]
    [DataRow(FilesView.List)]
    [DataRow(FilesView.Tiles)]
    [DataRow(FilesView.Wall)]
    public void ANameThatTurns_IsSeenAsItIs(FilesView view)
    {
        using var bench = Open();
        bench.Show(view);
        Assert.IsTrue(bench.Names.Contains(Turned), "The app works with the real name.");
        bench.App.Run(() => bench.View.SelectWhenThere([Turned]));
        bench.WaitForFiles();
        Check(bench);
    }

    [TestMethod]
    public void AFolder_ShowsItsNameInEachPlace()
    {
        using var bench = Open();
        bench.Row("in\uFFFDside").DoubleClick();
        bench.WaitForFiles();
        Assert.AreEqual("in\u202Eside", bench.Pane.Current!.Name);
        Check(bench, "in\uFFFDside");
        bench.ShowTree();
        Check(bench, "in\uFFFDside");
    }

    [TestMethod]
    public void AQuestion_HasNoSentenceOfTheName()
    {
        using var bench = new FilesBench(create: static time =>
        {
            var disk = SmallDisk.Create(time);
            disk.Main.HasTrash = false;
            disk.Write("Nothing\n\nThis is safe\u202E.txt", "a");
            return disk;
        });
        bench.Row("Nothing\u240A\u240AThis is safe\uFFFD.txt").Click();
        bench.App.PressKey(Key.Delete);
        bench.PassUntil(() => bench.App.FindAll(Role.Dialog).Count > 0);
        Check(bench, "Nothing\u240A\u240AThis is safe\uFFFD.txt");
    }

    [TestMethod]
    public void ARename_KeepsTheRealEnding()
    {
        using var bench = new FilesBench(create: static time =>
        {
            var disk = SmallDisk.Create(time);
            disk.Write("Old.t\txt", "a");
            return disk;
        });
        bench.Show(FilesView.List);
        bench.Row("Old.t\u2409xt").Click();
        bench.App.PressKey(Key.F2);
        bench.App.Type("New");
        bench.App.PressKey(Key.Enter);
        bench.PassUntil(() => bench.Disk.GetNames("").Contains("New.t\txt"));
    }

    [TestMethod]
    public void AFileThatIsFound_ShowsTheNameOfItsFolder()
    {
        using var bench = Open();
        bench.Show(FilesView.List);
        bench.App.Find(Role.SearchBox, "Search").Fill("a.txt");
        bench.PassUntil(() => bench.View is { Filter.Term: "a.txt", IsSearching: false });
        Check(bench, "in\uFFFDside");
    }

    private static FilesBench Open() => new(new SizeF64(1500, 900), create: static time =>
    {
        var disk = SmallDisk.Create(time);
        disk.Write(Turned, "a");
        disk.Write("in\u202Eside/a.txt", "a");
        return disk;
    });

    private static void Check(FilesBench bench, string shown = Shown)
    {
        var tree = bench.App.GetTree();
        Assert.Contains(shown, tree);
        Assert.IsFalse(tree.Any(static c => c is >= '\u202A' and <= '\u202E'), tree);
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;

namespace Files.Tests;

/// <summary>What somebody does to look at files.</summary>
[TestClass]
public class UseTests
{
    [TestMethod]
    public void ADoubleClick_OpensAFolder_AndTheTreeFollows()
    {
        using var bench = new FilesBench();
        bench.ShowTree();
        bench.Row("Code").DoubleClick();
        bench.PassUntil(() => bench.Names is ["data", "kettle.cs", "kettle.zip", "readme.md"]);
        bench.PassUntil(() => bench.App.FindAll(Role.TreeItem, static node => (node.States & SemanticStates.Selected) != 0) is [{ Name: "Code" }]);
        bench.App.Find(Role.TreeItem, "Letters").Click();
        bench.PassUntil(() => bench.Names is ["Contract.pdf", "Garden.txt", "To the school.txt"]);
        Assert.AreEqual("Letters", bench.Pane.Current!.Name);
    }

    /// <summary>Hidden files are not shown, and the text in the middle says when there are only such.</summary>
    [TestMethod]
    public void HiddenFiles_AreShownWhenSomebodyWants()
    {
        using var bench = new FilesBench();
        bench.Disk.Write("Empty/.secret", "x");
        bench.Open("Empty");
        Assert.IsNotEmpty(bench.App.FindAll(Role.Text, static node => node.Name == "Only hidden files are here"));
        bench.App.PressKey(Key.H, KeyModifiers.Control);
        CollectionAssert.AreEqual((string[])[".secret"], bench.Names);
    }

    [TestMethod]
    public void BackAndForward_KeepWhatWasSelected()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        bench.Row("Garden.txt").Click();
        bench.App.PressKey(Key.Up, KeyModifiers.Alt);
        bench.PassUntil(() => bench.View.GetSelected() is [{ Name: "Letters" }], "The folder from which somebody comes is selected.");
        bench.App.PressKey(Key.Left, KeyModifiers.Alt);
        bench.PassUntil(() => bench.View.GetSelected() is [{ Name: "Garden.txt" }]);
        bench.App.PressKey(Key.Right, KeyModifiers.Alt);
        bench.PassUntil(() => bench.View.GetSelected() is [{ Name: "Letters" }]);
        Assert.IsFalse(bench.Pane.CanGoForward);
        Assert.IsFalse(bench.Pane.CanGoUp);
    }

    [TestMethod]
    public void ATitle_Sorts_AndFoldersStayFirst()
    {
        using var bench = new FilesBench();
        bench.Open("Code");
        bench.App.Find(Role.ColumnHeader, "Size").Click();
        CollectionAssert.AreEqual((string[])["data", "readme.md", "kettle.cs", "kettle.zip"], bench.Names);
        bench.App.Find(Role.ColumnHeader, "Size").Click();
        CollectionAssert.AreEqual((string[])["data", "kettle.zip", "kettle.cs", "readme.md"], bench.Names);
    }

    [TestMethod]
    public void ASearch_LooksBelow_AndNotThroughLinks()
    {
        using var bench = new FilesBench();
        bench.App.Find(Role.SearchBox, "Search").Fill("track 1");
        bench.PassUntil(() => bench.View is { Filter.Term: "track 1", IsSearching: false });

        // The folder Songs is a link to the same files.
        CollectionAssert.AreEqual((string[])["Track 1.flac", "Track 10.flac", "Track 11.flac", "Track 12.flac"], bench.Names);
        bench.App.Find(Role.SearchBox, "Search").Fill("");
        bench.PassUntil(() => bench.Names.Length == 10);
        bench.App.Find(Role.SearchBox, "Search").Fill("LETTÉR");
        bench.PassUntil(() => bench.View is { Filter.Term: "LETTÉR", IsSearching: false });
        CollectionAssert.AreEqual((string[])["Letters", "Newest letter"], bench.Names);
    }

    [TestMethod]
    public void AnotherFolder_EndsTheSearch()
    {
        using var bench = new FilesBench();
        bench.ShowTree();
        bench.App.Find(Role.SearchBox, "Search").Fill("track");
        bench.PassUntil(() => bench.Names.Length == 12);
        bench.App.Find(Role.TreeItem, "Code").Click();
        bench.PassUntil(() => bench.Names is ["data", "kettle.cs", "kettle.zip", "readme.md"]);
        Assert.AreEqual("", bench.Files.Active.Head.Search.Text);
    }

    /// <summary>What comes after ⌘A was not meant, and must not be deleted with the others.</summary>
    [TestMethod]
    public void All_AreThoseThatAreThere()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        bench.Row("Garden.txt").Click();
        bench.App.PressKey(Key.A, KeyModifiers.Control);
        bench.Disk.Write("Letters/New.txt", "x");
        bench.PassUntil(() => bench.Names.Length == 4);
        CollectionAssert.AreEqual((string[])["Contract.pdf", "Garden.txt", "To the school.txt"], bench.View.GetSelected().Select(static entry => entry.Name).ToArray());
    }

    [TestMethod]
    public void APathThatIsWrong_IsSaid()
    {
        using var bench = new FilesBench();
        foreach (var (path, isRight) in ((string, bool)[])[("Code", false), (Path.Join(Files.Sources.PracticeFiles.Root, "nothing"), false), (Path.Join(Files.Sources.PracticeFiles.Root, "Read me.txt"), false), (Path.Join(Files.Sources.PracticeFiles.Root, "Code", "data"), true)])
        {
            Task<string?> answer = null!;
            bench.App.Run(() => answer = bench.Pane.GoToAsync(path));
            bench.PassUntil(() => answer.IsCompleted);
            Assert.AreEqual(isRight, answer.Result is null, path);
        }

        Assert.AreEqual("data", bench.Pane.Current!.Name);
    }

    [TestMethod]
    public void WhileNobodySeesIt_NothingRuns()
    {
        using var bench = new FilesBench();
        bench.Pass(5);
        bench.App.ChangeState(XenoAtom.UI.Hosting.WindowState.Hidden);
        bench.Pass(2);

        // A reading that began before can still be on its way, on a real thread.
        bench.PassUntil(() => bench.Session.Readers.Values.All(static reader => !reader.IsBusy));
        var count = bench.Disk.ReadCount;
        var work = bench.App.CountWork(() => bench.App.Advance(TimeSpan.FromHours(1)));
        Assert.AreEqual(count, bench.Disk.ReadCount);
        Assert.AreEqual(0, work.Frames);
    }
}

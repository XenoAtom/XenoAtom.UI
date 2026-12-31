// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;

namespace Files.Tests;

/// <summary>A name that somebody has written, when the window closes before anything else.</summary>
[TestClass]
public class RenameAtTheEndTests
{
    [TestMethod]
    [DataRow(FilesView.List)]
    [DataRow(FilesView.Tiles)]
    public void WhenTheWindowCloses_TheNameIsKept(FilesView view)
    {
        using var bench = Write(view, "Roses.txt");
        bench.App.Run(bench.App.Window.Close);
        Assert.IsTrue(SpinWait.SpinUntil(() => bench.Disk.Look(bench.Path("Letters/Roses.txt")) is not null, 10_000), "The name is lost.");
        Assert.IsNull(bench.Disk.Look(bench.Path("Letters/Garden.txt")));
    }

    [TestMethod]
    public void WhenTheTilesBecomeAList_TheNameIsKept()
    {
        using var bench = Write(FilesView.Tiles, "Roses.txt");
        bench.Show(FilesView.List);
        bench.PassUntil(() => bench.Names.Contains("Roses.txt"));
    }

    [TestMethod]
    public void ANameThatIsNotAllowed_ChangesNothing()
    {
        using var bench = Write(FilesView.Tiles, "a/b.txt");
        bench.App.Run(bench.App.Window.Close);
        Thread.Sleep(100);
        CollectionAssert.AreEquivalent((string[])["Contract.pdf", "Garden.txt", "To the school.txt"], bench.Disk.GetNames("Letters").ToArray());
    }

    private static FilesBench Write(FilesView view, string name)
    {
        var bench = new FilesBench();
        bench.Open("Letters");
        bench.Show(view);
        bench.App.Run(() => bench.View.SelectWhenThere(["Garden.txt"]));
        bench.WaitForFiles();
        bench.App.Run(() => bench.List.Focus());
        bench.App.PressKey(Key.F2);
        bench.App.Find(Role.TextBox, "Name").Fill(name);
        return bench;
    }
}

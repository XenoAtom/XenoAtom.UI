// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;

namespace Files.Tests;

/// <summary>A folder in the tree has a button that opens it beside the others.</summary>
[TestClass]
public class TreeActionTests
{
    [TestMethod]
    public void AFolderOfTheTree_OpensInANewTab()
    {
        using var bench = new FilesBench();
        bench.ShowTree();
        var before = bench.App.FindAll(Role.Tab).Count;
        var row = bench.App.Find(Role.Tree, "Folders").FindAll(Role.TreeItem)[^1];
        var name = row.Name;
        row.Hover();
        bench.App.Turn();
        bench.App.Find(Role.Button, "Open in a new tab").Click();
        bench.WaitForFiles();
        Assert.HasCount(before + 1, bench.App.FindAll(Role.Tab));
        Assert.AreEqual(name, bench.Pane.Current!.Name);
    }
}

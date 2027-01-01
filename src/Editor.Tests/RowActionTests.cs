// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Sources;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Testing;

namespace Editor.Tests;

/// <summary>The buttons of a row do something with the row below the pointer, and not with the current one.</summary>
[TestClass]
public class RowActionTests
{
    [TestMethod]
    public void ANewFile_GoesIntoThePointedFolder()
    {
        using var bench = new EditorBench();
        bench.Expand("src/", "src/Tideline/");
        Press(bench, "Files", "src", "New file");
        bench.App.WaitUntil(() => bench.App.FindAll(Role.Dialog).Count == 1);
        Assert.AreEqual("New file in src", bench.App.Find(Role.Dialog).Name);
    }

    [TestMethod]
    public void OneFoundFile_IsReplaced_OrTakenOut()
    {
        var disk = new PracticeDisk(TimeProvider.System);
        var root = Path.Join(PracticeDisk.Root, "work");
        foreach (var name in new[] { "a.cs", "b.cs", "c.cs" })
        {
            disk.Write(Path.Join(root, name), "// tide\n");
        }

        using var bench = new EditorBench(disk: disk, folder: root);
        bench.Find("tide");
        bench.App.Run(() => bench.Editor.Find.Ask("tide", replaces: true));
        bench.App.WaitUntil(() => bench.Editor.Find.Search is { IsRunning: false, Files.Count: 3 });
        Press(bench, "What was found", "b.cs", "Take out of the list");
        Assert.AreEqual(2, bench.Get(() => bench.Editor.Find.Search!.Files.Count));
        Press(bench, "What was found", "c.cs", "Replace only here");
        bench.App.WaitUntil(() => bench.Editor.Find.Search!.Files.Count == 1);
        Assert.AreEqual("// tide\n// tide\n// \n", string.Concat(new[] { "a.cs", "b.cs", "c.cs" }.Select(name => disk.TryRead(Path.Join(root, name)))));
    }

    private static void Press(EditorBench bench, string tree, string row, string action)
    {
        var found = bench.App.Find(Role.Tree, tree).FindAll(Role.TreeItem).First(item => item.Name!.StartsWith(row, StringComparison.Ordinal));
        found.Hover();
        bench.App.Turn();
        bench.App.Find(Role.Button, action).Click();
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using Editor.Shell;
using Editor.Sources;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;

namespace Editor.Tests;

/// <summary>What is different in a file, as somebody reads it.</summary>
[TestClass]
public sealed class DifferenceTests
{
    [TestMethod]
    public void EachLine_HasItsNumbers_AndTheTextOfTheFile()
    {
        var difference = Difference.Read("""
            diff --git a/A.cs b/A.cs
            index 1..2 100644
            --- a/A.cs
            +++ b/A.cs
            @@ -1,2 +1,3 @@
             one
            --- two
            +++ 2
            +@@ -1 +1 @@
            @@ -10 +11,2 @@ class A
             ten

            \ No newline at end of file

            """.ReplaceLineEndings("\n"));
        Assert.AreEqual("…\none\n-- two\n++ 2\n@@ -1 +1 @@\n… class A\nten\n", difference.Text);
        CollectionAssert.AreEqual(
            new DifferenceLine[]
            {
                new(DifferenceKind.Head, 1, 1),
                new(DifferenceKind.Same, 1, 1),
                new(DifferenceKind.Removed, 2, 2),
                new(DifferenceKind.Added, 3, 2),
                new(DifferenceKind.Added, 3, 3),
                new(DifferenceKind.Head, 10, 11),
                new(DifferenceKind.Same, 10, 11),
                new(DifferenceKind.Same, 11, 12),
            },
            difference.Lines);
        Assert.AreEqual(4, difference.FindNew(2));
        Assert.AreEqual(7, difference.FindNew(5), "The next one that is there.");
        Assert.IsNull(difference.FindNew(13));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("diff --git a/a.png b/a.png\nBinary files a/a.png and b/a.png differ\n")]
    [DataRow("@@ -x +1 @@\n+a\n")]
    public void WithoutLines_ItIsEmpty(string patch)
    {
        var difference = Difference.Read(patch);
        Assert.AreEqual("", difference.Text);
        Assert.IsEmpty(difference.Lines);
    }

    /// <summary>The document has a line for each one of git, or the numbers would stand at others.</summary>
    [TestMethod]
    public void EndsOfLines_MakeNoOthers()
        => Assert.AreEqual("…\na\nb␍c", Difference.Read("@@ -0,0 +1,2 @@\n+a\r\n+b\rc\r\n").Text);

    [TestMethod]
    public void TheOutline_ShowsThePartsOfTheFile_AndLeadsToThem()
    {
        using var folder = new TempFolder();
        folder.Write("A.cs", "class A\n{\n    int B { get; }\n\n\n\n\n\n\n\n    int C { get; }\n}\n");
        TempFolder.RunGit(folder.Path, "init", "-q");
        TempFolder.RunGit(folder.Path, "add", ".");
        TempFolder.RunGit(folder.Path, "-c", "user.name=Test", "-c", "user.email=test@example.com", "commit", "-q", "-m", "Add");
        folder.Write("A.cs", "class A\n{\n    int B { get; }\n\n\n\n\n\n\n\n    int C { get; }\n    int D { get; }\n}\n");
        using var bench = new EditorBench(disk: new ComputerDisk(null), folder: folder.Path);
        bench.App.Run(() => bench.Editor.Dock.Show(EditorWindow.ChangesKey));
        bench.App.WaitUntil(() => bench.App.FindAll(Role.ListItem, static item => item.Name!.Contains("A.cs", StringComparison.Ordinal)).Count == 1);
        bench.App.Find(Role.ListItem, static item => item.Name!.Contains("A.cs", StringComparison.Ordinal)).Click();
        bench.App.WaitUntil(() => bench.Get(() => bench.Editor.Outline.List.ItemCount) == 4);
        Assert.IsNull(bench.Get(() => bench.Editor.Active));
        var changes = bench.Get(() => bench.Editor.Documents.ActiveChanges!);
        bench.App.Find(Role.ListItem, "D").Click();
        Assert.AreEqual(12, bench.Get(() => changes.Line));

        // Two clicks go to the file.
        bench.App.Find(Role.ListItem, "C").DoubleClick();
        bench.App.WaitUntil(() => bench.Editor.Active is { Text.Name: "A.cs", Editor.Line: 11 });
    }
}

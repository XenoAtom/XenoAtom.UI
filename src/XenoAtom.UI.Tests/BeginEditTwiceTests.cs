// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>An app that opens an editor again takes nothing away from who writes in it.</summary>
[TestClass]
public sealed class BeginEditTwiceTests
{
    [TestMethod]
    public void Grid_KeepsWhatIsWritten()
    {
        var items = GridSample.CreateItems(3);
        var grid = GridSample.Create(items);
        using var app = TestApplication.Show(grid);
        app.Run(() =>
        {
            grid.GoTo(0);
            grid.CurrentColumn = grid.Columns[3];
            Assert.IsTrue(grid.BeginEdit());
        });
        app.Type("7");
        app.Run(() => Assert.IsTrue(grid.BeginEdit()));
        Assert.AreEqual("7", app.Find(Role.NumberBox).Node.Value);
        Assert.AreEqual(5, items[0].Priority);

        // Another cell: the app gets the value first.
        app.Run(() =>
        {
            grid.GoTo(1);
            Assert.IsTrue(grid.BeginEdit());
        });
        Assert.AreEqual(7, items[0].Priority);
        Assert.AreEqual("3", app.Find(Role.NumberBox).Node.Value);

        // One that nobody can take stays, and so does who writes it.
        app.Type("12");
        app.Run(() =>
        {
            grid.GoTo(2);
            Assert.IsFalse(grid.BeginEdit());
            Assert.IsTrue(grid.IsEditing);
        });
        Assert.AreEqual("12", app.Find(Role.NumberBox).Node.Value);
        Assert.AreEqual(3, items[1].Priority);
    }

    [TestMethod]
    public void Tree_KeepsWhatIsWritten()
    {
        var items = new BindableList<string>(["one", "two"]);
        var tree = new TreeView<string, string>(items, static item => item, static _ => (BindableList<string>?)null)
        {
            Rename = new TreeRename<string>(static item => item, (item, name) => items[items.IndexOf(item)] = name) { Validate = static (_, name) => name.Length > 0 ? null : "It needs a name." },
        };
        using var app = TestApplication.Show(tree);
        app.Run(() =>
        {
            tree.GoTo(0);
            Assert.IsTrue(tree.BeginRename());
        });
        app.Type("first");
        app.Run(() => Assert.IsTrue(tree.BeginRename()));
        Assert.AreEqual("first", app.Find(Role.TextBox).Node.Value);
        Assert.AreEqual("one", items[0]);
        app.Find(Role.TextBox).Fill("");
        app.Run(() =>
        {
            tree.GoTo(1);
            Assert.IsFalse(tree.BeginRename());
            Assert.IsTrue(tree.IsRenaming);
        });
    }
}

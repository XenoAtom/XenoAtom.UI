// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>An app adds an item, and the user writes its name at once.</summary>
[TestClass]
public class EditNewItemTests
{
    [TestMethod]
    [DataRow(0)]
    [DataRow(3)]
    [DataRow(5000)]
    public void Grid_EditsAnItem_InTheTurnInWhichItCame(int count)
    {
        var items = new BindableList<string>();
        items.AddRange(Enumerable.Range(0, count).Select(static i => $"Item {i}"));
        var grid = new DataGrid<string, string>(items, static item => item)
        {
            Name = "Grid", Width = 400, Height = 300,
            Columns = { new TextColumn<string>("Name", static item => item) { Write = (item, name) => items[items.IndexOf(item)] = name } },
        };
        using var app = TestApplication.Show(grid);
        app.Run(() =>
        {
            items.Add("New");
            grid.GoTo(count);
            Assert.IsTrue(grid.BeginEdit());
        });
        AssertIsSeen(app, Role.Grid);
        app.Type("Garden");
        app.PressKey(Key.Enter);
        Assert.AreEqual("Garden", items[count]);
        Assert.AreEqual(count, grid.CurrentIndex);

        // The same far from where the list is.
        app.Run(() =>
        {
            items.Insert(0, "First");
            grid.GoTo(0);
            Assert.IsTrue(grid.BeginEdit());
        });
        AssertIsSeen(app, Role.Grid);
        app.Type("Letters");
        app.PressKey(Key.Enter);
        Assert.AreEqual("Letters", items[0]);
        app.Find(Role.Row, "Letters");
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(5000)]
    public void Tree_RenamesAnItem_InTheTurnInWhichItCame(int count)
    {
        var items = new BindableList<string>();
        items.AddRange(Enumerable.Range(0, count).Select(static i => $"Item {i}"));
        var tree = new TreeView<string, string>(items, static item => item, static _ => (BindableList<string>?)null)
        {
            Name = "Tree", Width = 400, Height = 300,
            Rename = new TreeRename<string>(static item => item, (item, name) => items[items.IndexOf(item)] = name),
        };
        using var app = TestApplication.Show(tree);
        app.Run(() =>
        {
            items.Add("New");
            tree.GoTo(count);
            Assert.IsTrue(tree.BeginRename());
        });
        AssertIsSeen(app, Role.Tree);
        app.Type("Garden");
        app.PressKey(Key.Enter);
        Assert.AreEqual("Garden", items[count]);
    }

    private static void AssertIsSeen(TestApplication app, Role list)
    {
        app.FinishMotion();
        var editor = app.Find(Role.TextBox);
        Assert.IsTrue(editor.IsFocused);
        var (inner, outer) = (editor.Bounds, app.Find(list).Bounds);
        Assert.IsTrue(inner.Top >= outer.Top && inner.Bottom <= outer.Bottom, $"{inner} is not in {outer}.");
    }
}

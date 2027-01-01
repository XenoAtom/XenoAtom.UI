// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class ItemSelectionTests
{
    private readonly ItemSelection<string> _selection = new();

    [TestMethod]
    public void New_HasNothing()
    {
        Assert.IsTrue(_selection.IsEmpty);
        Assert.IsFalse(_selection.HasAll);
        Assert.IsFalse(_selection.Contains("a"));
    }

    [TestMethod]
    public void Add_And_Remove_SayWhetherSomethingHasChanged()
    {
        Assert.IsTrue(_selection.Add("a"));
        Assert.IsFalse(_selection.Add("a"));
        Assert.IsTrue(_selection.Contains("a"));
        Assert.IsFalse(_selection.Remove("b"));
        Assert.IsTrue(_selection.Remove("a"));
        Assert.IsTrue(_selection.IsEmpty);
    }

    [TestMethod]
    public void SetAll_HasAlsoWhatNobodyKnowsYet()
    {
        _selection.Add("a");
        _selection.SetAll();
        Assert.IsTrue(_selection.Contains("a"));
        Assert.IsTrue(_selection.Contains("something new"));
        Assert.IsFalse(_selection.IsEmpty);

        Assert.IsTrue(_selection.Remove("b"));
        Assert.IsFalse(_selection.Contains("b"));
        CollectionAssert.AreEqual(new[] { "b" }, _selection.Keys.ToArray());

        _selection.Add(["a", "b"]);
        Assert.IsTrue(_selection.Contains("b"));
        Assert.IsEmpty(_selection.Keys);

        _selection.Set("c");
        Assert.IsFalse(_selection.HasAll);
        Assert.IsFalse(_selection.Contains("a"));
        CollectionAssert.AreEqual(new[] { "c" }, _selection.Keys.ToArray());
    }

    [TestMethod]
    public void Reader_HearsOnlyOfAChange()
    {
        var count = 0;
        var queue = new RunQueue(static () => { });
        using var run = queue.Add(() =>
        {
            _ = _selection.Contains("a");
            count++;
        });
        queue.Flush();
        Assert.AreEqual(1, count);
        _selection.Clear();
        _selection.Remove("b");
        _selection.Add([]);
        queue.Flush();
        Assert.AreEqual(1, count);
        _selection.Set("b");
        queue.Flush();
        Assert.AreEqual(2, count);
        _selection.Set("b");
        queue.Flush();
        Assert.AreEqual(2, count);
    }

    [TestMethod]
    public void Comparer_SaysWhichKeysAreTheSame()
    {
        var selection = new ItemSelection<string>(StringComparer.OrdinalIgnoreCase);
        selection.Add("Melody");
        Assert.IsTrue(selection.Contains("MELODY"));
    }

    [TestMethod]
    public void Null_IsNoKey()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => _selection.Set(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => _selection.Add((IEnumerable<string>)null!));
    }

    [TestMethod]
    public void TheComparer_CountsForTheListToo()
    {
        var items = new BindableList<string> { "Alpha", "Beta", "Gamma" };
        var selection = new ItemSelection<string>(StringComparer.OrdinalIgnoreCase);
        var list = new ListView<string, string>(items, static name => name) { ItemContent = static (item, _) => new TextBlock(() => item.Value), SelectionMode = SelectionMode.Several, Selection = selection };
        using var app = TestApplication.Show(list);
        app.Find(Role.List).GoToItem(1);
        app.Run(() => selection.Add("beta"));
        Assert.AreEqual(1, list.IndexOf("BETA"));

        // The app sorts the list, and writes the same keys in another way.
        app.Run(() => (items[0], items[1]) = ("BETA", "ALPHA"));
        Assert.AreEqual(0, list.CurrentIndex);
        Assert.IsTrue(selection.Contains(items[0]));
    }
}

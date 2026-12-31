// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Which lists can filter, sort and group their items, and what the others say.</summary>
[TestClass]
public sealed class ListAbilityTests
{
    [TestMethod]
    [DataRow("grid")]
    [DataRow("selection")]
    [DataRow("navigation")]
    public void TheseCanDoAll(string kind)
    {
        var (start, isDescending, isGrouped) = (new State<string>(""), new State<bool>(false), new State<bool>(false));
        Func<Func<string, bool>?> filter = () => start.Value is { Length: > 0 } letters ? item => item.StartsWith(letters, StringComparison.Ordinal) : null;
        Func<Comparison<string>?> order = () => isDescending.Value ? static (a, b) => string.CompareOrdinal(b, a) : string.CompareOrdinal;
        Func<Func<string, string>?> group = () => isGrouped.Value ? static item => item[..1] : null;
        var items = new BindableList<string>(["bob", "ada", "adam"]);
        ItemsView<string, string> list = kind switch
        {
            "grid" => new DataGrid<string, string>(items, static item => item) { Columns = { new TextColumn<string>("Name", static item => item) } }.Filter(filter).Order(order).GroupBy(group),
            "selection" => new SelectionList<string, string>(items, static item => item).Filter(filter).Order(order).GroupBy(group),
            _ => new NavigationList<string>(new State<string>("bob"), items).Filter(filter).Order(order).GroupBy(group),
        };
        using var app = TestApplication.Show(list);
        AssertItems("ada adam bob");
        isDescending.Value = true;
        AssertItems("bob adam ada");
        isGrouped.Value = true;
        app.Turn();
        Assert.AreEqual((3, 5), (list.ItemCount, list.RowCount));
        start.Value = "a";
        app.Turn();
        Assert.AreEqual((2, 3), (list.ItemCount, list.RowCount));

        void AssertItems(string expected)
        {
            app.Turn();
            Assert.AreEqual(expected, string.Join(' ', Enumerable.Range(0, list.RowCount).Select(list.GetItem)));
        }
    }

    [TestMethod]
    public void ATree_FiltersAndSortsEachLevel()
    {
        var tree = new TreeView<string, string>(new BindableList<string>(["bob", "ada", "adam"]), static item => item, static _ => (BindableList<string>?)null)
            .Filter(static item => item != "ada").Order(string.CompareOrdinal);
        using var app = TestApplication.Show(tree);
        Assert.AreEqual("adam bob", string.Join(' ', Enumerable.Range(0, tree.RowCount).Select(tree.GetItem)));
    }

    [TestMethod]
    public void AFlow_Filters()
    {
        var flow = new DocumentFlow { Parts = { new TextPart("one"), new CodePart("two"), new TextPart("three") } }.Filter(static part => part is TextPart);
        using var app = TestApplication.Show(flow);
        Assert.AreEqual(2, flow.ItemCount);
    }

    [TestMethod]
    [DataRow("log", true)]
    [DataRow("log", false)]
    [DataRow("flow", true)]
    [DataRow("flow", false)]
    public void ThoseWithAnOrderOfTheirOwn_SaySo(string kind, bool isOrder)
    {
        ItemsView list = kind == "log" ? Set(new LogView(new LogDocument()), isOrder) : Set(new DocumentFlow { Parts = { new TextPart("one") } }, isOrder);
        var error = Assert.Throws<InvalidOperationException>(() => TestApplication.Show(list).Dispose());
        Assert.Contains("cannot sort or group", error.Message);
    }

    private static ItemsView<T, TKey> Set<T, TKey>(ItemsView<T, TKey> list, bool isOrder)
        where TKey : notnull
    {
        if (isOrder)
        {
            list.ItemOrder = static (_, _) => 0;
        }
        else
        {
            list.ItemGroup = static _ => "all";
        }

        return list;
    }
}

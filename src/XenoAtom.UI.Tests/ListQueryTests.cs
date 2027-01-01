// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A list with a filter and an order.</summary>
[TestClass]
public sealed class ListQueryTests
{
    [TestMethod]
    public void AFilterThatReadsAValue_FollowsIt()
    {
        var term = new State<string>("");
        var list = Create("Ada", "Bob", "Adam", "Eve").Filter(() =>
        {
            var wanted = term.Value;
            return item => item.Name.Contains(wanted, StringComparison.OrdinalIgnoreCase);
        });
        using var app = Show(list);
        Assert.AreSequenceEqual(["Ada", "Bob", "Adam", "Eve"], GetNames(app));
        app.Run(() => term.Value = "ada");
        Assert.AreSequenceEqual(["Ada", "Adam"], GetNames(app));
        Assert.AreEqual(2, list.ItemCount);
        app.Run(() => term.Value = "nobody");
        Assert.AreEqual(0, list.ItemCount);
        app.Run(() => term.Value = "");
        Assert.AreEqual(4, list.ItemCount);
    }

    [TestMethod]
    public void AfterASort_TheKeysGoOnFromTheSameItem()
    {
        string? used = null;
        var list = Create("Eve", "Bob", "Ada", "Dan");
        list.OnActivated(e => used = e.Value.Name);
        using var app = Show(list);
        app.Find(Role.ListItem, "Bob").Click();
        app.Run(() => list.ItemOrder = static (a, b) => string.CompareOrdinal(a.Name, b.Name));
        Assert.AreSequenceEqual(["Ada", "Bob", "Dan", "Eve"], GetNames(app));
        Assert.IsTrue(list.Selection.Contains(1));
        Assert.AreEqual(1, list.CurrentIndex);
        app.PressKey(Key.Enter);
        Assert.AreEqual("Bob", used);
        app.PressKey(Key.Down);
        app.PressKey(Key.Enter);
        Assert.AreEqual("Dan", used);
    }

    [TestMethod]
    public void AnItemThatTheFilterTakesOut_LeavesItsNeighborCurrent()
    {
        var items = Items("Ada", "Bob", "Cid", "Dan");
        var list = new ListView<Person, int>(items, static item => item.Number) { ItemContent = static (item, _) => new TextBlock(() => item.Value.Name) }.Filter(static item => item.Name != "gone");
        using var app = Show(list);
        app.Find(Role.ListItem, "Bob").Click();
        app.Run(() => items[1] = items[1] with { Name = "gone" });
        Assert.AreSequenceEqual(["Ada", "Cid", "Dan"], GetNames(app));
        Assert.AreEqual(1, list.CurrentIndex);
        Assert.IsTrue(list.Selection.Contains(1), "It can come back.");
    }

    [TestMethod]
    public void Refresh_LooksAtTheItemsAgain()
    {
        var names = new Dictionary<int, string> { [0] = "Ada", [1] = "Bob" };
        var list = new ListView<int, int>(new BindableList<int>([0, 1]), static item => item) { ItemContent = (item, _) => new TextBlock(() => names[item.Value]), ItemOrder = (a, b) => string.CompareOrdinal(names[a], names[b]) };
        using var app = Show(list);
        app.Run(() => list.GoTo(1));
        names[0] = "Zoe";
        app.Turn();
        Assert.AreEqual(1, list.CurrentIndex);
        app.Run(list.Refresh);
        Assert.AreEqual(0, list.CurrentIndex);
    }

    [TestMethod]
    public void AnItemThatChanges_GoesToItsPlace_WithItsRow()
    {
        var items = Items("Ada", "Bob", "Cid", "Dan");
        var list = new ListView<Person, int>(items, static item => item.Number) { ItemContent = static (item, _) => new TextBlock(() => item.Value.Name), ItemOrder = static (a, b) => string.CompareOrdinal(a.Name, b.Name) };
        using var app = Show(list);
        var row = list.Rows.Find(0);
        app.Run(() => items[0] = items[0] with { Name = "Bruno" });
        Assert.AreSequenceEqual(["Bob", "Bruno", "Cid", "Dan"], GetNames(app));
        Assert.AreSame(row, list.Rows.Find(1));
    }

    private static ListView<Person, int> Create(params string[] names) => new(Items(names), static item => item.Number) { ItemContent = static (item, _) => new TextBlock(() => item.Value.Name) };

    private static BindableList<Person> Items(params string[] names) => new(names.Select(static (name, number) => new Person(number, name)));

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 300, Height = 240, Content = content });

    private static string?[] GetNames(TestApplication app) => [.. app.FindAll(Role.ListItem).Select(static item => item.Name)];

    private sealed record Person(int Number, string Name);
}

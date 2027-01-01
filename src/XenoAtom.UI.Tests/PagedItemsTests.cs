// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A list whose items are loaded when somebody looks at them.</summary>
[TestClass]
public sealed class PagedItemsTests
{
    private const double Height = 28;

    [TestMethod]
    [DataRow(TestThreads.One)]
    [DataRow(TestThreads.Two)]
    public void TheFirstPage_ComesFirst_AndThenWhatCanBeSeen(TestThreads threads)
    {
        var server = PageServer.Create(1000);
        var items = Create(server);
        using var app = Show(CreateList(items), threads);
        app.Turn();
        Assert.IsNull(items.Count);
        Assert.IsTrue(items.IsLoading);
        Assert.IsNotNull(app.Find(Role.ProgressBar));
        Assert.AreSequenceEqual([0], server.Waiting);
        Assert.AreEqual(new PageRequest(0, 10), server.Calls[0].Request);

        server.Get(0).Answer(app);
        Assert.AreEqual(1000, items.Count);
        Assert.AreEqual("n0", GetRows(app)[0]);
        Assert.AreEqual("Loading", GetRows(app)[10]);
        Assert.AreSequenceEqual([10], server.Waiting);
        server.AnswerAll(app);
        Assert.IsFalse(items.IsLoading);
        Assert.DoesNotContain("Loading", GetRows(app));
    }

    [TestMethod]
    public void WhatIsScrolledAway_IsCanceled()
    {
        var server = PageServer.Create(1000);
        var list = CreateList(Create(server));
        using var app = Show(list);
        server.AnswerAll(app);
        Scroll(app, list, 200);
        var calls = server.Calls.Where(static call => call.IsWaiting).ToArray();
        Assert.IsNotEmpty(calls);
        Scroll(app, list, 600);
        Assert.IsTrue(Array.TrueForAll(calls, static call => call.IsCanceled));
        Assert.IsTrue(Array.TrueForAll(server.Waiting, static start => start is >= 580 and < 640), string.Join(", ", server.Waiting));
        server.AnswerAll(app);
        Assert.IsTrue(Array.TrueForAll(GetRows(app), static name => name!.StartsWith('n')));
    }

    [TestMethod]
    public void AtMostThreeRequests_RunAtOnce_AlsoWhenCanceledOnesDoNotEnd()
    {
        var server = PageServer.Create(100_000);
        server.EndsCanceled = false;
        var list = CreateList(Create(server, pageSize: 2));
        using var app = Show(list);
        for (var row = 0; row < 5000; row += 500)
        {
            Scroll(app, list, row);
            Assert.IsLessThanOrEqualTo(3, server.Waiting.Length);
        }

        server.AnswerAll(app);
        Assert.IsTrue(Array.TrueForAll(GetRows(app), static name => name!.StartsWith('n')));
    }

    [TestMethod]
    public void Pages_CanComeInAnyOrder()
    {
        var server = PageServer.Create(1000);
        var list = CreateList(Create(server, pageSize: 5));
        using var app = Show(list);
        server.Get(0).Answer(app);
        Assert.AreSequenceEqual([5, 10], server.Waiting);
        server.Get(10).Answer(app);
        Assert.AreEqual("Loading", GetRows(app)[5]);
        Assert.AreEqual("n10", GetRows(app)[10]);
        server.Get(5).Answer(app);
        Assert.AreEqual("n5", GetRows(app)[5]);
    }

    [TestMethod]
    public void AnotherQuestion_ShowsTheOldItems_UntilTheNewOnesAreThere()
    {
        var server = new PageServer { Names = [.. Enumerable.Range(0, 40).Select(static i => $"a{i}"), .. Enumerable.Range(0, 30).Select(static i => $"b{i}"), "c"] };
        var term = new State<string>("a");
        var items = new PagedItems<string>(() => server.Ask(term.Value)) { PageSize = 10 };
        using var app = Show(CreateList(items));
        server.AnswerAll(app);
        app.Run(() => term.Value = "b");
        app.Turn();
        Assert.AreEqual("a0", GetRows(app)[0]);
        Assert.IsTrue(items.IsLoading);
        var late = server.Get(0);
        server.EndsCanceled = false;
        app.Run(() => term.Value = "c");
        app.Turn();
        Assert.IsTrue(late.IsCanceled);
        late.Answer(app);
        Assert.AreEqual("a0", GetRows(app)[0]);
        server.AnswerAll(app);
        Assert.AreSequenceEqual(["c"], GetRows(app));
        Assert.AreEqual(1, items.Count);
    }

    [TestMethod]
    public void AFailure_IsShown_AndTriedAgainOnlyWhenSomebodySaysSo()
    {
        var server = PageServer.Create(1000);
        var items = Create(server);
        var list = CreateList(items);
        using var app = Show(list);
        app.Turn();
        server.Get(0).Fail(app, "The server is asleep.");
        Assert.AreEqual("The server is asleep.", items.Error?.Message);
        Assert.IsNotNull(app.Find(Role.Text, "The server is asleep."));
        Assert.IsEmpty(server.Waiting);
        app.Find(Role.Button, "Try again").Click();
        app.Turn();
        Assert.IsNull(items.Error);
        server.AnswerAll(app);
        Assert.AreEqual("n0", GetRows(app)[0]);

        Scroll(app, list, 500);
        while (server.Waiting is [var start, ..])
        {
            server.Get(start).Fail(app, "Again.");
        }

        Assert.IsFalse(items.IsLoading);
        Assert.IsTrue(Array.TrueForAll(GetRows(app), static name => name is "Not loaded" or "Could not be loaded" || !name!.StartsWith('n')), string.Join(", ", GetRows(app)));
        Scroll(app, list, 501);
        Assert.IsEmpty(server.Waiting);
        app.Run(items.Retry);
        server.AnswerAll(app);
        Assert.IsTrue(Array.TrueForAll(GetRows(app), static name => name!.StartsWith('n')));
    }

    [TestMethod]
    public void APageOfTheWrongLength_IsAFailure()
    {
        var server = PageServer.Create(1000);
        var items = Create(server);
        using var app = Show(CreateList(items));
        app.Turn();
        server.Get(0).Answer(app, new Page<string>(["a"], 1000));
        Assert.IsInstanceOfType<InvalidOperationException>(items.Error);
    }

    [TestMethod]
    public void Reload_KeepsTheCurrentItem_AndTheSelection()
    {
        var server = PageServer.Create(100);
        var items = Create(server);
        var list = CreateList(items);
        using var app = Show(list);
        server.AnswerAll(app);
        app.Find(Role.ListItem, "n3").Click();
        server.Names = ["x", "y", .. server.Names];
        app.Run(items.Reload);
        app.Turn();
        Assert.AreEqual("n0", GetRows(app)[0]);
        server.AnswerAll(app);
        Assert.AreEqual(102, items.Count);
        Assert.AreEqual(5, list.CurrentIndex);
        Assert.IsTrue(list.TryGetCurrent(out var current) && current == "n3");
        Assert.AreSequenceEqual(["n3"], list.Selection.Keys);
    }

    [TestMethod]
    public void TheCurrentItem_ThatIsNotHere_IsFoundWhenItsPageComes()
    {
        var server = PageServer.Create(200);
        var items = Create(server);
        var list = CreateList(items);
        using var app = Show(list);
        server.AnswerAll(app);
        app.Find(Role.ListItem, "n3").Click();
        server.Names = [.. server.Names.Reverse()];
        app.Run(items.Reload);
        server.AnswerAll(app);
        Assert.AreEqual(-1, list.CurrentIndex);
        Assert.IsFalse(list.TryGetCurrent(out _));
        Scroll(app, list, 190);
        server.AnswerAll(app);
        Assert.AreEqual(196, list.CurrentIndex);
        Assert.IsTrue(list.TryGetCurrent(out var current) && current == "n3");
        Assert.AreSequenceEqual(["n3"], list.Selection.Keys);
    }

    [TestMethod]
    public void AnotherTotal_AddsOrTakesRowsAtTheEnd()
    {
        var server = PageServer.Create(1000);
        var items = Create(server);
        var list = CreateList(items);
        using var app = Show(list);
        server.AnswerAll(app);
        server.Names = [.. server.Names.Take(503)];
        Scroll(app, list, 495);
        server.AnswerAll(app);
        Assert.AreEqual(503, items.Count);
        Assert.AreEqual(503, list.ItemCount);
        Assert.AreEqual("n502", GetRows(app)[^1]);
        server.Names = PageServer.Create(700).Names;
        Scroll(app, list, 300);
        server.AnswerAll(app);
        Assert.AreEqual(700, items.Count);
        Scroll(app, list, 690);
        server.AnswerAll(app);
        Assert.AreEqual("n699", GetRows(app)[^1]);
    }

    [TestMethod]
    public void AListBehindTheEndOfTheNewItems_ShowsTheLastOnes()
    {
        var server = PageServer.Create(1000);
        var items = Create(server);
        var list = CreateList(items);
        using var app = Show(list);
        Scroll(app, list, 0);
        server.AnswerAll(app);
        Scroll(app, list, 900);
        server.AnswerAll(app);
        server.Names = [.. server.Names.Take(45)];
        app.Run(items.Reload);
        server.AnswerAll(app);
        Assert.AreEqual("n44", GetRows(app)[^1]);
        Assert.DoesNotContain("Loading", GetRows(app));
    }

    [TestMethod]
    public void PagesThatNobodyLooksAt_AreForgotten()
    {
        var server = PageServer.Create(10_000);
        var items = new PagedItems<string>(server.Ask()) { PageSize = 10, KeptPages = 5 };
        var list = CreateList(items);
        using var app = Show(list);
        server.AnswerAll(app);
        for (var row = 0; row < 500; row += 10)
        {
            Scroll(app, list, row);
            server.AnswerAll(app);
        }

        var loaded = 0;
        for (var i = items.FindLoaded(0); i < 10_000; i = items.FindLoaded(i + 1))
        {
            loaded++;
        }

        Assert.IsLessThanOrEqualTo(60, loaded);
        var before = server.Calls.Count;
        Scroll(app, list, 0);
        server.AnswerAll(app);
        Assert.IsGreaterThan(before, server.Calls.Count);
        Assert.AreEqual("n0", GetRows(app)[0]);
    }

    [TestMethod]
    public void TheCurrentItem_StaysTheOne_WhenItsPageIsForgotten()
    {
        var server = PageServer.Create(10_000);
        var items = new PagedItems<string>(server.Ask()) { PageSize = 10, KeptPages = 2 };
        var list = CreateList(items);
        using var app = Show(list);
        server.AnswerAll(app);
        app.Find(Role.ListItem, "n3").Click();
        Scroll(app, list, 500);
        server.AnswerAll(app);
        Scroll(app, list, 1000);
        server.AnswerAll(app);
        Assert.IsTrue(list.TryGetCurrent(out var current) && current == "n3", current);
        Assert.AreEqual(3, list.CurrentIndex);
        app.Run(() => list.Focus());
        app.PressKey(Key.Down);
        server.AnswerAll(app);
        Assert.AreEqual(4, list.CurrentIndex);
        Assert.AreSequenceEqual(["n4"], list.Selection.Keys);
    }

    [TestMethod]
    public void End_SelectsTheLastItem_WhenItIsThere()
    {
        var server = PageServer.Create(1000);
        var list = CreateList(Create(server));
        using var app = Show(list);
        server.AnswerAll(app);
        app.Run(() => list.Focus());
        app.PressKey(Key.End);
        app.Turn();
        Assert.AreEqual(999, list.CurrentIndex);
        Assert.IsFalse(list.TryGetCurrent(out _));
        Assert.IsFalse(list.Selection.Contains("n999"));
        server.AnswerAll(app);
        Assert.IsTrue(list.TryGetCurrent(out var current) && current == "n999");
        Assert.AreSequenceEqual(["n999"], list.Selection.Keys);
    }

    [TestMethod]
    public void ARowThatIsNotHere_IsNotSelectedLater_WhenTheUserHasGoneOn()
    {
        var server = PageServer.Create(1000);
        var list = CreateList(Create(server));
        using var app = Show(list);
        server.AnswerAll(app);
        app.Run(() => list.Focus());
        app.PressKey(Key.End);
        app.PressKey(Key.Home);
        server.AnswerAll(app);
        Assert.AreSequenceEqual(["n0"], list.Selection.Keys);
        Scroll(app, list, 990);
        server.AnswerAll(app);
        Assert.AreSequenceEqual(["n0"], list.Selection.Keys);
    }

    [TestMethod]
    public void ARange_AsksForTheKeysOfItemsThatAreNotHere()
    {
        var server = PageServer.Create(1000);
        var list = CreateList(Create(server));
        list.SelectionMode = SelectionMode.Several;
        using var app = Show(list);
        server.AnswerAll(app);
        app.Find(Role.ListItem, "n2").Click();
        app.PressKey(Key.End, KeyModifiers.Shift);
        app.Turn();
        var range = server.Calls.Single(static call => call.Request.Count > 10);
        Assert.AreEqual(new PageRequest(2, 998), range.Request);
        Assert.IsTrue(list.Selection.Contains("n2") && !list.Selection.Contains("n500"));
        range.Answer(app);
        Assert.HasCount(998, list.Selection.Keys);
        Assert.IsTrue(list.Selection.Contains("n500"));
    }

    [TestMethod]
    public void ARange_IsForgotten_WhenSomebodySelectsSomethingElse()
    {
        var server = PageServer.Create(1000);
        server.EndsCanceled = false;
        var list = CreateList(Create(server));
        list.SelectionMode = SelectionMode.Several;
        using var app = Show(list);
        server.AnswerAll(app);
        app.Find(Role.ListItem, "n2").Click();
        app.PressKey(Key.End, KeyModifiers.Shift);
        app.Turn();
        var range = server.Calls.Single(static call => call.Request.Count > 10);
        app.Run(() => list.Selection.Set("n7"));
        range.Answer(app);
        Assert.AreSequenceEqual(["n7"], list.Selection.Keys);
    }

    [TestMethod]
    public void SelectAll_CountsWhatIsNotHere()
    {
        var server = PageServer.Create(1000);
        var list = CreateList(Create(server));
        list.SelectionMode = SelectionMode.Several;
        using var app = Show(list);
        server.AnswerAll(app);
        app.Find(Role.ListItem, "n2").Click();
        app.PressKey(Key.A, KeyModifiers.Control);
        Assert.IsTrue(list.Selection.HasAll);
        Scroll(app, list, 500);
        Assert.IsTrue(app.Inspector.Capture(default).Nodes.Where(static node => node.Role == Role.ListItem).All(static node => (node.States & SemanticStates.Selected) != 0));
    }

    [TestMethod]
    public void RowsOnTheirWay_AreAsHighAsTheOthers_WithAnotherDensity()
    {
        var server = PageServer.Create(1000);
        var list = CreateList(Create(server));
        list.RowHeight = double.NaN;
        using var app = Show(list);
        app.Turn();
        server.Get(0).Answer(app);
        app.Application.Use(Theme.Aubade with { Density = Density.Touch });
        app.Turn();
        app.Turn();
        Scroll(app, list, 0);
        Assert.AreEqual(44, app.Find(Role.ListItem, "n0").Node.Bounds.Height);
        app.Run(() => list.ScrollPart.Offset = new PointF64(0, 440 - 88));
        app.Turn();
        Assert.IsTrue(app.Inspector.Capture(default).Nodes.Where(static node => node.Name == "Loading").All(static node => node.Bounds.Height == 44));
    }

    [TestMethod]
    public void AnEmptyAnswer_ShowsTheContentForNoItems()
    {
        var server = new PageServer();
        var items = Create(server);
        var list = CreateList(items);
        list.EmptyContent = static () => new TextBlock("Nobody");
        using var app = Show(list);
        app.Turn();
        Assert.DoesNotContain("Nobody", GetTexts(app));
        server.AnswerAll(app);
        Assert.AreEqual(0, items.Count);
        Assert.IsFalse(items.IsLoading);
        Assert.Contains("Nobody", GetTexts(app));
    }

    [TestMethod]
    public void AScreenReader_HearsThatARowIsOnItsWay()
    {
        var server = PageServer.Create(1000);
        using var app = Show(CreateList(Create(server)));
        app.Turn();
        server.Get(0).Answer(app);
        var row = app.Inspector.Capture(default).Nodes.First(static node => node.Name == "Loading");
        Assert.AreEqual(new SemanticPosition(10, 1000), row.Position);
        Assert.AreNotEqual(default, row.States & SemanticStates.Busy);
        Assert.AreEqual(1000, app.Find(Role.List).Node.ItemCount);
    }

    [TestMethod]
    public void AFilter_IsRefused()
    {
        var list = CreateList(Create(PageServer.Create(10)));
        list.ItemFilter = static _ => true;
        Assert.ThrowsExactly<InvalidOperationException>(() => Show(list).Dispose());
    }

    [TestMethod]
    public void AListThatIsTakenOut_AsksForNothing_AndGoesOnWhenItIsBack()
    {
        var server = PageServer.Create(1000);
        var items = Create(server);
        var list = CreateList(items);
        using var app = Show(list);
        app.Turn();
        var call = server.Get(0);
        var window = app.Application.Windows[0];
        app.Run(() => window.Content = new TextBlock("Other"));
        app.Turn();
        Assert.IsTrue(call.IsCanceled);
        Assert.IsEmpty(server.Waiting);
        app.Run(() => window.Content = list);
        server.AnswerAll(app);
        Assert.AreEqual("n0", GetRows(app)[0]);
    }

    [TestMethod]
    public void TwoLists_ShowTheSameItems()
    {
        var server = PageServer.Create(1000);
        var items = Create(server);
        var (left, right) = (CreateList(items), CreateList(items));
        using var app = Show(new HStack(left, right));
        server.AnswerAll(app);
        Scroll(app, right, 500);
        server.AnswerAll(app);
        Assert.Contains("n0", GetRows(app));
        Assert.Contains("n505", GetRows(app));
        Assert.DoesNotContain("Loading", GetRows(app));
    }

    [TestMethod]
    public void AListThatWaits_KeepsTheContract() => ControlContract.Verify(static probe => CreateWaiting(s_items.GetValue(Application.Current, static _ => CreateTrees())).OnSelectionChanged(probe.Acted));

    [TestMethod]
    public void AListThatWaits_LooksLikeTimbre() => StateSheet.Capture(static () => CreateWaiting(CreateTrees()), new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("Disabled", static (_, node) => node.As<ListView<string, string>>().Visual.IsEnabled = false),
        ],
    }).Verify();

    // Like in an app, the items stay when hot reload makes the list again.
    private static readonly ConditionalWeakTable<Application, PagedItems<string>> s_items = [];

    private static PagedItems<string> CreateTrees()
        => new(static (request, _) => request.Start switch
        {
            0 => Task.FromResult(new Page<string>(["Ash", "Birch"], 12)),
            2 => new TaskCompletionSource<Page<string>>().Task,
            _ => Task.FromException<Page<string>>(new IOException("The server is asleep.")),
        }) { PageSize = 2 };

    private static ListView<string, string> CreateWaiting(PagedItems<string> items)
        => new(items, static name => name) { ItemContent = static (item, _) => new TextBlock(() => item.Value), Name = "Trees", Width = 170, Height = 176 };

    private static PagedItems<string> Create(PageServer server, int pageSize = 10) => new(server.Ask()) { PageSize = pageSize };

    private static ListView<string, string> CreateList(PagedItems<string> items) => new(items, static s => s) { ItemContent = static (s, _) => new TextBlock(() => s.Value), RowHeight = Height };

    private static TestApplication Show(Visual content, TestThreads threads = TestThreads.One)
        => new(() => new Window("Test") { Width = 300, Height = 240, Content = content }, new TestOptions { Threads = threads });

    private static void Scroll(TestApplication app, ListView<string, string> list, int row)
    {
        app.Run(() => list.ScrollPart.Offset = new PointF64(0, Height * row));
        app.Turn();
    }

    private static string?[] GetRows(TestApplication app) => [.. app.Inspector.Capture(default).Nodes.Where(static node => node.Role == Role.ListItem).Select(static node => node.Name)];

    private static string?[] GetTexts(TestApplication app) => [.. app.Inspector.Capture(default).Nodes.Where(static node => node.Role == Role.Text).Select(static node => node.Name)];
}

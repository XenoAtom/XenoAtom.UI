// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Inspector.Views;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Tests;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>Several apps and recordings in one window.</summary>
[TestClass]
public sealed class TabTests
{
    [TestMethod]
    public void ARecordingOpensBesideTheApp()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        Assert.IsEmpty(GetTabs(bench));
        bench.Select("TextBlock #price");
        var shop = bench.Session;
        OpenRecording(bench);
        CollectionAssert.AreEqual(new[] { "Shop", "Shop, recorded" }, GetTabs(bench));
        Assert.IsTrue(bench.Session.IsRecorded);

        // What somebody has chosen in the first one is still there.
        bench.App.PressKey(Key.Tab, KeyModifiers.Control);
        Assert.AreSame(shop, bench.Session);
        Assert.AreEqual("price", bench.Read(static session => session.Details?.Node.Id));
        Assert.AreEqual(LinkState.Connected, bench.Session.Link);

        // Without the other one the window is as it was.
        bench.App.PressKey(Key.Tab, KeyModifiers.Control);
        bench.App.PressKey(Key.W, KeyModifiers.Control);
        bench.WaitUntil(() => !bench.Inspector.HasTabs);
        Assert.AreSame(shop, bench.Session);
        Assert.IsEmpty(GetTabs(bench));
    }

    [TestMethod]
    public void AFileThatIsNoRecordingOpensNoTab()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "Hello");
            bench.App.PressKey(Key.O, KeyModifiers.Control);
            bench.App.System.Dialogs.Answer(path);
            bench.WaitUntil(() => bench.App.Exists(Role.Dialog, $"{Path.GetFileName(path)} cannot be opened."));
            Assert.IsFalse(bench.Inspector.HasTabs);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void AHiddenTabAsksForNothing()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        bench.Select("TextBlock #price");
        var shop = bench.Session;
        var details = shop.Details;
        bench.App.PressKey(Key.N, KeyModifiers.Control);
        Assert.IsNull(bench.Session.App);
        CollectionAssert.AreEqual(new[] { "Shop", "New tab" }, GetTabs(bench));

        // The app still says that something is different, and nobody looks.
        var change = shop.State!.Change;
        app.Do(static test => test.Find("save").Click());
        bench.WaitUntil(() => shop.State!.Change > change);
        bench.RunFor(TimeSpan.FromMilliseconds(300));
        Assert.AreSame(details, shop.Details);

        bench.App.PressKey(Key.Tab, KeyModifiers.Control);
        Assert.AreSame(shop, bench.Session);
        bench.WaitUntil(() => !ReferenceEquals(details, shop.Details));
    }

    [TestMethod]
    public void ARecordingGoesOnInAHiddenTab()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        var shop = bench.Session;
        bench.App.Run(() => shop.IsRecording = true);
        bench.WaitUntil(() => shop.Frames is not null);
        bench.App.PressKey(Key.N, KeyModifiers.Control);
        var kept = shop.KeptChanges;
        app.Do(static test => test.Find("save").Click());
        bench.WaitUntil(() => shop.KeptChanges > kept);

        // Nobody loses it by a key.
        bench.App.PressKey(Key.Tab, KeyModifiers.Control);
        bench.App.PressKey(Key.W, KeyModifiers.Control);
        bench.App.Find(Role.Button, "Cancel").Click();
        Assert.IsTrue(bench.Inspector.HasTabs);
        Assert.IsTrue(shop.IsRecording);
        bench.App.PressKey(Key.W, KeyModifiers.Control);
        bench.App.Find(Role.Button, "Close the tab").Click();
        bench.WaitUntil(() => !bench.Inspector.HasTabs);
        Assert.AreNotSame(shop, bench.Session);
    }

    [TestMethod]
    public void AnAppIsShownOnce()
    {
        using var shop = new WatchedApp("Shop", Shop.Create);
        using var other = new WatchedApp("Other", Shop.Create);
        using var bench = new InspectorBench(shop, other);
        Inspect(bench, shop);
        Assert.IsFalse(bench.Inspector.HasTabs);
        var first = bench.Session;
        Inspect(bench, other);
        CollectionAssert.AreEqual(new[] { "Shop", "Other" }, GetTabs(bench));
        Assert.AreNotSame(first, bench.Session);
        bench.App.Run(() => bench.Inspector.InspectAsync(shop.Info));
        Assert.AreSame(first, bench.Session);
        Assert.HasCount(2, GetTabs(bench));

        // The end of one app says nothing about the other one.
        other.Dispose();
        bench.WaitUntil(() => bench.Inspector.Tabs.Tabs.Count == 2 && bench.App.Find(Role.Tab, "Other") is not null);
        Assert.AreEqual(LinkState.Connected, bench.Session.Link);
        Assert.IsNull(bench.Session.Problem);
    }

    /// <summary>The commands are made once, with the first tab.</summary>
    [TestMethod]
    public void ACommandIsForTheOpenTab()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var other = new WatchedApp("Other", Shop.Create);
        using var bench = new InspectorBench(app, other);
        Inspect(bench, app);
        var shop = bench.Session;
        bench.App.Run(() => shop.IsRecording = true);
        Inspect(bench, other);
        bench.App.Find(Role.Button, "App and recordings").Click();
        bench.App.Find(Role.MenuItem, "Show all apps").Click();
        Assert.IsNull(bench.Session.App);
        Assert.AreEqual(app.Info, shop.App);
        Assert.IsTrue(shop.IsRecording);
    }

    [TestMethod]
    public void TheListGoesToTheTabThatHasTheApp()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var other = new WatchedApp("Other", Shop.Create);
        using var bench = new InspectorBench(app, other);
        Inspect(bench, app);
        var shop = bench.Session;
        bench.App.PressKey(Key.N, KeyModifiers.Control);
        bench.WaitUntil(() => bench.Session.Apps.Count == 2);
        bench.App.Find(Role.ListItem, "Shop /apps/Shop Process 4711").Click();
        bench.App.Find(Role.Button, "Inspect").Click();
        Assert.AreSame(shop, bench.Session);
        bench.App.PressKey(Key.Tab, KeyModifiers.Control);
        Assert.IsNull(bench.Session.App);
        bench.App.Find(Role.ListItem, "Shop /apps/Shop Process 4711").DoubleClick();
        Assert.AreSame(shop, bench.Session);
    }

    [TestMethod]
    public async Task AnAgentThatCameMeanwhileIsThere()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        var shop = bench.Session;
        bench.WaitUntil(() => shop.State is not null);
        bench.App.PressKey(Key.N, KeyModifiers.Control);
        var before = shop.State!.Agents;
        await using var agent = app.Connect();
        var hello = agent.GetClient<IInspectedApp>().IntroduceAsync(new AgentRequest("Claude"));
        bench.WaitUntil(() => hello.IsCompleted && shop.State!.Agents > before);
        bench.App.PressKey(Key.Tab, KeyModifiers.Control);
        Assert.AreSame(shop, bench.Session);
        bench.WaitUntil(() => shop.Agents.Connected.Any(static entry => entry.Agent.Name == "Claude"));
    }

    [TestMethod]
    [DataRow(1100, true)]
    [DataRow(1100, false)]
    [DataRow(420, true)]
    public void Views(int width, bool isDark)
    {
        using var shop = new WatchedApp("Shop", Shop.Create);
        using var other = new WatchedApp("Warehouse", Shop.Create);
        using var bench = new InspectorBench(new SizeF64(width, 480), isDark ? Theme.Nocturne : Theme.Aubade, shop, other);
        Inspect(bench, shop);
        bench.App.Run(() => _ = Open(bench));
        bench.WaitUntil(() => bench.Session.IsRecorded && !bench.Session.IsShowing);
        Inspect(bench, other);
        if (width > 700)
        {
            bench.Select("TextBlock #price");
        }

        bench.App.Verify($"{width}.{(isDark ? "dark" : "light")}");
    }

    private static Task Open(InspectorBench bench)
    {
        bench.App.PressKey(Key.N, KeyModifiers.Control);
        return bench.Session.OpenAsync(Frames.CreateRecording());
    }

    private static void Inspect(InspectorBench bench, WatchedApp app)
    {
        bench.App.Run(() => _ = bench.Inspector.InspectAsync(app.Info));
        bench.WaitUntil(() => bench.Session is { Link: LinkState.Connected, IsShowing: false, Tree.Roots.Count: > 0 } session && session.App == app.Info);
    }

    private static void OpenRecording(InspectorBench bench)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, RecordingFile.Write(Frames.CreateRecording()));
            bench.App.PressKey(Key.O, KeyModifiers.Control);
            bench.App.System.Dialogs.Answer(path);
            bench.WaitUntil(() => bench.Session is { IsRecorded: true, IsShowing: false, Tree.Roots.Count: > 0 });
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>Gets the tabs that a person sees in the title bar.</summary>
    private static string[] GetTabs(InspectorBench bench) => bench.Inspector.HasTabs ? [.. bench.App.FindAll(Role.Tab).Select(static tab => tab.Name!).Where(static name => !Enum.TryParse<DetailTab>(name, out _))] : [];
}

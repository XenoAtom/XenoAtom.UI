// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>A tab is hidden, closed or left alone by its app while something is on its way, and a recording goes only when somebody has said so.</summary>
[TestClass]
public sealed class TabLifeTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AnAppOfAnotherTabDoesNotTakeThePlaceOfOneThatHasEnded(bool isRecording)
    {
        using var one = new WatchedApp("Shop", Shop.Create);
        using var other = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(one, other);
        Inspect(bench, other);
        Inspect(bench, one);
        var first = bench.Session;
        if (isRecording)
        {
            Record(bench, one);
        }

        one.Dispose();
        bench.WaitUntil(() => first.Link == LinkState.Ended);
        var kept = first.KeptChanges;
        bench.SetApps(other);
        bench.WaitUntil(() => first.Apps.Count == 1);
        bench.RunFor(TimeSpan.FromMilliseconds(200));
        Assert.AreEqual(one.Info, bench.Read(_ => first.App));
        Assert.AreEqual(LinkState.Ended, bench.Read(_ => first.Link));
        Assert.AreEqual(kept, first.KeptChanges);
    }

    /// <summary>The next run of the app has numbers and a clock of its own.</summary>
    [TestMethod]
    public void ARecordingStaysWhenItsAppRunsAgain()
    {
        using var one = new WatchedApp("Shop", Shop.Create);
        using var next = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(one);
        Record(bench, one);
        one.Dispose();
        bench.WaitUntil(() => bench.Session.Link == LinkState.Ended);
        var kept = bench.Session.KeptChanges;
        bench.SetApps(next);
        bench.WaitUntil(() => bench.Session.Apps.Contains(next.Info));
        bench.RunFor(TimeSpan.FromMilliseconds(200));
        Assert.AreEqual(one.Info, bench.Read(static session => session.App));
        Assert.AreEqual(kept, bench.Session.KeptChanges);

        // Somebody can still want the app more than the recording.
        bench.App.PressKey(Key.R, KeyModifiers.Control);
        bench.App.Find(Role.Button, "Cancel").Click();
        Assert.AreEqual(one.Info, bench.Read(static session => session.App));
        bench.App.PressKey(Key.R, KeyModifiers.Control);
        bench.App.FindAll(Role.Button, "Connect again")[^1].Click();
        bench.WaitUntil(() => bench.Session.App == next.Info && bench.Session.Link == LinkState.Connected);
    }

    [TestMethod]
    public void AHiddenTabFindsTheNextRunWhenItIsShown()
    {
        using var one = new WatchedApp("Shop", Shop.Create);
        using var next = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(one);
        var shop = bench.Session;
        bench.App.PressKey(Key.N, KeyModifiers.Control);
        one.Dispose();
        bench.WaitUntil(() => shop.Link == LinkState.Ended);
        bench.SetApps(next);
        bench.WaitUntil(() => shop.Apps.Contains(next.Info));
        bench.RunFor(TimeSpan.FromMilliseconds(200));
        Assert.AreEqual(LinkState.Ended, bench.Read(_ => shop.Link));
        bench.App.PressKey(Key.Tab, KeyModifiers.Control);
        Assert.AreSame(shop, bench.Session);
        bench.WaitUntil(() => shop.App == next.Info && shop.Link == LinkState.Connected);
    }

    /// <summary>What a window has done comes once, when it closes.</summary>
    [TestMethod]
    public void ARecordingHasAWindowThatClosedWhileItsTabWasHidden()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        var shop = bench.Session;
        Record(bench, app);
        var windows = bench.Read(static session => session.FrameWindows.Count);
        app.Do(static test =>
        {
            var window = new Window("Short") { Content = new TextBlock("Short") };
            test.Run(() => test.Application.Show(window));
            test.Turn();
            test.Run(window.Close);
        });
        bench.App.Run(() => shop.IsShown = false);
        bench.WaitUntil(() => shop.FrameWindows.Count > windows);
    }

    [TestMethod]
    public void TheKeysOfTheTabsWorkInTheDetails()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        var shop = bench.Session;
        bench.Select("TextBlock #total");
        bench.App.PressKey(Key.N, KeyModifiers.Control);
        bench.App.PressKey(Key.Tab, KeyModifiers.Control);
        Assert.AreSame(shop, bench.Session);
        bench.App.Find(Role.TextBox, "Text").Focus();
        bench.App.PressKey(Key.Tab, KeyModifiers.Control);
        Assert.AreNotSame(shop, bench.Session);
        bench.App.PressKey(Key.Tab, KeyModifiers.Control);
        bench.App.Find(Role.TextBox, "Text").Focus();
        bench.App.PressKey(Key.W, KeyModifiers.Control);
        bench.WaitUntil(() => !bench.Inspector.HasTabs);
        Assert.IsNull(bench.Session.App);
    }

    /// <summary>Somebody goes on while the dialog of the system is open.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ARecordingOpensWhereSomebodyIsNow(bool isGood)
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        var shop = bench.Session;
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, isGood ? RecordingFile.Write(Frames.CreateRecording()) : [1, 2, 3]);
            bench.App.PressKey(Key.N, KeyModifiers.Control);
            bench.App.PressKey(Key.O, KeyModifiers.Control);
            bench.App.Run(() => bench.Inspector.Current.Tab.RequestClose());
            bench.WaitUntil(() => !bench.Inspector.HasTabs);
            bench.App.System.Dialogs.Answer(path);
            if (isGood)
            {
                bench.WaitUntil(() => bench.Session is { IsRecorded: true, Link: LinkState.Connected });
                Assert.AreEqual(app.Info, shop.App);
            }
            else
            {
                bench.WaitUntil(() => bench.App.Exists(Role.Dialog, $"{Path.GetFileName(path)} cannot be opened."));
                Assert.AreSame(shop, bench.Session);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ADialogDoesNotOpenInAWindowThatHasClosed(bool isMessages)
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        Task shown = null!;

        // The application lives longer than the window.
        bench.App.Run(() => bench.App.Application.Show(new Window("Other")));
        bench.App.Run(() =>
        {
            shown = isMessages ? bench.Inspector.ShowMessagesAsync() : Views.SaveDialog.ShowAsync(bench.Session, bench.Inspector.Window);
            bench.Inspector.Window.Close();
        });
        bench.App.WaitUntil(() => shown.IsCompleted);
        Assert.IsNull(shown.Exception);
    }

    [TestMethod]
    public void TheEndOfTheInspector_EndsAllConnections()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        var bench = new InspectorBench(app);
        Record(bench, app);
        bench.App.PressKey(Key.N, KeyModifiers.Control);
        Assert.IsTrue(bench.Links.All(static link => !link.Closed.IsCancellationRequested));

        // Nobody asks the window here.
        bench.Dispose();
        Assert.IsTrue(bench.IsSourceDisposed);
        Assert.IsNotEmpty(bench.Links);
        Assert.IsTrue(SpinWait.SpinUntil(() => bench.Links.All(static link => link.Closed.IsCancellationRequested), TimeSpan.FromSeconds(15)));
    }

    [TestMethod]
    public void AWindowAsksBeforeARecordingGoes()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        Record(bench, app);
        bench.App.PressKey(Key.N, KeyModifiers.Control);
        bench.App.FindWindow("Inspector").RequestClose();
        bench.App.Find(Role.Button, "Cancel").Click();
        Assert.IsNotNull(bench.Inspector.Window.Application);

        // The way back to the list asks too.
        bench.App.PressKey(Key.Tab, KeyModifiers.Control);
        ShowAllApps();
        bench.App.Find(Role.Button, "Cancel").Click();
        Assert.IsTrue(bench.Read(static session => session.IsRecording));
        ShowAllApps();
        bench.App.Find(Role.Button, "Show all apps").Click();
        Assert.IsNull(bench.Session.App);
        bench.App.FindWindow("Inspector").RequestClose();
        Assert.IsNull(bench.Inspector.Window.Application);

        void ShowAllApps()
        {
            bench.App.Find(Role.Button, "App and recordings").Click();
            bench.App.Find(Role.MenuItem, "Show all apps").Click();
        }
    }

    private static void Record(InspectorBench bench, WatchedApp app)
    {
        var session = bench.Session;
        bench.App.Run(() => session.IsRecording = true);
        app.Do(static test => test.Find("save").Click());
        bench.WaitUntil(() => session.KeptChanges > 0 && session.Frames is { Frames.Count: > 0 });
    }

    private static void Inspect(InspectorBench bench, WatchedApp app)
    {
        bench.App.Run(() => _ = bench.Inspector.InspectAsync(app.Info));
        bench.WaitUntil(() => bench.Session is { Link: LinkState.Connected, IsShowing: false, Tree.Roots.Count: > 0, State: not null } session && session.App == app.Info);
    }
}

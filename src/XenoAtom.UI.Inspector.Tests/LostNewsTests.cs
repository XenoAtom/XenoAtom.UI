// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspector.Model;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>Apps that come and go without a word of the system.</summary>
[TestClass]
public class LostNewsTests
{
    private static readonly TimeSpan s_longTime = TimeSpan.FromSeconds(30);

    [TestMethod]
    public void AnAppOfWhichNobodyTells_ComesToTheListAndGoes()
    {
        using var shop = new WatchedApp("Shop", Shop.Create);
        using var other = new WatchedApp("Warehouse", Shop.Create);
        using var bench = new InspectorBench();

        bench.SetAppsSilently(shop, other);
        bench.WaitUntil(() => bench.Session.Apps.Count == 2);
        bench.SetAppsSilently(other);
        bench.WaitUntil(() => bench.Session.Apps is [{ Name: "Warehouse" }]);
    }

    [TestMethod]
    public void AProgramThatRunsAgainWithoutAWord_IsFollowed()
    {
        using var shop = new WatchedApp("Shop", Shop.Create);
        using var again = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(shop);
        bench.WaitUntil(() => bench.HasRow("TextBlock #price"));
        bench.SetAppsSilently();
        shop.Dispose();
        bench.WaitUntil(() => bench.Session.Link == LinkState.Ended);

        bench.SetAppsSilently(again);
        bench.WaitUntil(() => bench.Session.Link == LinkState.Connected && bench.Session.App?.Instance == again.Info.Instance);
    }

    [TestMethod]
    [DataRow(WindowState.Covered)]
    [DataRow(WindowState.Hidden)]
    public void AWindowThatNobodySees_DoesNotLook(WindowState state)
    {
        using var shop = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench();
        bench.App.ChangeState(state);
        bench.App.Advance(s_longTime);
        bench.RunFor(TimeSpan.FromMilliseconds(100));

        var looks = bench.Looks;
        bench.SetAppsSilently(shop);
        bench.App.Advance(s_longTime);
        bench.RunFor(TimeSpan.FromMilliseconds(100));
        Assert.AreEqual(looks, bench.Looks);

        // It does not wait for the next time: the clock stands still.
        bench.App.ChangeState(WindowState.Active);
        var end = Environment.TickCount64 + 15_000;
        while (bench.Read(static session => session.Apps.Count) == 0)
        {
            Assert.IsLessThan(end, Environment.TickCount64);
            bench.RunFor(TimeSpan.FromMilliseconds(5));
        }
    }

    [TestMethod]
    public void WhoLooksAtAnApp_DoesNotLookForOthers()
    {
        using var shop = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(shop);
        bench.WaitUntil(() => bench.HasRow("TextBlock #price"));
        bench.App.Advance(s_longTime);
        bench.RunFor(TimeSpan.FromMilliseconds(100));

        var looks = bench.Looks;
        bench.App.Advance(s_longTime);
        bench.RunFor(TimeSpan.FromMilliseconds(100));
        Assert.AreEqual(looks, bench.Looks);

        // The palette has the other apps, so it looks once.
        bench.App.PressKey(Key.K, KeyModifiers.Control);
        bench.WaitUntil(() => bench.Looks == looks + 1);
    }
}

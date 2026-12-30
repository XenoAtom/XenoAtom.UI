// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Tests;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>How the window looks. Each picture was looked at before it was accepted.</summary>
[TestClass]
public class ViewTests
{
    [TestMethod]
    [DataRow(1100, true, nameof(DetailTab.Properties))]
    [DataRow(1100, true, nameof(DetailTab.Layout))]
    [DataRow(1100, true, nameof(DetailTab.Why))]
    [DataRow(1100, true, nameof(DetailTab.Picture))]
    [DataRow(1100, false, nameof(DetailTab.Properties))]
    [DataRow(1100, false, nameof(DetailTab.Picture))]
    [DataRow(768, false, nameof(DetailTab.Why))]
    [DataRow(768, true, nameof(DetailTab.Layout))]
    [DataRow(400, true, "Tree")]
    [DataRow(400, true, nameof(DetailTab.Properties))]
    [DataRow(400, false, nameof(DetailTab.Layout))]
    [DataRow(400, false, nameof(DetailTab.Picture))]
    public void Views(int width, bool isDark, string view)
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(new SizeF64(width, 560), isDark ? Theme.Nocturne : Theme.Aubade, app);
        bench.Select("TextBlock #price");
        if (Enum.TryParse<DetailTab>(view, out var tab))
        {
            Open(bench, tab);
        }

        bench.App.Verify($"{width}.{(isDark ? "dark" : "light")}.{view}");
    }

    [TestMethod]
    public void LargeTexts()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(new SizeF64(1200, 560), Theme.Aubade with { TextScale = 1.5 }, app);
        bench.Select("TextBlock #price");
        bench.App.Verify();
    }

    [TestMethod]
    public void AnAppThatHasEnded()
    {
        using var app = new WatchedApp("Shop", Shop.Create, isReadOnly: true);
        using var bench = new InspectorBench(new SizeF64(780, 420), Theme.Nocturne, app);
        bench.Select("TextBlock #price");
        app.Dispose();
        bench.WaitUntil(() => bench.Session.Link == LinkState.Ended);
        bench.App.Verify();
    }

    [TestMethod]
    [DataRow(nameof(DetailTab.Properties))]
    [DataRow(nameof(DetailTab.Layout))]
    public void ARecording(string view)
    {
        using var bench = new InspectorBench(new SizeF64(900, 420), Theme.Aubade);
        bench.App.Run(() => _ = bench.Session.OpenAsync(Frames.CreateRecording()));
        bench.WaitUntil(() => bench.Session.Tree.Roots.Count > 0 && !bench.Session.IsShowing);
        bench.Select("TextBlock #price");
        Open(bench, Enum.Parse<DetailTab>(view));
        bench.App.FinishMotion();
        bench.App.Verify(view);
    }

    [TestMethod]
    public void TheListOfApps()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var other = new WatchedApp("Other", Shop.Create);
        using var bench = new InspectorBench(new SizeF64(760, 320), Theme.Nocturne, app, other);
        bench.App.FindAll(Role.ListItem)[0].Click();
        bench.App.Verify();
    }

    [TestMethod]
    public void NoApp()
    {
        using var bench = new InspectorBench(new SizeF64(760, 320), Theme.Aubade);
        bench.App.Verify();
    }

    private static void Open(InspectorBench bench, DetailTab tab)
    {
        bench.App.PressKey(Key.D1 + (int)tab, KeyModifiers.Control);
        bench.WaitUntil(() => tab switch
        {
            DetailTab.Picture => bench.Session.Picture is not null,
            DetailTab.Why => bench.Session.Explanation.Count > 0,
            _ => true,
        });
    }
}

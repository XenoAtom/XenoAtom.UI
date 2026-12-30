// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SystemApp.Shell;
using SystemApp.Sources;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Tests;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>How the window looks when it is large and the app is a real one: the sample System with its played machine.</summary>
[TestClass]
public class LargeViewTests
{
    private static readonly SizeF64 s_size = new(1500, 900);

    [TestMethod]
    [DataRow(true, nameof(DetailTab.Properties))]
    [DataRow(false, nameof(DetailTab.Layout))]
    [DataRow(true, nameof(DetailTab.Why))]
    [DataRow(false, nameof(DetailTab.Picture))]
    public void ARealApp(bool isDark, string view)
    {
        using var app = new WatchedApp("System", CreateSystem);
        using var bench = new InspectorBench(s_size, isDark ? Theme.Nocturne : Theme.Aubade, app);
        var node = app.Do(static test => test.FindAll(Accessibility.Role.Button, static node => node.Name is { Length: > 0 })[0].Number);
        bench.App.Run(() => _ = bench.Session.RevealAsync($"{node}"));
        bench.WaitForDetails();
        var tab = Enum.Parse<DetailTab>(view);
        bench.App.PressKey(Key.D1 + (int)tab, KeyModifiers.Control);
        bench.WaitUntil(() => tab != DetailTab.Picture || bench.Session.Picture is not null);
        bench.App.Verify($"{(isDark ? "dark" : "light")}.{view}");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheTimeLine(bool isDark)
    {
        using var bench = new InspectorBench(s_size, isDark ? Theme.Nocturne : Theme.Aubade);
        bench.App.Run(() => _ = bench.Session.OpenAsync(Frames.CreateRecording(isLong: true)));
        bench.WaitUntil(() => bench.Session.Tree.Roots.Count > 0);
        bench.App.PressKey(Key.L, KeyModifiers.Control);
        bench.App.Run(() => bench.Inspector.TimeLine.Select(134));
        bench.WaitUntil(() => bench.Session.Causes is not null);
        bench.App.Verify(isDark ? "dark" : "light");
    }

    private static Window CreateSystem()
    {
        Application.Current.Use(Theme.Nocturne);
        return SystemWindow.Create(new PracticeSource(Application.Current.TimeProvider, 34), out _);
    }
}

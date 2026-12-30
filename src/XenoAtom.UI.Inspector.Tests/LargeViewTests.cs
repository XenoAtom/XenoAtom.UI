// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SystemApp.Shell;
using SystemApp.Sources;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Mcp;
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

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    [Timeout(60_000)]
    public async Task TwoAgentsInARealApp(bool isDark)
    {
        using var app = new WatchedApp("System", CreateSystem);
        await using var one = app.Connect();
        await using var two = app.Connect();
        using var bench = new InspectorBench(s_size, isDark ? Theme.Nocturne : Theme.Aubade, app);
        var (claude, codex) = (one.GetClient<IInspectedApp>(), two.GetClient<IInspectedApp>());
        Ask(claude.IntroduceAsync(new AgentRequest("Claude: the services")));
        Ask(codex.IntroduceAsync(new AgentRequest("Codex: the charts")));
        var filter = app.Do(static test => test.Find(Accessibility.Role.SearchBox).Number);
        Ask(claude.ActAsync(new ActRequest($"{filter}", "SetValue", "melody")));
        var row = app.Do(static test => test.FindAll(Accessibility.Role.Row)[4].Number);
        Ask(claude.InputAsync(new InputRequest(InputKind.Click, $"{row}")));
        var chart = app.Do(static test => test.Find(Accessibility.Role.Chart, "Processor").Number);
        Ask(codex.InputAsync(new InputRequest(InputKind.Hover, $"{chart}")));
        bench.App.Run(() => _ = bench.Session.RevealAsync($"{row}"));
        bench.WaitForDetails();
        bench.WaitUntil(() => bench.Session.Agents is { Connected.Count: 2, Work.Count: 3 } agents && agents.Work.All(static work => work.Step.End is not null) && agents.Connected.All(static entry => entry.Steps is [.., { End: not null }]));

        bench.WaitForPicture(app);

        // All is done, so the picture that this asks for is the last one.
        var before = bench.Read(static session => session.Picture);
        bench.App.Find(Accessibility.Role.Switch, "Agents").Click();
        bench.WaitUntil(() => bench.Session.Picture is { } picture && !ReferenceEquals(picture, before));
        bench.App.FinishMotion();
        bench.App.Verify(isDark ? "dark" : "light");

        void Ask<T>(Task<T> task)
        {
            bench.WaitUntil(() => task.IsCompleted);
            _ = task.GetAwaiter().GetResult();
        }
    }

    private static Window CreateSystem()
    {
        Application.Current.Use(Theme.Nocturne);
        return SystemWindow.Create(new PracticeSource(Application.Current.TimeProvider, 34), out _);
    }
}

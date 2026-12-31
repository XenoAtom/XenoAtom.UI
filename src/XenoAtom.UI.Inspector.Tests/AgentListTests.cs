// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.JsonRpc;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Tests;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>Who is connected to the app beside the inspector, what they do, and when.</summary>
[TestClass]
public class AgentListTests
{
    [TestMethod]
    [Timeout(60_000)]
    public async Task ThePictureFollowsAPointer_AndRestsWithIt()
    {
        using var app = new WatchedApp("Shop", Shop.Create) { RunsClock = true };
        await using var agent = app.Connect();
        using var bench = new InspectorBench(new SizeF64(1500, 900), Theme.Nocturne, app);
        var client = agent.GetClient<IInspectedApp>();
        Ask(bench, client.IntroduceAsync(new AgentRequest("Claude")));
        Ask(bench, client.InputAsync(new InputRequest(InputKind.Hover, X: 4, Y: 4)));
        bench.App.Find(Role.Switch, "Agents").Click();
        bench.WaitUntil(() => bench.Session.Picture is not null);

        var pictures = new HashSet<AppPicture>(ReferenceEqualityComparer.Instance);
        for (var i = 0; i < 3; i++)
        {
            Follow(client.InputAsync(new InputRequest(InputKind.Hover, X: 400, Y: 280, Pace: InputPace.Person)));
            Follow(client.InputAsync(new InputRequest(InputKind.Hover, X: 4, Y: 4, Pace: InputPace.Person)));
        }

        // Four in a second are what the inspector shows of an app that nobody follows. The ways take about two seconds.
        Assert.IsGreaterThan(12, pictures.Count);

        // The pointer fades after two seconds, and then nothing is asked. On a busy computer the last answers come later than that.
        AppPicture? last;
        var seconds = 0;
        do
        {
            Assert.IsLessThan(20, seconds++, "The picture is asked again and again.");
            last = bench.Read(static session => session.Picture);
            bench.RunFor(TimeSpan.FromSeconds(1));
        }
        while (!ReferenceEquals(last, bench.Read(static session => session.Picture)));

        void Follow(Task<ActResult> way) => bench.WaitUntil(() =>
        {
            pictures.Add(bench.Session.Picture!);
            return way.IsCompleted;
        });
    }

    [TestMethod]
    [DataRow(1500, true)]
    [DataRow(560, false)]
    [DataRow(400, true)]
    [Timeout(60_000)]
    public async Task TheyAreListed(int width, bool isDark)
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        await using var one = app.Connect();
        await using var two = app.Connect();
        using var bench = new InspectorBench(new SizeF64(width, width > 1000 ? 900 : 560), isDark ? Theme.Nocturne : Theme.Aubade, app);
        var (claude, codex) = (one.GetClient<IInspectedApp>(), two.GetClient<IInspectedApp>());
        Ask(bench, claude.IntroduceAsync(new AgentRequest("Claude: the prices")));
        Ask(bench, codex.IntroduceAsync(new AgentRequest("Codex")));
        Ask(bench, claude.InputAsync(new InputRequest(InputKind.Click, "#save")));
        Ask(bench, codex.ActAsync(new ActRequest("#code", "SetValue", "hunter2")));
        bench.WaitUntil(() => bench.Session.Agents is { Connected.Count: 2, Work.Count: 2 } agents && agents.Work.All(static work => work.Step.End is not null) && agents.Connected.All(static entry => entry.Steps is [{ End: not null }]) && bench.HasRow("TextBlock #price 39"));
        if (width > 1000)
        {
            bench.WaitForPicture(app);
        }
        else
        {
            bench.App.Find(Role.Button, "Who is connected").Click();
        }

        Assert.DoesNotContain("hunter2", bench.Read(static session => string.Join(" ", session.Agents.Work.Select(static work => work.Step))));
        bench.App.FinishMotion();
        bench.App.Verify($"{width}");

        // The node is a way into the tree.
        bench.App.Find(Role.Link, "#save").Click();
        bench.WaitUntil(() => bench.Session.Details?.Node.Id == "save");
        await one.DisposeAsync();
        bench.WaitUntil(() => bench.Session.Agents is { Connected.Count: 1, Work.Count: 2 });
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheTimeLineSaysWhoItWas(bool isDark)
    {
        using var bench = new InspectorBench(new SizeF64(1500, 900), isDark ? Theme.Nocturne : Theme.Aubade);
        bench.App.Run(() => _ = bench.Session.OpenAsync(Frames.CreateRecording(isLong: true)));
        bench.WaitUntil(() => bench.Session.Tree.Roots.Count > 0 && bench.Session.Frames is not null || bench.Session.Link == LinkState.Connected);
        bench.App.PressKey(Key.L, KeyModifiers.Control);
        bench.WaitUntil(() => bench.Session.Frames is { Frames.Count: 240 });
        bench.App.Run(() =>
        {
            var frames = bench.Session.Frames!.Frames;
            bench.Session.Agents.Add(new AgentList(
                [
                    CreateAgent(1, "Claude", "violet", new AgentStep("click", "1", "#save", frames[126].Start, frames[131].End), new AgentStep("drag", "1", "12", frames[150].Start, frames[172].End)),
                    CreateAgent(2, "Codex", "yellow", new AgentStep("press", "1", "#add", frames[133].Start - 200, frames[135].End), new AgentStep("press", "2", "#add", frames[180].Start, frames[190].End)),
                ], 3));
            bench.Inspector.TimeLine.Select(134);
        });
        bench.WaitUntil(() => bench.Session.Causes is not null);
        bench.App.Verify(isDark ? "dark" : "light");
    }

    [TestMethod]
    public void WhatWasDoneStays()
    {
        using var bench = new InspectorBench();
        bench.App.Run(() =>
        {
            var log = new AgentLog();
            log.Add(new AgentList([CreateAgent(1, "Claude", "violet", new AgentStep("click", "1", "#a", 100, 200), new AgentStep("drag", "1", "#b", 300, null)), CreateAgent(3, "Inspector", "")], 3));
            log.Add(new AgentList([CreateAgent(1, "Claude", "violet", new AgentStep("drag", "1", "#b", 300, null)), CreateAgent(2, "Codex", "yellow", new AgentStep("key", "1", null, 250, 260))], 3));
            Assert.AreEqual("click drag key", string.Join(' ', log.Work.Select(static work => work.Step.What).Order()));
            Assert.AreEqual("100 250 300", string.Join(' ', log.Work.Select(static work => work.Step.Start)));
            Assert.AreEqual("Claude Codex", string.Join(' ', log.Workers.Select(static agent => agent.Name)));
            Assert.AreEqual("drag", string.Join(' ', log.Find("1", 270, 1000).Select(static work => work.Step.What)));

            // Nobody tells when it was over, and it must not go on for ever.
            log.Add(new AgentList([CreateAgent(2, "Codex", "yellow")], 3));
            Assert.AreEqual(300, log.Work[^1].Step.End);
            log.End();
            Assert.HasCount(0, log.Connected);
            Assert.HasCount(3, log.Work);
        });
    }

    private static AgentEntry CreateAgent(int number, string name, string color, params AgentStep[] steps) => new(new AgentInfo(number, name, "", color, IsPerson: color.Length == 0), steps);

    private static T Ask<T>(InspectorBench bench, Task<T> task)
    {
        bench.WaitUntil(() => task.IsCompleted);
        return task.GetAwaiter().GetResult();
    }
}

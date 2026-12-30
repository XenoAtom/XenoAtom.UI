// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The code of <c>doc/live-values.md</c>. It compiles, and does what the page says.</summary>
[TestClass]
public sealed class LiveValuesPageTests
{
    [TestMethod]
    public void Page_HasThisCode() => PageCode.Verify("live-values.md");

    [TestMethod]
    public void Machine()
    {
        var memory = new LiveState<double>(0);
        var load = new LiveHistory(TimeSpan.FromMilliseconds(200), 60);

        var machine = new VStack(
            new Meter { Name = "Memory", Maximum = 32, Unit = "GiB", CautionFrom = 24, FaultFrom = 29 }.Value(() => memory.Value),
            new Scope { Name = "Processor", Maximum = 100, Unit = "%", History = load, Height = 96 }) { Spacing = 8 };

        // On any thread, as often as it likes.
        memory.Set(12.4);
        load.Add(37);

        using var app = TestApplication.Show(machine);
        app.Advance(TimeSpan.FromMilliseconds(17));
        Assert.AreEqual("12.4 of 32 GiB", app.Find(Role.Meter, "Memory").Value);
        Assert.AreEqual("37 %", app.Find(Role.Chart, "Processor").Value);

        for (var i = 1; i <= 12; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(200));
            load.Add(37 + (i * 2));
        }

        app.Advance(TimeSpan.FromMilliseconds(17));
        Assert.AreEqual("61 %, rising", app.Find(Role.Chart, "Processor").Value);
    }

    [TestMethod]
    public void Disk()
    {
        var used = new State<double>(210);

        var disk = new VStack(
            new HStack(new TextBlock("Disk").Grow(1), new TextBlock(() => $"{used.Value:0} of 500 GB")),
            new Meter { Name = "Disk", Maximum = 500, Unit = "GB", CautionFrom = 400, FaultFrom = 475 }.Value(() => used.Value)) { Spacing = 4 };

        using var app = TestApplication.Show(disk);
        used.Value = 480;
        app.Turn();
        Assert.AreEqual("480 of 500 GB", app.Find(Role.Meter, "Disk").Value);
    }

    private sealed record Service(string Name, LiveHistory Load);

    [TestMethod]
    public void Services()
    {
        var services = new BindableList<Service>([new("Database", new LiveHistory(TimeSpan.FromSeconds(1), 40)), new("Mail", new LiveHistory(TimeSpan.FromSeconds(1), 40))]);

        var list = new ListView<Service, string>(services, static service => service.Name, static service => new HStack(
            new TextBlock(() => service.Value.Name).Grow(1),
            new Sparkline { Minimum = 0, Maximum = 100, Unit = "%" }.Name(() => service.Value.Name).History(() => service.Value.Load),
            new TextBlock(() => $"{service.Value.Load.Value:0} %") { Width = 48 })) { Name = "Services" };

        using var app = TestApplication.Show(list);
        services[1].Load.Add(64);
        app.Advance(TimeSpan.FromMilliseconds(17));
        Assert.AreEqual("64 %", app.Find(Role.Chart, "Mail").Value);
    }

    [TestMethod]
    public void Microphone()
    {
        var level = new LiveHistory(TimeSpan.FromMilliseconds(100), 60);
        var isPaused = new State<bool>(false);

        var microphone = new Scope { Name = "Microphone", Minimum = -60, Maximum = 0, Unit = "dB", History = level }.IsPaused(isPaused);

        using var app = TestApplication.Show(microphone);
        level.Add(-12.5);
        app.Advance(TimeSpan.FromMilliseconds(17));
        Assert.AreEqual("-12.5 dB", app.Find(Role.Chart, "Microphone").Value);
        isPaused.Value = true;
        app.Turn();
        Assert.AreEqual("Paused", app.Find(Role.Chart, "Microphone").Value);
    }
}

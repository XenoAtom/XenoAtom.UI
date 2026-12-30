// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The code of <c>doc/charts.md</c>. It compiles, and does what the page says.</summary>
[TestClass]
public sealed class ChartsPageTests
{
    [TestMethod]
    public void Page_HasThisCode() => PageCode.Verify("charts.md");

    [TestMethod]
    public void Memory()
    {
        var packages = new ChartData(capacity: 3600);
        var display = new ChartData(capacity: 3600);

        var memory = new LineChart
        {
            Name = "Memory",
            XAxis = new TimeAxis(),
            ValueAxis = { Unit = "MiB" },
            Series = { new LineSeries("packages", packages) { IsFilled = true }, new LineSeries("display", display) },
            Limits = { new ChartLimit("Limit", 28) },
            Height = 240,
        };

        // On any thread, as often as it likes.
        packages.Add(DateTimeOffset.UtcNow, 24.3);
        display.Add(DateTimeOffset.UtcNow, 11.8);

        using var app = TestApplication.Show(memory);
        app.Advance(TimeSpan.FromMilliseconds(17));
        StringAssert.EndsWith(app.Find(Role.Chart, "Memory").Value, ", packages 24.3 MiB, display 11.8 MiB");
    }

    private sealed record Service(string Name, double Code, double Data);

    [TestMethod]
    public void Bars()
    {
        BindableList<Service> services = [new("database", 60, 320), new("web server", 45, 80)];

        var bars = new BarChart<Service>(services, static service => service.Name)
        {
            Name = "Memory of the services",
            ValueAxis = { Unit = "MiB" },
            Series =
            {
                new BarSeries<Service>("code", static service => service.Code),
                new BarSeries<Service>("data", static service => service.Data),
            },
            IsHorizontal = true,
            IsStacked = true,
        };

        using var app = TestApplication.Show(bars);
        Assert.AreEqual("database, code 60 MiB, data 320 MiB", app.Find(Role.Chart, "Memory of the services").Value);
        services.Add(new Service("backup", 12, 900));
        app.Turn();
        Assert.AreEqual("backup, code 12 MiB, data 900 MiB", app.Find(Role.Chart, "Memory of the services").Value);
    }

    [TestMethod]
    public void TwoCharts()
    {
        var (requests, answers, start) = (new ChartData(), new ChartData(), new DateTimeOffset(2026, 12, 30, 8, 0, 0, TimeSpan.Zero));
        for (var i = 0; i < 60; i++)
        {
            requests.Add(start.AddMinutes(i), i);
            answers.Add(start.AddMinutes(i), 100 - i);
        }

        var moment = new State<double?>(null);
        var range = new State<ChartRange?>(null);

        var both = new VStack(
            new LineChart { Name = "Requests", XAxis = new TimeAxis(), Series = { new LineSeries("requests", requests) } }.CurrentX(moment).VisibleRange(range),
            new LineChart { Name = "Answers", XAxis = new TimeAxis(), ValueAxis = { Unit = "ms" }, Series = { new LineSeries("median", answers) } }.CurrentX(moment).VisibleRange(range));

        using var app = TestApplication.Show(both);
        app.Find(Role.Chart, "Requests").Focus();
        app.PressKey(Input.Key.Home);
        app.PressKey(Input.Key.Plus);
        StringAssert.EndsWith(app.Find(Role.Chart, "Requests").Value, ", requests 0");
        StringAssert.EndsWith(app.Find(Role.Chart, "Answers").Value, ", median 100 ms");
        Assert.AreEqual(2, app.FindAll(Role.Button, "Show all").Count);
    }
}

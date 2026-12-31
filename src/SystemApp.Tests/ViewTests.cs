// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Tests;

namespace SystemApp.Tests;

/// <summary>How the app looks. Each picture was looked at before it was accepted.</summary>
[TestClass]
public class ViewTests
{
    [TestMethod]
    [DataRow("Overview", Key.D1)]
    [DataRow("Services", Key.D2)]
    [DataRow("Storage", Key.D3)]
    [DataRow("Log", Key.D4)]
    public void Pages(string name, Key key)
    {
        using var bench = new SystemBench();
        bench.Row("melody.network").Click();
        bench.Pass(40);
        bench.App.PressKey(key, KeyModifiers.Control);
        bench.App.FinishMotion();
        bench.App.Verify(name);
    }

    [TestMethod]
    [DataRow(900, 560)]
    [DataRow(620, 480)]
    [DataRow(420, 320)]
    public void NarrowWindows(int width, int height)
    {
        using var bench = new SystemBench(new SizeF64(width, height), Theme.Aubade);
        bench.Row("melody.audio").Click();
        bench.Pass(20);
        bench.App.Verify($"{width}");
    }

    /// <summary>The field for the search takes the room beside the title and the choice, and no more than it needs.</summary>
    [TestMethod]
    [DataRow(420, false)]
    [DataRow(420, true)]
    [DataRow(620, false)]
    [DataRow(2000, true)]
    public void TheSearchInTheLog_IsNotCut(int width, bool isRightToLeft)
    {
        using var bench = new SystemBench(new SizeF64(width, 480));
        bench.App.Run(() => bench.App.Window.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
        bench.App.PressKey(Key.D4, KeyModifiers.Control);
        bench.App.FinishMotion();
        var (search, choice) = (bench.App.Find(Role.SearchBox, "Find in the log").Bounds, bench.App.Find(Role.RadioGroup, "Show").Bounds);
        Assert.IsGreaterThanOrEqualTo(12, isRightToLeft ? search.Left : width - search.Right);
        Assert.IsGreaterThanOrEqualTo(8, isRightToLeft ? choice.Left - search.Right : search.Left - choice.Right);
        Assert.IsGreaterThanOrEqualTo(80, search.Width);
        Assert.IsLessThanOrEqualTo(170, search.Width);
    }

    [TestMethod]
    [DataRow(420, 3)]
    [DataRow(1200, 1)]
    public void EachDisk_HasItsGauge_InTheWindow(int width, int rows)
    {
        using var bench = new SystemBench(new SizeF64(width, 720));
        bench.App.PressKey(Key.D3, KeyModifiers.Control);
        bench.App.FinishMotion();
        var disks = bench.App.FindAll(Role.Meter, static node => node.Name is "System" or "Studio" or "Archive");
        CollectionAssert.AreEqual(new[] { "42 %", "86 %", "97 %" }, disks.Select(static node => node.Value).ToArray());
        Assert.HasCount(rows, disks.Select(static node => node.Bounds.Top).Distinct().ToArray());
        foreach (var text in bench.App.FindAll(Role.Text, static node => node.Name?.EndsWith("free", StringComparison.Ordinal) == true))
        {
            Assert.IsLessThanOrEqualTo(width - 16, text.Bounds.Right);
        }
    }

    [TestMethod]
    public void LargeTexts()
    {
        using var bench = new SystemBench(theme: Theme.Aubade with { TextScale = 1.5 });
        bench.Pass(20);
        bench.App.Verify();
    }

    [TestMethod]
    public void WithoutAnAnswer_TheLastValuesStay()
    {
        using var bench = new SystemBench();
        bench.Row("melody.network").Click();
        bench.Pass(30);
        bench.Source.IsAway = true;
        bench.Pass(5);
        bench.App.Verify();
    }

    [TestMethod]
    public void TheWindowOfAService_HasItsLog()
    {
        using var bench = new SystemBench();
        bench.Row("melody.printing").DoubleClick();
        bench.Pass(2);
        bench.App.FindWindow("melody.printing").Verify();
    }

    /// <summary>A curve that leaves its scale at the top looks as if the load were steady.</summary>
    [TestMethod]
    [DataRow(12, 25)]
    [DataRow(31, 50)]
    [DataRow(97, 100)]
    public void TheCurveOfTheLoad_HasRoomForTheHighestValue(double highest, double top)
    {
        using var bench = new SystemBench();
        var row = bench.App.FindAll(Role.Row).First(static row => row.Name is not null);
        var entry = bench.Entry(row.Name!.Split(',')[0]);
        bench.App.Run(() => entry.Loads.Fill([4, highest, 5]));
        row.Click();
        bench.App.FinishMotion();
        var scope = bench.App.FindAll<Scope>().First(static scope => scope.Name == "Load");
        var maximum = 0d;
        bench.App.Run(() => maximum = ((Scope)scope.Visual).Maximum);
        Assert.AreEqual(top, maximum);
    }
}

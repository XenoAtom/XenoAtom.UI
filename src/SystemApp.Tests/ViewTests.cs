// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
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
}

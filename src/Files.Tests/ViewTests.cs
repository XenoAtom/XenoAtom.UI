// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Tests;

namespace Files.Tests;

/// <summary>How the app looks. Each picture was looked at before it was accepted.</summary>
[TestClass]
public class ViewTests
{
    [TestMethod]
    public void TheDisk()
    {
        using var bench = new FilesBench();
        bench.App.Verify();
    }

    [TestMethod]
    [DataRow(1500, 800, true)]
    [DataRow(1200, 752, false)]
    [DataRow(900, 560, true)]
    [DataRow(620, 480, true)]
    [DataRow(420, 320, false)]
    public void APicture(int width, int height, bool isDark)
    {
        using var bench = new FilesBench(new SizeF64(width, height), isDark ? Theme.Nocturne : Theme.Aubade);
        bench.Open("Pictures");
        bench.Row("Lake.png").Click();
        bench.PassUntil(() => bench.Files.Preview.Content is not null);
        bench.App.Verify($"{width}");
    }

    [TestMethod]
    public void AText()
    {
        using var bench = new FilesBench();
        bench.Open("Code");
        bench.Row("kettle.cs").Click();
        bench.PassUntil(() => bench.Files.Preview.Content is not null);
        bench.App.Verify();
    }

    [TestMethod]
    [DataRow(Key.B, "Folders")]
    [DataRow(Key.P, "Preview")]
    public void ASideInASmallWindow(Key key, string name)
    {
        using var bench = new FilesBench(new SizeF64(420, 420));
        bench.Row("Read me.txt").Click();
        bench.PassUntil(() => bench.Files.Preview.Content is not null);
        bench.App.PressKey(key, KeyModifiers.Control);
        bench.App.FinishMotion();
        bench.App.Verify(name);
    }

    [TestMethod]
    public void ASearch()
    {
        using var bench = new FilesBench();
        bench.App.Find(Role.SearchBox, "Search").Fill("we");
        bench.PassUntil(() => bench.Session.View is { Filter.Term: "we", IsSearching: false });
        bench.App.Verify();
    }

    [TestMethod]
    public void LargeTexts()
    {
        using var bench = new FilesBench(theme: Theme.Aubade with { TextScale = 1.5 });
        bench.App.Verify();
    }
}

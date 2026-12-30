// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;

namespace Settings.Tests;

/// <summary>What the app costs while somebody uses it, after the first time.</summary>
[TestClass]
[DoNotParallelize]
public class SteadyTests
{
    [TestMethod]
    public void PointerOverThePage_AllocatesNothing()
    {
        using var bench = new ViewBench("look", new SizeF64(900, 400));
        AllocatesNothing(bench, () =>
        {
            for (var y = 20; y < 400; y += 10)
            {
                bench.App.MovePointer(new PointF64(600, y));
                bench.App.MovePointer(new PointF64(100, y));
            }
        });
    }

    [TestMethod]
    public void Scrolling_AllocatesNothing()
    {
        using var bench = new ViewBench("look", new SizeF64(900, 400));
        bench.App.MovePointer(new PointF64(600, 200));
        AllocatesNothing(bench, () =>
        {
            for (var i = 0; i < 8; i++)
            {
                bench.App.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(600, 200), Scroll = new ScrollDelta(0, i < 4 ? 1 : -1) });
                bench.App.FinishMotion();
            }
        });
    }

    [TestMethod]
    public void MovingTheFocusInThePage_AllocatesNothing()
    {
        using var bench = new ViewBench("look", new SizeF64(900, 400));
        bench.App.Run(() => bench.View.Open(bench.Group("look"), bench.Group("look").Find("language")));
        bench.App.FinishMotion();
        AllocatesNothing(bench, () =>
        {
            for (var i = 0; i < 12; i++)
            {
                bench.App.PressKey(Key.Tab, i < 6 ? KeyModifiers.None : KeyModifiers.Shift);
            }
        });
    }

    private static void AllocatesNothing(ViewBench bench, Action act)
    {
        var frames = bench.App.FrameCount;
        for (var i = 0; i < 3; i++)
        {
            act();
            bench.App.FinishMotion();
        }

        Assert.IsGreaterThan(frames + 5, bench.App.FrameCount, "Nothing has moved.");
        Assert.AreEqual(0L, bench.App.Allocations(act));
    }
}

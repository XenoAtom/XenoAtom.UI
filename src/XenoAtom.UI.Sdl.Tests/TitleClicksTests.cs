// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>Two fast clicks on the title of a window, with X11 and Wayland.</summary>
[TestClass]
public sealed class TitleClicksTests
{
    private TitleClicks _clicks;

    [TestMethod]
    public void SecondClick_IsADoubleClick_AndTheThirdBeginsAgain()
    {
        Assert.IsFalse(Click(1000));
        Assert.IsTrue(Click(1200));
        Assert.IsFalse(Click(1300));
        Assert.IsTrue(Click(1400));
    }

    [TestMethod]
    public void SlowOrDistantClick_IsAFirstOne()
    {
        Assert.IsFalse(Click(1000));
        Assert.IsFalse(Click(1501));
        Assert.IsFalse(Click(1600, 25));
        Assert.IsTrue(Click(1700, 29));
    }

    /// <summary>SDL tells a press twice on X11 with some window managers. A window became large when a user only wanted to move it.</summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(200)]
    public void PressThatIsToldTwice_IsOne(int later)
    {
        Assert.IsTrue(Press(1000));
        Assert.IsFalse(Press(1000 + later));
        Assert.IsFalse(_clicks.Release(At(1000.0 + later), At(20)));
        Press(1300);
        Press(1300 + later);
        Assert.IsTrue(_clicks.Release(At(1300.0 + later), At(20)));
    }

    [TestMethod]
    public void PressAtAnEdge_EndsThePair()
    {
        Assert.IsFalse(Click(1000));
        Assert.IsFalse(Click(1100, isOnTitle: false));
        Assert.IsFalse(Click(1200));
    }

    [TestMethod]
    public void SecondPressThatMovesTheWindow_IsNoDoubleClick()
    {
        Assert.IsFalse(Click(1000));
        Press(1200);
        Assert.IsFalse(_clicks.Release(At(1300.0), At(60)));
        Assert.IsFalse(Click(1300));
    }

    [TestMethod]
    public void FirstPressThatMovesTheWindow_IsNoFirstClick()
    {
        Press(1000, 100);
        Assert.IsFalse(_clicks.Release(At(1100.0), At(150)));
        Assert.IsFalse(Click(1300, 100));
        Assert.IsTrue(Click(1400, 100));
    }

    /// <summary>The window goes with the pointer, which so comes back at the same place in it.</summary>
    [TestMethod]
    public void SecondPressThatIsHeld_IsNoDoubleClick()
    {
        Assert.IsFalse(Click(1000));
        Press(1200);
        Assert.IsFalse(_clicks.Release(At(1501.0), At(20)));
        Assert.IsFalse(Click(1600));
        Assert.IsTrue(Click(1700));
    }

    [TestMethod]
    public void WindowThatMoves_EndsThePair()
    {
        Assert.IsFalse(Click(1000));
        Press(1200);
        _clicks.Forget();
        Assert.IsTrue(_clicks.IsHeld);
        Assert.IsFalse(_clicks.Release(At(1250.0), At(20)));
        Assert.IsFalse(Click(1300));
    }

    [TestMethod]
    public void ClicksOfTwoSeats_AreNoDoubleClick()
    {
        Assert.IsFalse(Click(1000, seat: 1));
        Assert.IsFalse(Click(1100, seat: 2));
        Assert.IsTrue(Click(1200, seat: 2));
    }

    /// <summary>The compositor counts milliseconds in 32 bits. Two clicks were a pair when the number had begun again between them.</summary>
    [TestMethod]
    public void ClockOfTheCompositor_GoesOnAfterItsLargestNumber()
    {
        const ulong Millisecond = 1_000_000;
        var clock = new WaylandClock();
        Assert.AreEqual(5000 * Millisecond, clock.GetTime(uint.MaxValue - 999, 5000 * Millisecond));
        Assert.AreEqual(7016 * Millisecond, clock.GetTime(1016, 7100 * Millisecond));

        // Two that were read together, and one that says it comes later than now.
        Assert.AreEqual(7516 * Millisecond, clock.GetTime(1516, 9000 * Millisecond));
        Assert.AreEqual(7616 * Millisecond, clock.GetTime(1616, 9000 * Millisecond));
        Assert.AreEqual(9000 * Millisecond, clock.GetTime(9616, 9000 * Millisecond));
    }

    private static TimeSpan At(double time) => TimeSpan.FromMilliseconds(time);

    private static SDL_Point At(int x) => new() { x = x, y = 10 };

    private bool Press(int time, int x = 20, bool isOnTitle = true, int seat = 0) => _clicks.Press(At((double)time), At(x), isOnTitle, seat);

    private bool Click(int time, int x = 20, bool isOnTitle = true, int seat = 0)
    {
        Press(time, x, isOnTitle, seat);
        return _clicks.Release(At(time + 50.0), At(x));
    }
}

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
        Assert.IsFalse(_clicks.Release(At(20)));
        Press(1300);
        Press(1300 + later);
        Assert.IsTrue(_clicks.Release(At(20)));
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
        Assert.IsFalse(_clicks.Release(At(60)));
        Assert.IsFalse(Click(1300));
    }

    [TestMethod]
    public void FirstPressThatMovesTheWindow_IsNoFirstClick()
    {
        Press(1000, 100);
        Assert.IsFalse(_clicks.Release(At(150)));
        Assert.IsFalse(Click(1300, 100));
        Assert.IsTrue(Click(1400, 100));
    }

    private static SDL_Point At(int x) => new() { x = x, y = 10 };

    private bool Press(int time, int x = 20, bool isOnTitle = true) => _clicks.Press(TimeSpan.FromMilliseconds(time), At(x), isOnTitle);

    private bool Click(int time, int x = 20, bool isOnTitle = true)
    {
        Press(time, x, isOnTitle);
        return _clicks.Release(At(x));
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Tests;

/// <summary>Where a popup is that lies over its anchor.</summary>
[TestClass]
public sealed class PopupOverTests
{
    private const PopupChanges All = PopupChanges.Flip | PopupChanges.Slide | PopupChanges.Shrink;
    private static readonly RectF64 s_room = new(0, 0, 400, 300);

    [TestMethod]
    [DataRow(100, 40, 60, 100, DisplayName = "The line is where the anchor is")]
    [DataRow(30, 40, 0, 90, DisplayName = "The upper edge cuts it")]
    [DataRow(260, 40, 220, 80, DisplayName = "The lower edge cuts it")]
    [DataRow(4, 80, 0, 50, DisplayName = "Too little is left at the upper edge, so it moves")]
    [DataRow(290, 0, 250, 50, DisplayName = "Too little is left at the lower edge, so it moves")]
    [DataRow(-50, 40, 0, 50, DisplayName = "The anchor is above the room")]
    [DataRow(500, 40, 250, 50, DisplayName = "The anchor is below the room")]
    public void Over_KeepsTheLine(double anchor, double line, double top, double height)
        => Assert.AreEqual(RectF64.FromSize(20, top, 80, height), Create(20, anchor, line, All).Find(new SizeF64(80, 100), s_room));

    [TestMethod]
    [DataRow(PopupChanges.None, 380, 220, 80, 100)]
    [DataRow(PopupChanges.Flip, 380, 220, 80, 100)]
    [DataRow(PopupChanges.Slide, 320, 200, 80, 100)]
    [DataRow(PopupChanges.Shrink, 380, 220, 20, 80)]
    [DataRow(All, 320, 220, 80, 80)]
    public void Over_DoesOnlyWhatItMay(PopupChanges changes, double x, double y, double width, double height)
        => Assert.AreEqual(RectF64.FromSize(x, y, width, height), Create(380, 260, 40, changes).Find(new SizeF64(80, 100), s_room));

    [TestMethod]
    public void Over_BeyondTheLeftEdge_IsCut()
        => Assert.AreEqual(RectF64.FromSize(0, 60, 60, 100), Create(-20, 100, 40, PopupChanges.Shrink).Find(new SizeF64(80, 100), s_room));

    [TestMethod]
    public void Over_LargerThanTheRoom_FillsIt()
        => Assert.AreEqual(s_room, Create(20, 100, 400, All).Find(new SizeF64(900, 900), s_room));

    [TestMethod]
    public void Over_WithoutAnEdge_StaysWhereItWants()
    {
        // The compositor of Wayland does not say where the edges are.
        var room = new RectF64(double.NegativeInfinity, double.NegativeInfinity, double.PositiveInfinity, double.PositiveInfinity);
        Assert.AreEqual(RectF64.FromSize(20, -60, 80, 100), Create(20, -20, 40, All).Find(new SizeF64(80, 100), room));
    }

    [TestMethod]
    public void Over_FromRightToLeft_StartsAtTheRight()
        => Assert.AreEqual(RectF64.FromSize(40, 60, 80, 100), (Create(20, 100, 40, All) with { IsRightToLeft = true }).Find(new SizeF64(80, 100), s_room));

    private static PopupPlacement Create(double left, double top, double line, PopupChanges changes)
        => new(RectF64.FromSize(left, top, 100, 20), PopupSide.Over, changes) { Line = line, SmallestHeight = 50 };
}

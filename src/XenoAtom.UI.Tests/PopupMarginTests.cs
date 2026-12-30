// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The space between a popup and the edges of the window.</summary>
[TestClass]
public sealed class PopupMarginTests
{
    private const PopupChanges All = PopupChanges.Flip | PopupChanges.Slide | PopupChanges.Shrink;
    private const double Margin = 8;
    private static readonly RectF64 s_room = new(0, 0, 400, 300);

    [TestMethod]
    [DataRow(100, 100, 100, DisplayName = "There is room")]
    [DataRow(0, 100, 0, DisplayName = "The owner is at the edge")]
    [DataRow(3, 100, 3, DisplayName = "The owner is nearer to the edge than the margin")]
    [DataRow(292, 100, 292, DisplayName = "It ends at the margin")]
    [DataRow(300, 100, 292, DisplayName = "The margin moves it")]
    [DataRow(387, 100, 297, DisplayName = "The owner is nearer to the right edge than the margin")]
    [DataRow(390, 100, 300, DisplayName = "The owner is at the right edge")]
    [DataRow(-30, 100, 8, DisplayName = "The left edge moves it")]
    [DataRow(50, 390, 5, DisplayName = "The room is too small for the margin, and it stays whole")]
    [DataRow(50, 400, 0, DisplayName = "There is no room for a margin")]
    public void Below_KeepsTheMargin(double anchor, double width, double x)
    {
        var place = Find(RectF64.FromSize(anchor, 20, 10, 20), PopupSide.Bottom, new SizeF64(width, 50));
        Assert.AreEqual(RectF64.FromSize(x, 40, width, 50), place);
    }

    [TestMethod]
    [DataRow(200, 72, 220, 72, DisplayName = "It ends at the margin")]
    [DataRow(200, 73, 127, 73, DisplayName = "It fits on the other side")]
    [DataRow(200, 250, 8, 192, DisplayName = "It fits on no side")]
    [DataRow(100, 250, 120, 172, DisplayName = "The side below is larger")]
    public void Below_LeavesTheMarginWhenItGetsSmaller(double anchor, double height, double y, double found)
        => Assert.AreEqual(RectF64.FromSize(100, y, 50, found), Find(RectF64.FromSize(100, anchor, 10, 20), PopupSide.Bottom, new SizeF64(50, height)));

    [TestMethod]
    [DataRow(100, 172, DisplayName = "It can be smaller")]
    [DataRow(175, 175, DisplayName = "The margin gets smaller first")]
    [DataRow(250, 180, DisplayName = "It cannot be small enough, and gets all the room")]
    public void Content_IsMoreThanTheMargin(double smallest, double height)
        => Assert.AreEqual(RectF64.FromSize(100, 120, 50, height), Find(RectF64.FromSize(100, 100, 10, 20), PopupSide.Bottom, new SizeF64(50, 280), new SizeF64(0, smallest)));

    [TestMethod]
    public void WiderThanTheRoom_LeavesTheMargin()
    {
        var anchor = RectF64.FromSize(100, 20, 10, 20);
        Assert.AreEqual(RectF64.FromSize(8, 40, 384, 50), Find(anchor, PopupSide.Bottom, new SizeF64(500, 50)));
        Assert.AreEqual(RectF64.FromSize(3, 40, 394, 50), Find(anchor, PopupSide.Bottom, new SizeF64(500, 50), new SizeF64(394, 0)));
        Assert.AreEqual(RectF64.FromSize(0, 40, 400, 50), Find(anchor, PopupSide.Bottom, new SizeF64(500, 50), new SizeF64(450, 0)));
    }

    [TestMethod]
    [DataRow(0, 0, DisplayName = "At the edge")]
    [DataRow(2, 2, DisplayName = "Near the edge")]
    [DataRow(9, 8, DisplayName = "Its space goes into the margin")]
    [DataRow(20, 16, DisplayName = "There is room")]
    public void SpaceAroundTheOwner_MovesNothingBeyondTheOwner(double left, double x)
    {
        // A popup begins a little before its owner. When the edge takes that, it begins with the owner.
        var owner = RectF64.FromSize(left, 20, 30, 20);
        var place = new PopupPlacement(owner.Inflate(new InsetsF64(4)), PopupSide.Bottom, All).Find(new SizeF64(100, 50), s_room, owner, Margin, default);
        Assert.AreEqual(RectF64.FromSize(x, 44, 100, 50), place);
    }

    [TestMethod]
    [DataRow(30, 40, 8, 82, DisplayName = "The upper edge cuts it")]
    [DataRow(3, 10, 3, 90, DisplayName = "The anchor is nearer to the edge than the margin")]
    [DataRow(260, 40, 220, 72, DisplayName = "The lower edge cuts it")]
    [DataRow(278, 60, 218, 80, DisplayName = "The lower end of the anchor stays seen")]
    [DataRow(290, 0, 242, 50, DisplayName = "Too little is left at the lower edge, so it moves")]
    [DataRow(-50, 40, 8, 50, DisplayName = "The anchor is above the room")]
    [DataRow(100, 40, 60, 100, DisplayName = "There is room")]
    [DataRow(48, 40, 8, 100, DisplayName = "There is just enough room")]
    public void Over_KeepsItsLine(double anchor, double line, double y, double height)
    {
        var area = RectF64.FromSize(20, anchor, 100, 20);
        var place = (new PopupPlacement(area, PopupSide.Over, All) { Line = line, SmallestHeight = 50 }).Find(new SizeF64(80, 100), s_room, area, Margin, default);
        Assert.AreEqual(RectF64.FromSize(20, y, 80, height), place);
    }

    [TestMethod]
    [DataRow(9, 0)]
    [DataRow(12, 3)]
    [DataRow(30, 21)]
    public void Over_KeepsItsTextOverTheOneOfTheOwner(double left, double x)
    {
        var owner = RectF64.FromSize(left, 100, 100, 20);
        var place = new PopupPlacement(owner.Inflate(new InsetsF64(9, 0)), PopupSide.Over, All).Find(new SizeF64(118, 60), s_room, owner, Margin, default);
        Assert.AreEqual(RectF64.FromSize(x, 100, 118, 60), place);
    }

    [TestMethod]
    public void Popup_NeverMovesByMoreThanItsOwner()
    {
        // Pixel by pixel through the whole room and beyond its edges, in both directions, for each side and for popups that fit, just fit and do not fit.
        const PopupChanges changes = PopupChanges.Slide | PopupChanges.Shrink;
        SizeF64[] sizes = [new(60, 40), new(300, 250), new(388, 288), new(395, 295), new(600, 500)];
        SizeF64[] smallestSizes = [default, new(120, 90), new(396, 296)];
        for (var side = PopupSide.Bottom; side <= PopupSide.Over; side++)
        {
            foreach (var isRightToLeft in (bool[])[false, true])
            {
                foreach (var size in sizes)
                {
                    foreach (var smallest in smallestSizes)
                    {
                        Move(new SizeF64(1, 0), new PointF64(-60, 130));
                        Move(new SizeF64(0, 1), new PointF64(170, -60));

                        void Move(SizeF64 way, PointF64 from)
                        {
                            RectF64? last = null;
                            for (var i = 0; i < 520; i++)
                            {
                                var owner = RectF64.FromSize(from.X + (way.Width * i), from.Y + (way.Height * i), 40, 20);
                                var placement = new PopupPlacement(owner.Inflate(new InsetsF64(4)), side, changes) { IsRightToLeft = isRightToLeft, Line = 30, SmallestHeight = 40 };
                                var place = placement.Find(size, s_room, owner, Margin, smallest);
                                if (last is { } before)
                                {
                                    var most = new[] { place.Left - before.Left, place.Top - before.Top, place.Right - before.Right, place.Bottom - before.Bottom }.Max(Math.Abs);
                                    Assert.IsLessThanOrEqualTo(1 + 1e-9, most, $"{side}, {size}, at least {smallest}, right to left {isRightToLeft}: the owner is at {owner}, the popup goes from {before} to {place}");
                                }

                                last = place;
                            }
                        }
                    }
                }
            }
        }
    }

    /// <summary>The window gets smaller, or the owner goes along a popup that only gets shorter: the margin comes little by little.</summary>
    [TestMethod]
    [DataRow(PopupChanges.Slide | PopupChanges.Shrink)]
    [DataRow(PopupChanges.Shrink)]
    public void Popup_ThatFitsNoMore_DoesNotJump(PopupChanges changes)
    {
        for (var side = PopupSide.Bottom; side <= PopupSide.Top; side++)
        {
            RectF64? last = null;
            for (var width = 500; width > 100; width--)
            {
                var (room, owner) = (new RectF64(0, 0, width, 300), RectF64.FromSize(20, 130, 40, 20));
                var place = new PopupPlacement(owner, side, changes).Find(new SizeF64(400, 50), room, owner, Margin, default);
                if (last is { } before)
                {
                    var (left, right) = (Math.Abs(place.Left - before.Left), Math.Abs(room.Right - place.Right - (room.Right + 1 - before.Right)));
                    Assert.IsLessThanOrEqualTo(1 + 1e-9, Math.Max(left, right), $"{side}, the room is {width} wide: from {before} to {place}");
                }

                last = place;
            }

            // At the end it has all of the margin.
            Assert.AreEqual(Margin, 101 - last!.Value.Right);
        }
    }

    [TestMethod]
    [DataRow(202, 0, 202, 90, DisplayName = "The margin and the content have room")]
    [DataRow(205, 0, 205, 90, DisplayName = "The margin gets smaller")]
    [DataRow(210, 0, 210, 90, DisplayName = "There is only room for the content")]
    [DataRow(40, 40, 0, 90, DisplayName = "At the upper edge too")]
    public void Over_ContentIsMoreThanTheMargin(double anchor, double line, double y, double height)
    {
        var area = RectF64.FromSize(20, anchor, 100, 20);
        var place = (new PopupPlacement(area, PopupSide.Over, All) { Line = line, SmallestHeight = 50 }).Find(new SizeF64(80, 90), s_room, area, Margin, new SizeF64(0, 90));
        Assert.AreEqual(RectF64.FromSize(20, y, 80, height), place);
    }

    /// <summary>What cannot get smaller says so with its natural size, and not with a smallest one.</summary>
    [TestMethod]
    public void AContentThatCannotShrink_StaysWhole()
    {
        var content = new Probe(100, 176);
        var anchor = new Probe(30, 20);
        using var app = Show(300, 300, new VStack(new Probe(10, 100), anchor) { Padding = new InsetsF64(40, 0, 0, 0) }, PlatformFeatures.None);
        new Layer { Content = content, Anchor = anchor }.Open(anchor);
        app.Turn();
        Assert.AreEqual((120d, 176d), (content.GetPositionInWindow().Y, content.Size.Height));
    }

    /// <summary>It would stand with 5 units at each side, and in a window of its own it needs no margin.</summary>
    [TestMethod]
    [DataRow(390, true)]
    [DataRow(384, false)]
    public void APopupWithoutRoomForTheMarginAtItsSides_GetsAWindow(double width, bool hasWindow)
    {
        var content = new Probe(width, 40);
        var anchor = new Probe(30, 20);
        using var app = Show(400, 300, new VStack(new Probe(10, 100), anchor) { Padding = new InsetsF64(30, 0, 0, 0) }, PlatformFeatures.Popups);
        var layer = new Layer { Content = content, Anchor = anchor };
        layer.Open(anchor);
        app.Turn();
        Assert.AreEqual(hasWindow, layer.HasWindow);
    }

    [TestMethod]
    public void RightToLeft_IsTheSameInAMirror()
    {
        var random = new Random(15);
        for (var i = 0; i < 2000; i++)
        {
            var owner = RectF64.FromSize(random.Next(-20, 410), random.Next(-20, 310), random.Next(1, 90), random.Next(1, 40));
            var (size, smallest) = (new SizeF64(random.Next(1, 500), random.Next(1, 400)), new SizeF64(random.Next(0, 200), random.Next(0, 200)));
            var placement = new PopupPlacement(owner.Inflate(new InsetsF64(random.Next(0, 5))), (PopupSide)random.Next(0, 5), All) { Line = random.Next(0, 60), SmallestHeight = 40 };
            var place = placement.Find(size, s_room, owner, Margin, smallest);
            var mirrored = (placement with { IsRightToLeft = true, Anchor = Mirror(placement.Anchor) }).Find(size, s_room, Mirror(owner), Margin, smallest);
            Assert.AreEqual(Mirror(place), mirrored, $"{placement} {size}");

            // Without a margin it is what a window system gets.
            Assert.AreEqual(placement.Find(size, s_room), placement.Find(size, s_room, owner, 0, smallest));
        }

        static RectF64 Mirror(RectF64 rect) => new(400 - rect.Right, rect.Top, 400 - rect.Left, rect.Bottom);
    }

    [TestMethod]
    public void Popup_NearTheRightEdge_KeepsTheMargin()
    {
        var content = new Probe(100, 40);
        var anchor = new Probe(30, 20) { HorizontalAlignment = HorizontalAlignment.End, Margin = new InsetsF64(0, 0, 20, 0) };
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 200, Content = new VStack(anchor) { HorizontalAlignment = HorizontalAlignment.Stretch } });
        new Layer { Content = content, Anchor = anchor }.Open(anchor);
        app.Turn();
        Assert.AreEqual(new PointF64(300 - 100 - Layer.EdgeMargin, 20), content.GetPositionInWindow());
    }

    [TestMethod]
    public void Popup_AtTheLeftEdge_StaysAtItsOwner()
    {
        var content = new Probe(100, 40);
        var anchor = new Probe(30, 20);
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 200, Content = new VStack(anchor) });
        new Layer { Content = content, Anchor = anchor, AnchorMargin = new InsetsF64(4) }.Open(anchor);
        app.Turn();
        Assert.AreEqual(new PointF64(0, 24), content.GetPositionInWindow());
    }

    [TestMethod]
    public void LongText_WrapsBeforeTheMargin()
    {
        var content = new TextBlock(string.Join(' ', Enumerable.Repeat("word", 60))) { Wrapping = TextWrapping.Wrap };
        var anchor = new Probe(30, 20);
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 400, Content = new VStack(new Probe(10, 30), anchor) { Padding = new InsetsF64(40, 0, 0, 0) } }, new TestOptions { Features = new TestOptions().Features & ~PlatformFeatures.Popups });
        new Layer { Content = content, Anchor = anchor }.Open(anchor);
        app.Turn();
        var (left, right) = (content.GetPositionInWindow().X, content.GetPositionInWindow().X + content.Size.Width);
        Assert.IsTrue(left >= Layer.EdgeMargin && right <= 300 - Layer.EdgeMargin, $"{left} to {right}");
        Assert.IsGreaterThan(200, right - left);
    }

    private static TestApplication Show(double width, double height, Visual content, PlatformFeatures popups)
        => new(() => new Window("Test") { Width = width, Height = height, Content = content }, new TestOptions { Features = (new TestOptions().Features & ~PlatformFeatures.Popups) | popups });

    private static RectF64 Find(RectF64 anchor, PopupSide side, SizeF64 size, SizeF64 smallest = default)
        => new PopupPlacement(anchor, side, All).Find(size, s_room, anchor, Margin, smallest);
}

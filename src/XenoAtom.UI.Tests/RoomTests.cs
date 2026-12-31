// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What stands below something that opens or closes glides to its new place, and nothing runs over anything else on the way.</summary>
[TestClass]
public sealed class RoomTests
{
    private const double Content = 60;

    private static readonly TimeSpan s_frame = TimeSpan.FromSeconds(1) / 60;

    private readonly Probe _below = new(100, 20);
    private readonly Probe _content = new(100, Content);

    [TestMethod]
    public void WhatStandsBelow_GlidesDown_AndBackFaster()
    {
        var item = new Collapsible("Title", _content);
        using var app = Show(new VStack(item, _below));
        var (closed, title) = (GetTop(_below), item.Size.Height);
        app.Run(() => item.IsExpanded = true);
        var open = _below.GetPositionInWindow().Y;
        Assert.IsGreaterThan(closed + Content, open, "The layout is the new one at once.");
        Assert.AreEqual(closed + ((open - closed) / 4), GetTop(_below), 1, "The first frame shows a quarter of the way.");
        var opening = Follow(app, () => GetTop(_below), closed, open);
        Assert.AreEqual(open, GetTop(_below), .01);
        app.Run(() => item.IsExpanded = false);
        Assert.AreEqual(open - ((open - closed) / 4), GetTop(_below), 1);
        var closing = Follow(app, () => GetTop(_below), open, closed);
        Assert.IsLessThan(opening, closing);
        Assert.IsLessThanOrEqualTo(TimeSpan.FromMilliseconds(250), opening);
        Assert.AreEqual(title, item.Size.Height);
    }

    [TestMethod]
    public void OneThatTurnsOnTheWay_GoesOnFromWhatIsSeen()
    {
        var item = new Collapsible("Title", _content);
        using var app = Show(new VStack(item, _below));
        var closed = GetTop(_below);
        app.Run(() => item.IsExpanded = true);
        app.Advance(TimeSpan.FromMilliseconds(60));
        var before = GetTop(_below);
        Assert.IsTrue(before > closed + 5 && before < _below.GetPositionInWindow().Y - 5, $"{before}");
        app.Run(() => item.IsExpanded = false);
        Assert.AreEqual(before, GetTop(_below), 3, "It goes on from there with its speed.");
        app.Advance(s_frame);
        Assert.AreEqual(before, GetTop(_below), 15, "It does not jump.");
        app.Run(() => item.IsExpanded = true);
        app.FinishMotion();
        Assert.AreEqual(_below.GetPositionInWindow().Y, GetTop(_below));
    }

    /// <summary>A key and a click find each thing where it is, and not where it was.</summary>
    [TestMethod]
    public void WhatHasOpened_TakesTheKeyboardAtOnce()
    {
        var button = new Button("Go");
        var item = new Collapsible("Title", button);
        using var app = Show(new VStack(item, _below));
        app.Run(() => item.HeaderPart.Focus());
        app.PressKey(Key.Space);
        app.PressKey(Key.Tab);
        Assert.IsTrue(button.IsFocused);
        Assert.IsTrue(app.Window.View!.IsMoving);
    }

    [TestMethod]
    public void NothingGlides_WhenTheUserWantsLessMotion_OrTheAppWantsNone()
    {
        var item = new Collapsible("Title", _content);
        using var app = Show(new VStack(item, _below));
        app.System.HasReducedMotion = true;
        app.Run(() => item.IsExpanded = true);
        AssertRests();
        app.System.HasReducedMotion = false;
        app.Run(() => app.Application.Motions = MotionSettings.None);
        app.Run(() => item.IsExpanded = false);
        AssertRests();

        void AssertRests()
        {
            Assert.AreEqual(_below.GetPositionInWindow().Y, GetTop(_below));
            Assert.IsFalse(app.Window.View!.IsMoving);
        }
    }

    /// <summary>Another one closes at the same time. All titles keep their order on the way, and the one that closes is above or below.</summary>
    [TestMethod]
    [DataRow(0, 2)]
    [DataRow(2, 0)]
    public void Accordion_KeepsItsOrderOnTheWay(int first, int second)
    {
        Collapsible[] items = [.. Enumerable.Range(0, 3).Select(static i => new Collapsible($"{i}", new Probe(100, Content)))];
        items[first].IsExpanded = true;
        using var app = Show(new VStack(new Accordion([.. items]), _below));
        app.Run(items[second].Toggle);
        Assert.IsFalse(items[first].IsExpanded);
        var end = GetTop(_below);
        for (var i = 0; i < 20; i++)
        {
            for (var k = 1; k < items.Length; k++)
            {
                Assert.IsGreaterThanOrEqualTo(GetTop(items[k - 1]) + items[k - 1].HeaderPart.Size.Height - .01, GetTop(items[k]));
            }

            Assert.AreEqual(end, GetTop(_below), .6, "As much closes as opens, so what is below stands still.");
            app.Advance(s_frame);
        }
    }

    /// <summary>At the end of a scroll area the content comes down when something in it closes. So what is above moves, and what is below stands.</summary>
    [TestMethod]
    public void AtTheEndOfAScrollArea_TheUserSeesOneWay()
    {
        var item = new Collapsible("Title", _content) { IsExpanded = true };
        var above = new Probe(100, 300);
        var viewer = new ScrollViewer(new VStack(above, item, _below)) { Height = 200, Width = 200 };
        using var app = Show(viewer);
        app.Run(() => viewer.Offset = new PointF64(0, 10_000));
        app.FinishMotion();
        var (start, title) = (GetTop(_below), GetTop(item));
        app.Run(() => item.IsExpanded = false);
        Assert.AreEqual(start, GetTop(_below), .6);
        Assert.AreEqual(title + ((item.GetPositionInWindow().Y - title) / 4), GetTop(item), 1);
        app.Advance(TimeSpan.FromMilliseconds(40));
        Assert.AreEqual(start, GetTop(_below), .6);
        Assert.IsGreaterThan(title + 5, GetTop(item));
        app.FinishMotion();
        Assert.AreEqual(start, GetTop(_below), .6);
    }

    /// <summary>Follows something from one place to another, and says when it has arrived.</summary>
    private static TimeSpan Follow(TestApplication app, Func<double> get, double from, double to)
    {
        var (time, last) = (TimeSpan.Zero, from);
        while (Math.Abs(get() - to) > .6)
        {
            Assert.IsLessThan(TimeSpan.FromSeconds(1), time);
            app.Advance(s_frame);
            time += s_frame;
            var next = get();
            Assert.IsTrue(to > from ? next > last : next < last, $"It goes on in each frame: {last}, {next}.");
            last = next;
        }

        app.FinishMotion();
        return time;
    }

    private static double GetTop(Visual visual) => visual.GetSeenBounds().Top;

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 300, Height = 500, Content = content }, Moving.Options);
}

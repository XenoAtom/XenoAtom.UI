// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.Reactive;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What stands at something that scrolls, and scroll viewers in each other.</summary>
[TestClass]
public sealed class FollowTests
{
    private readonly Button _anchor = new("Menu") { Height = 20 };
    private readonly Probe _menu = new(30, 60) { Fill = ThemeColor.Ink };

    [TestMethod]
    public void PopupAtTheEdgeOfTheWindow_StaysThere()
    {
        var viewer = new ScrollViewer(new VStack(new Probe(50, 70), _anchor, new Probe(50, 500)) { Spacing = 0 }) { Height = 100 };
        using var app = Show(viewer);
        var layer = Open(app);
        Assert.AreEqual(52, _menu.GetSeenBounds().Top, "It would be at 70, and the window is 120 high.");
        Wheel(app, 5 / 54.0, ScrollSource.Unknown);
        Assert.AreEqual((5, 52), (viewer.Offset.Y, _menu.GetSeenBounds().Top));
        Assert.AreEqual(52, GetDrawnTop(app));

        // From here on it goes with its anchor.
        Wheel(app, 15 / 54.0, ScrollSource.Unknown);
        Assert.AreEqual((20, 50), (viewer.Offset.Y, _menu.GetSeenBounds().Top));
        Assert.AreEqual(50, GetDrawnTop(app));
        Assert.IsTrue(layer.IsOpen);
    }

    [TestMethod]
    public void PopupThatClosesOnTheWay_FadesWhereItIsSeen()
    {
        _menu.Wanted = new SizeF64(30, 10);
        var viewer = new ScrollViewer(new VStack(new Probe(50, 70), _anchor, new Probe(50, 500)) { Spacing = 0 }) { Height = 100 };
        using var app = Show(viewer);
        var layer = Open(app, new Motion(TimeSpan.FromSeconds(1)));
        app.FinishMotion();
        Wheel(app, 1, ScrollSource.Wheel);
        app.Advance(TimeSpan.FromMilliseconds(20));
        var seen = _menu.GetSeenBounds().Top;
        Assert.IsTrue(seen is > 40 and < 70, $"{seen}");
        app.Run(layer.Close);
        app.Turn();
        Assert.AreEqual(seen, GetDrawnTop(app), 1);
    }

    [TestMethod]
    public void PopupThatClosesWithAnotherOffset_FadesWhereItWasSeen()
    {
        _menu.Wanted = new SizeF64(30, 10);
        var viewer = new ScrollViewer(new VStack(new Probe(50, 70), _anchor, new Probe(50, 500)) { Spacing = 0 }) { Height = 100 };
        using var app = Show(viewer);
        var layer = Open(app, new Motion(TimeSpan.FromSeconds(1)));
        app.FinishMotion();
        var seen = GetDrawnTop(app);
        app.Run(() =>
        {
            viewer.Offset = new PointF64(0, 24);
            layer.Close();
        });
        app.Turn();
        Assert.AreEqual(seen, GetDrawnTop(app), 1);
    }

    [TestMethod]
    public void PopupAtAnotherPopup_FadesWhereItIsSeen()
    {
        _menu.Wanted = new SizeF64(30, 10);
        var viewer = new ScrollViewer(new VStack(new Probe(50, 60), _anchor, new Probe(50, 500)) { Spacing = 0 }) { Height = 100 };
        using var app = Show(viewer);
        var item = new Probe(40, 10);
        app.Run(() => new Layer { Content = item, Anchor = _anchor }.Open(_anchor));
        app.Turn();
        var layer = new Layer { Content = _menu, Anchor = item };
        layer.SetTransition(Transition.Fade, Motion.None, new Motion(TimeSpan.FromSeconds(1)));
        app.Run(() => layer.Open(item));
        app.Turn();
        app.FinishMotion();
        Wheel(app, 1, ScrollSource.Wheel);
        app.Advance(TimeSpan.FromMilliseconds(20));
        var seen = _menu.GetSeenBounds().Top;
        Assert.AreNotEqual(_menu.GetPositionInWindow().Y, seen, 5);
        app.Run(layer.Close);
        app.Turn();
        Assert.AreEqual(seen, GetDrawnTop(app), 1);
    }

    [TestMethod]
    public void PopupAtACalculatedOffset_IsAtItsAnchor()
    {
        _menu.Wanted = new SizeF64(30, 10);
        var viewer = new ScrollViewer(new VStack(new Probe(50, 950), _anchor, new Probe(50, 30)) { Spacing = 0 }) { Height = 100 };
        viewer.Bind.Offset.BindTo(new Computed<PointF64>(static () => new PointF64(0, 930)));
        using var app = Show(viewer);
        Open(app);
        Assert.AreEqual(50, _anchor.GetSeenBounds().Top);
        Assert.AreEqual((50, 50), (_menu.GetSeenBounds().Top, GetDrawnTop(app)));
    }

    [TestMethod]
    public void PopupOnTheOtherSideOfItsAnchor_GoesWithIt()
    {
        _menu.Wanted = new SizeF64(30, 50);
        var viewer = new ScrollViewer(new VStack(new Probe(50, 80), _anchor, new Probe(50, 500)) { Spacing = 0 }) { Height = 100, Offset = new PointF64(0, 20) };
        using var app = Show(viewer);
        app.Run(() => new Layer { Content = _menu, Anchor = _anchor, Side = PopupSide.Bottom }.Open(_anchor));
        app.Turn();
        Assert.AreEqual((60, 10), (_anchor.GetSeenBounds().Top, GetDrawnTop(app)));

        // The window thread draws a frame, and the app has not heard of the scroll.
        var view = app.Window.View!;
        view.Input(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(10, 10), Scroll = new ScrollDelta(0, -10 / 54.0) { Source = ScrollSource.Fingers, Phase = ScrollPhase.Touching } });
        view.Draw();
        Assert.AreEqual((20, 20), (viewer.Offset.Y, GetDrawnTop(app)));
    }

    [TestMethod]
    public void PopupWhileFingersPullBeyondTheEnd_IsWhereTheTreeSays()
    {
        _menu.Wanted = new SizeF64(30, 10);
        var viewer = new ScrollViewer(new VStack(new Probe(50, 40), _anchor, new Probe(50, 500)) { Spacing = 0 }) { Height = 100 };
        using var app = Show(viewer);
        Open(app);
        for (var i = 0; i < 4; i++)
        {
            Wheel(app, -.5, ScrollSource.Fingers, ScrollPhase.Touching);
        }

        Assert.IsGreaterThan(50, _anchor.GetSeenBounds().Top);
        Assert.AreEqual(GetDrawnTop(app), _menu.GetSeenBounds().Top, 1);
    }

    [TestMethod]
    public void PopupAtAnAnchorWhoseViewerIsScrolledAway_Closes()
    {
        _anchor.Height = 100;
        var inner = new ScrollViewer(new VStack(_anchor, new Probe(50, 200)) { Spacing = 0 }) { Height = 50 };
        var outer = new ScrollViewer(new VStack(inner, new Probe(50, 500)) { Spacing = 0 }) { Height = 100 };
        using var app = Show(outer);
        var layer = Open(app);
        outer.Offset = new PointF64(0, 40);
        app.Turn();
        Assert.IsTrue(layer.IsOpen);
        outer.Offset = new PointF64(0, 60);
        app.Turn();
        Assert.IsFalse(layer.IsOpen);
    }

    [TestMethod]
    public void ScrollIntoView_OfSomethingLargerThanTheInnerViewport_LeavesTheOuterOneWhereItIs()
    {
        var tall = new Probe(50, 200);
        var inner = new ScrollViewer(tall) { Height = 40 };
        var outer = new ScrollViewer(new VStack(new Probe(50, 30), inner, new Probe(50, 500)) { Spacing = 0 }) { Height = 100 };
        using var app = Show(outer);
        tall.ScrollIntoView(Motion.None);
        app.Turn();
        Assert.AreEqual((0, 0), (inner.Offset.Y, outer.Offset.Y));
    }

    [TestMethod]
    public void PopupAtASecret_IsCoveredWhereItIs()
    {
        var secret = new Secret { Width = 40, Height = 20 };
        using var app = Show(new VStack(new Probe(50, 40), secret) { Spacing = 0 });
        _menu.Wanted = new SizeF64(30, 10);
        app.Run(() => new Layer { Content = _menu, Anchor = secret, Side = PopupSide.Right }.Open(secret));
        app.Turn();
        var seen = app.Inspector.Render(new PictureRequest { ShowSecrets = true }).Bitmap!;
        var bounds = BitmapComparison.Compare(seen, app.Inspector.Render(default).Bitmap!).Bounds;
        Assert.AreEqual(40, bounds.Top, 1);
        Assert.AreEqual(60, bounds.Bottom, 1);
        Assert.IsGreaterThanOrEqualTo(_menu.GetSeenBounds().Right - 1, bounds.Right);
    }

    private Layer Open(TestApplication app, Motion leaving = default)
    {
        var layer = new Layer { Content = _menu, Anchor = _anchor, Side = PopupSide.Right };
        if (leaving != Motion.None)
        {
            layer.SetTransition(Transition.Fade, Motion.None, leaving);
        }

        app.Run(() => layer.Open(_anchor));
        app.Turn();
        return layer;
    }

    private static TestApplication Show(Visual content)
        => new(() => new Window("Test") { Width = 200, Height = 120, Content = new VStack(content) { HorizontalAlignment = HorizontalAlignment.Stretch } }.WithSoftScrolling(), Moving.Options);

    private static void Wheel(TestApplication app, double y, ScrollSource source, ScrollPhase phase = ScrollPhase.Unknown)
        => app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(10, 10), Scroll = new ScrollDelta(0, y) { Source = source, Phase = phase } });

    /// <summary>Finds the menu in the scene of the window, also when it only fades. A picture has a border of 4 units.</summary>
    private double GetDrawnTop(TestApplication app)
    {
        var scene = app.Window.View!.Scenes.Shown;
        var width = _menu.Bind.Size.Peek().Width;
        foreach (ref readonly var node in scene.Nodes)
        {
            var place = node.Group < 0 ? node.Bounds : scene.GetShownPlace(node.Group).Transform(node.Bounds);
            if (Math.Abs(place.Width - width - 8) < .5)
            {
                return place.Top + 4;
            }
        }

        throw new AssertFailedException("The menu is not drawn.");
    }

    private sealed class Secret : Visual
    {
        protected internal override bool IsPointerTarget => true;

        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.IsSecret) = (Role.PasswordBox, true);

        protected override void OnRender(Rendering.DrawContext context) => context.Fill(context.Bounds, ThemeColor.Accent);
    }
}

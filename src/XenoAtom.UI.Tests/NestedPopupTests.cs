// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A menu in a menu, each with a window of its own.</summary>
[TestClass]
public sealed class NestedPopupTests
{
    private readonly Probe _before = new(10, 10);
    private readonly Button _button = new("Menu");

    [TestMethod]
    public void LayerOverAPopupWithAWindow_HasOneToo()
    {
        var button = new Button("Menu");
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = new VStack(button) });
        var menu = new Layer { Anchor = button, Content = new Probe(80, 300) };
        menu.Open(button);
        app.Turn();
        var beside = new Layer { Anchor = button, Side = PopupSide.Right, Content = new Probe(20, 10) };
        beside.Open(button);
        var tooltip = new Layer { Anchor = button, Content = new Probe(60, 20) };
        tooltip.Open(button);
        app.Turn();
        Assert.IsTrue(menu.HasWindow);
        Assert.IsTrue(tooltip.HasWindow, "The window of the menu would cover it.");
        Assert.IsFalse(beside.HasWindow, "It fits, and nothing lies there.");

        // Both open in the same frame.
        tooltip.Close();
        menu.Close();
        menu.Open(button);
        tooltip.Open(button);
        app.Turn();
        Assert.IsTrue(tooltip.HasWindow);
    }

    [TestMethod]
    public void OuterPopupThatCloses_LosesItsWindowLast()
    {
        // The window system closes what belongs to a window together with it.
        var platform = new ScriptedPlatform { Features = PlatformFeatures.Popups };
        using var test = HostingTests.Start(platform, CreateWindow());
        test.Turn();
        var (outer, inner) = Open(test.Turn);
        var closed = new List<IPlatformWindow>();
        var (outerWindow, innerWindow) = (platform.Windows[1], platform.Windows[2]);
        Assert.AreSame(outerWindow, innerWindow.Request.Owner);
        platform.Closed = closed.Add;
        outer.Close();
        test.Turn();
        Assert.IsFalse(inner.IsOpen);
        CollectionAssert.AreEqual(new[] { innerWindow, outerWindow }, closed);
    }

    [TestMethod]
    public void OuterPopupWithoutAWindow_KeepsTheInnerOneVisible()
    {
        var hasPopups = false;
        var platform = new ScriptedPlatform
        {
            Features = PlatformFeatures.Popups,
            GetMetrics = request => request.Kind == WindowKind.Popup && !hasPopups ? throw new NotSupportedException("No popups now") : ScriptedPlatform.CreateMetrics(request.Size),
        };
        using var test = HostingTests.Start(platform, CreateWindow());
        test.Turn();
        var (outer, inner) = Open(static () => { });
        test.Turn();
        Assert.IsFalse(outer.HasWindow);
        Assert.IsFalse(inner.HasWindow);
        Assert.HasCount(1, platform.Windows);

        // The next time it can be different.
        outer.Close();
        hasPopups = true;
        outer.Open(_button);
        test.Turn();
        Assert.IsTrue(outer.HasWindow);
        Assert.HasCount(2, platform.Windows);
    }

    [TestMethod]
    public void OuterPopupThatTheSystemRefusesLater_ClosesItsWindowLast()
    {
        var platform = new ScriptedPlatform { Features = PlatformFeatures.Popups };
        using var test = HostingTests.Start(platform, CreateWindow());
        test.Turn();
        var (outer, inner) = Open(test.Turn);
        var third = new Layer { Content = new Probe(40, 200), Anchor = inner.Content, Side = PopupSide.Right };
        third.Open(inner.Content);
        test.Turn();
        var windows = platform.Windows.ToArray();
        Assert.HasCount(4, windows);
        var closed = new List<IPlatformWindow>();
        platform.Closed = closed.Add;
        windows[1].Sink.Failed(new NotSupportedException("No room"));
        test.Turn();
        CollectionAssert.AreEqual(new[] { windows[3], windows[2], windows[1] }, closed);
        Assert.IsTrue(outer.IsOpen && inner.IsOpen && third.IsOpen);
        Assert.IsFalse(outer.HasWindow);
        Assert.IsTrue(inner.HasWindow && third.HasWindow, "Nobody has refused these.");
        Assert.HasCount(3, platform.Windows);
        Assert.AreSame(windows[0], platform.Windows[1].Request.Owner);
        Assert.AreSame(platform.Windows[1], platform.Windows[2].Request.Owner);
        Assert.IsNotEmpty(platform.Windows[2].Frames);
    }

    [TestMethod]
    public void OuterPopupThatMoves_TakesThePlaceOfTheInnerOneAlong()
    {
        using var app = new TestApplication(CreateWindow);
        var (outer, inner) = Open(app.Turn);
        var (outerTop, innerTop) = (outer.WindowPlace!.Value.Top, inner.WindowPlace!.Value.Top);
        _before.Wanted = new SizeF64(10, 30);
        app.Turn();
        Assert.AreEqual(outerTop + 20, outer.WindowPlace!.Value.Top);
        Assert.AreEqual(innerTop + 20, inner.WindowPlace!.Value.Top);
        Assert.AreEqual(inner.WindowPlace!.Value.Top, inner.Content.GetPositionInWindow().Y);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void PressInTheOuterPopup_ClosesTheInnerOne(bool isOuterDismissed)
    {
        using var app = new TestApplication(CreateWindow);
        var clicks = 0;
        var item = new Button("Item").Click(() => clicks++);
        var outer = new Layer { Content = new VStack(item, new Probe(80, 300)), Anchor = _button, IsDismissedOutside = isOuterDismissed };
        outer.Open(_button);
        app.Turn();
        var inner = new Layer { Content = new Probe(60, 200), Anchor = item, Side = PopupSide.Right, IsDismissedOutside = true };
        inner.Open(item);
        app.Turn();
        Assert.IsTrue(outer.HasWindow && inner.HasWindow);
        var place = item.GetPositionInWindow();
        var position = new PointF64(place.X + 4, place.Y + 4);
        Press(position);
        Assert.IsFalse(inner.IsOpen);
        Assert.IsTrue(outer.IsOpen);
        Assert.AreEqual(0, clicks, "The press was for closing, as in one window.");
        Press(position);
        Assert.AreEqual(1, clicks);

        void Press(PointF64 at)
        {
            app.MovePointer(at);
            app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = at, Button = PointerButton.Left });
            app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = at, Button = PointerButton.Left });
        }
    }

    [TestMethod]
    public void OuterPopupThatGetsAWindowLater_IsTheOwnerOfTheInnerOne()
    {
        var anchor = new Button("Menu");
        var window = new Window("Test") { Width = 200, Height = 100, Content = new VStack(anchor) };
        var platform = new ScriptedPlatform { Features = PlatformFeatures.Popups };
        using var test = HostingTests.Start(platform, window);
        test.Turn();
        var size = new Probe(80, 20);
        var outer = new Layer { Anchor = anchor, Content = size };
        outer.Open(anchor);
        test.Turn();
        var inner = new Layer { Anchor = size, Side = PopupSide.Right, Content = new Probe(60, 200) };
        inner.Open(size);
        test.Turn();
        Assert.IsFalse(outer.HasWindow);
        Assert.IsTrue(inner.HasWindow);
        size.Wanted = new SizeF64(80, 300);
        test.Turn();
        Assert.IsTrue(outer.HasWindow);
        Assert.HasCount(3, platform.Windows, "The old one of the inner popup has gone.");
        Assert.AreSame(platform.Windows[1], platform.Windows[2].Request.Owner);
        Assert.IsTrue(inner.HasWindow);
    }

    [TestMethod]
    public void PlaceInAPopupThatGetsAWindowLater_IsRight()
    {
        var anchor = new Button("Menu");
        var window = new Window("Test") { Width = 200, Height = 100, Content = new VStack(anchor) };
        using var test = new TestApplication(() => window);
        var size = new Probe(80, 20);
        var outer = new Layer { Anchor = anchor, Content = size };
        outer.Open(anchor);
        test.Turn();
        var inner = new Layer { Anchor = size, Side = PopupSide.Right, Content = new Probe(60, 200) };
        inner.Open(size);
        test.Turn();
        Assert.IsFalse(outer.HasWindow);
        Assert.IsTrue(inner.HasWindow);
        size.Wanted = new SizeF64(80, 300);
        test.Turn();
        Assert.IsTrue(outer.HasWindow);
        Assert.AreEqual(new PointF64(80, 0), inner.View!.Metrics.PlaceInOwner);
        Assert.AreEqual((outer.WindowPlace!.Value.Right, outer.WindowPlace.Value.Top), (inner.WindowPlace!.Value.Left, inner.WindowPlace.Value.Top));
    }

    [TestMethod]
    public void PopupsThatOpenTogether_AreAtTheirPlacesAtOnce()
    {
        var before = new Probe(50, 40);
        var button = new Button("Menu") { Width = 60, Height = 20 };
        var window = new Window("Test") { Width = 200, Height = 100, Content = new VStack(before, button) };
        var createdAnchors = new List<RectF64>();
        var platform = new ScriptedPlatform
        {
            Features = PlatformFeatures.Popups,
            GetMetrics = request =>
            {
                if (request.Kind == WindowKind.Popup)
                {
                    createdAnchors.Add(request.Placement.Anchor);
                }

                return ScriptedPlatform.CreateMetrics(request.Size);
            },
        };
        using var test = HostingTests.Start(platform, window);
        test.Turn();

        var outer = new Layer { Anchor = button, Content = new Probe(80, 300) };
        outer.Open(button);
        var inner = new Layer { Anchor = outer.Content, Side = PopupSide.Right, Content = new Probe(60, 200) };
        inner.Open(outer.Content);
        test.Turn();

        Assert.HasCount(3, platform.Windows);
        Assert.AreSame(platform.Windows[1], platform.Windows[2].Request.Owner);
        Assert.HasCount(2, createdAnchors);
        // Outer is at (0, 60); inner's initial Create request was sent with Owner = outer, so its anchor should be at Y=0 relative to outer, NOT Y=60!
        Assert.AreEqual(0, createdAnchors[1].Top, 1, $"Inner Create anchor was {createdAnchors[1]} (double-offset by outer's Top=60!).");
    }

    private Window CreateWindow() => new("Test") { Width = 200, Height = 100, Content = new VStack(_before, _button) };

    private (Layer Outer, Layer Inner) Open(Action turn)
    {
        var outer = new Layer { Content = new Probe(80, 300), Anchor = _button };
        outer.Open(_button);
        turn();
        var inner = new Layer { Content = new Probe(60, 200), Anchor = outer.Content, Side = PopupSide.Right };
        inner.Open(outer.Content);
        turn();
        return (outer, inner);
    }
}

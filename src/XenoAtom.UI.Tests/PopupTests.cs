// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Layers whose content does not fit into the window, and gets one of its own.</summary>
[TestClass]
public sealed class PopupTests
{
    private static readonly Shadow s_shadow = new() { Color = Color.Parse("#00000080"), Blur = 6, Offset = new SizeF64(0, 2) };

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Popup_LeavesTheWindowOnlyWhenItHasTo(bool isLarge)
    {
        var (app, button) = Open();
        using var _ = app;
        var content = new Probe(80, isLarge ? 300 : 30);
        var layer = new Layer { Content = content, Anchor = button };
        layer.Open(button);
        app.Turn();
        Assert.AreEqual(isLarge, layer.HasWindow);
        Assert.AreEqual(new SizeF64(80, isLarge ? 300 : 30), content.Size);
        var place = button.GetPositionInWindow();
        Assert.AreEqual(new PointF64(place.X, place.Y + button.Size.Height), content.GetPositionInWindow());
        layer.Close();
        app.Turn();
        Assert.IsFalse(layer.HasWindow);
        Assert.IsNull(layer.WindowPlace);
    }

    [TestMethod]
    public void Popup_StaysInTheWindowOfAPlatformWithoutPopups()
    {
        var (app, button) = Open(PlatformFeatures.SeveralWindows);
        using var _ = app;
        var layer = new Layer { Content = new Probe(80, 300), Anchor = button };
        layer.Open(button);
        app.Turn();
        Assert.IsFalse(layer.HasWindow);
        Assert.IsLessThan(100, layer.Content.Size.Height);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Shadow_HasRoomOnlyInATransparentWindow(bool isTransparent)
    {
        var features = PlatformFeatures.Popups | (isTransparent ? PlatformFeatures.Transparency : 0);
        var (app, button) = Open(features);
        using var _ = app;
        var layer = new Layer { Content = new Probe(80, 300), Anchor = button, Shadow = s_shadow };
        layer.Open(button);
        app.Turn();
        var place = layer.WindowPlace!.Value;
        Assert.AreEqual(isTransparent ? new SizeF64(92, 312) : new SizeF64(80, 300), place.Size);
        Assert.AreEqual(new SizeF64(80, 300), layer.Content.Size);

        // The content is at the same place, and the shadow lies over the button.
        Assert.AreEqual(button.GetPositionInWindow().Y + button.Size.Height, layer.Content.GetPositionInWindow().Y);
    }

    [TestMethod]
    public void Popup_GetsThePointer_AndTheOwnerTheKeys()
    {
        var (owned, chosen) = (0, 0);
        var (app, button) = Open(click: () => owned++);
        using var _ = app;
        button.Focus();
        var item = new Button("Item").Click(() => chosen++);
        var layer = new Layer { Content = new VStack(new Probe(80, 200), item), Anchor = button, IsDismissedOutside = true };
        layer.Open(button);
        app.Turn();
        Assert.IsTrue(layer.HasWindow);
        var node = app.Find(Role.Button, "Item");
        Assert.IsGreaterThan(app.Window.Size.Height, node.Bounds.Top, "It is outside of the window.");
        node.Hover();
        Assert.IsTrue(item.IsHovered);
        Assert.IsFalse(button.IsHovered);
        node.Click();
        Assert.AreEqual((0, 1), (owned, chosen));
        app.MovePointer(RealPlace(button));
        Assert.IsFalse(item.IsHovered);
        layer.Close();
        button.Focus();
        app.PressKey(Key.Enter);
        Assert.AreEqual(1, owned);
    }

    [TestMethod]
    public void PressBesideAPopup_ClosesTheChain()
    {
        var (app, button) = Open();
        using var _ = app;
        var first = new Layer { Content = new Probe(80, 300), Anchor = button, IsDismissedOutside = true };
        first.Open(button);
        app.Turn();
        var second = new Layer { Content = new Probe(60, 200), Anchor = first.Content, Side = PopupSide.Right, IsDismissedOutside = true };
        second.Open(first.Content);
        app.Turn();
        Assert.IsTrue(second.HasWindow);

        // A menu in a menu stands at its side, also when both are outside of the window.
        var (outer, inner) = (first.WindowPlace!.Value, second.WindowPlace!.Value);
        Assert.AreEqual((outer.Right, outer.Top), (inner.Left, inner.Top));

        // The first one gets the press, and only the one above it closes.
        Press(app, new PointF64(outer.Left + 10, outer.Bottom - 10));
        Assert.IsTrue(first.IsOpen);
        Assert.IsFalse(second.IsOpen);
        Press(app, new PointF64(190, 5));
        Assert.IsFalse(first.IsOpen);
    }

    [TestMethod]
    public void Popup_FollowsItsAnchorAndItsContent()
    {
        var before = new Probe(10, 10);
        var button = new Button("Menu");
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = new VStack(before, button) });
        var content = new Probe(80, 300);
        var layer = new Layer { Content = content, Anchor = button };
        layer.Open(button);
        app.Turn();
        var place = layer.WindowPlace!.Value;
        before.Wanted = new SizeF64(10, 30);
        app.Turn();
        Assert.AreEqual(place.Offset(new SizeF64(0, 20)), layer.WindowPlace);
        content.Wanted = new SizeF64(120, 400);
        app.Turn();
        Assert.AreEqual(new SizeF64(120, 400), layer.WindowPlace!.Value.Size);
        Assert.AreEqual(new SizeF64(120, 400), content.Size);

        // It does not jump back when it would fit again.
        content.Wanted = new SizeF64(20, 10);
        app.Turn();
        Assert.IsTrue(layer.HasWindow);
        Assert.AreEqual(new SizeF64(20, 10), content.Size);
    }

    [TestMethod]
    public void Popup_LargerThanTheDisplay_GetsSmaller()
    {
        var (app, button) = Open();
        using var _ = app;
        var layer = new Layer { Content = new Probe(80, 5000), Anchor = button };
        layer.Open(button);
        app.Turn();
        Assert.IsLessThan(1080, layer.Content.Size.Height);
        Assert.AreEqual(layer.WindowPlace!.Value.Size, layer.Content.Size);
    }

    [TestMethod]
    public void RightToLeft_StartsAtTheRightEndOfTheAnchor()
    {
        var button = new Button("Menu");
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, FlowDirection = FlowDirection.RightToLeft, Content = new VStack(button) });
        var layer = new Layer { Content = new Probe(80, 300), Anchor = button };
        layer.Open(button);
        app.Turn();
        Assert.IsTrue(layer.HasWindow);
        Assert.AreEqual(button.GetPositionInWindow().X + button.Size.Width, layer.WindowPlace!.Value.Right);
        Assert.AreEqual(layer.WindowPlace.Value.Left, layer.Content.GetPositionInWindow().X);
    }

    [TestMethod]
    public void WindowThatCannotBeMade_BecomesALayer()
    {
        var platform = new ScriptedPlatform
        {
            Features = PlatformFeatures.Popups,
            GetMetrics = static request => request.Kind == WindowKind.Popup ? throw new NotSupportedException("No popup") : ScriptedPlatform.CreateMetrics(request.Size),
        };
        var button = new Button("Menu");
        var failures = new List<Exception>();
        using var test = HostingTests.Start(platform, new Window("Test") { Width = 200, Height = 100, Content = new VStack(button) });
        Application.Current.Failed += failures.Add;
        test.Turn();
        var layer = new Layer { Content = new Probe(80, 300), Anchor = button };
        layer.Open(button);
        test.Turn();
        Assert.IsEmpty(failures);
        Assert.IsFalse(layer.HasWindow);
        Assert.IsTrue(layer.IsOpen);
        Assert.IsLessThanOrEqualTo(100, layer.Content.GetPositionInWindow().Y + layer.Content.Size.Height);
    }

    [TestMethod]
    public void OwnerThatCloses_ClosesItsPopupsBefore()
    {
        var platform = new ScriptedPlatform { Features = PlatformFeatures.Popups | PlatformFeatures.SeveralWindows };
        using var test = HostingTests.Start(platform, new Window("First"));
        var button = new Button("Menu");
        var owner = new Window("Owner") { Width = 200, Height = 100, Content = new VStack(button) };
        Application.Current.Show(owner);
        test.Turn();
        var layer = new Layer { Content = new Probe(80, 300), Anchor = button };
        layer.Open(button);
        test.Turn();
        var popup = platform.Windows.Single(static window => window.Request.Kind == WindowKind.Popup);
        Assert.AreSame(platform.Windows[1], popup.Request.Owner);
        platform.Log.Clear();

        // It closes also while the popup opens.
        var late = new Layer { Content = new Probe(80, 300), Anchor = button };
        late.Open(button);
        test.Runner.Turn();
        owner.Close();
        test.Turn();
        Assert.HasCount(1, platform.Windows);
        Assert.AreEqual("Close Owner", platform.Log[^1]);
        Assert.IsFalse(layer.IsOpen);
        Assert.IsFalse(late.IsOpen);
    }

    [TestMethod]
    public void PlatformThatEndsAPopup_ClosesTheLayer()
    {
        var platform = new ScriptedPlatform { Features = PlatformFeatures.Popups };
        var button = new Button("Menu");
        using var test = HostingTests.Start(platform, new Window("Test") { Width = 200, Height = 100, Content = new VStack(button) });
        test.Turn();
        var reasons = new List<CloseReason>();
        var layer = new Layer { Content = new Probe(80, 300), Anchor = button };
        layer.Closed += reasons.Add;
        layer.Open(button);
        test.Turn();
        platform.Windows[1].Sink.CloseRequested(CloseReason.Dismissed);
        test.Turn();
        CollectionAssert.AreEqual(new[] { CloseReason.Dismissed }, reasons);
        Assert.HasCount(1, platform.Windows);
    }

    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.25)]
    [DataRow(2.0)]
    public void Picture_ShowsAPopupBesideTheWindow(double scale)
    {
        // The same button in a window that has room for it looks the same.
        Bitmap expected;
        using (var other = new TestApplication(() => new Window("Test") { Width = 200, Height = 400, Content = new VStack(new Probe(80, 200), new Button("Item")) }, scale))
        {
            expected = other.Find(Role.Button, "Item").Capture(new CaptureOptions { Padding = 0 });
        }

        var button = new Button("Menu");
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = new VStack(button) }, scale);
        var layer = new Layer { Content = new VStack(new Probe(80, 200), new Button("Item")), Anchor = button };
        layer.Open(button);
        app.Turn();
        Assert.IsTrue(layer.HasWindow);
        Assert.IsTrue(app.Window.GetSemanticTree().Nodes.Single(static node => node.Name == "Item").IsVisible);
        var comparison = BitmapComparison.Compare(expected, app.Find(Role.Button, "Item").Capture(new CaptureOptions { Padding = 0 }), tolerance: 2);
        Assert.IsTrue(comparison.IsEqual, $"{comparison}");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void PopupOfASecret_IsCoveredInPictures(bool isKept)
    {
        var secret = new SecretVisual();
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = new VStack(secret) });
        if (isKept)
        {
            // From the first picture on, each scene is copied when it is made.
            app.Inspector.Render(new PictureRequest());
        }

        var content = new Probe(80, 300) { Fill = ThemeColor.Signal };
        var layer = new Layer { Content = content, Anchor = secret };
        layer.Open(secret);
        app.Turn();
        Assert.IsTrue(layer.HasWindow);
        var target = content.GetNodeRef();
        var open = app.Inspector.Render(new PictureRequest { Target = target, Padding = 0, ShowSecrets = true }).Bitmap!.Pixels.ToArray();
        var covered = app.Inspector.Render(new PictureRequest { Target = target, Padding = 0 }).Bitmap!.Pixels.ToArray();
        CollectionAssert.AreNotEqual(open[..4], covered[..4]);
        CollectionAssert.AreNotEqual(open[^4..], covered[^4..]);
    }

    private sealed class SecretVisual : Visual
    {
        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.IsSecret) = (Role.TextBox, true);

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(40, 20));
    }

    [TestMethod]
    [DoNotParallelize]
    public void HoverInAPopup_AllocatesNothing()
    {
        var (app, button) = Open();
        using var _ = app;
        var (one, two) = (new Button("One"), new Button("Two"));
        var layer = new Layer { Content = new VStack(new Probe(80, 200), one, two), Anchor = button, IsDismissedOutside = true };
        layer.Open(button);
        app.Turn();
        Assert.IsTrue(layer.HasWindow);
        var (first, second) = (RealPlace(one), RealPlace(two));
        Assert.AreEqual(0, app.Allocations(() =>
        {
            app.MovePointer(first);
            app.MovePointer(second);
        }));
    }

    private static (TestApplication App, Button Button) Open(PlatformFeatures? features = null, Action? click = null)
    {
        var button = new Button("Menu").Click(() => click?.Invoke());
        var options = features is { } value ? new TestOptions { Features = value } : new TestOptions();
        return (new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = new VStack(new Probe(10, 10), button) }, options), button);
    }

    private static PointF64 RealPlace(Visual visual)
    {
        var position = visual.GetPositionInWindow();
        return new PointF64(position.X + (visual.Size.Width / 2), position.Y + (visual.Size.Height / 2));
    }

    private static void Press(TestApplication app, PointF64 position)
    {
        app.MovePointer(position);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = position, Button = PointerButton.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = position, Button = PointerButton.Left });
    }
}

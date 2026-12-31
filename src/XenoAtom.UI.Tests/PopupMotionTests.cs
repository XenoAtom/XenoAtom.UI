// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What moves in a popup that has a window of its own, whose frames come at other times than those of its owner.</summary>
[TestClass]
public sealed class PopupMotionTests
{
    [TestMethod]
    public void Wheel_ScrollsInAPopup()
    {
        var button = new Button("Menu");
        using var app = Show(button);
        var rows = new ScrollViewer(new VStack([.. Enumerable.Range(0, 40).Select(_ => (Visual)new Probe(60, 20))])) { Height = 300 };
        var layer = new Layer { Content = rows, Anchor = button };
        app.Run(() => layer.Open(button));
        Assert.IsTrue(layer.HasWindow);
        var row = rows.Content!.UntrackedChildren[5];
        var top = row.GetSeenBounds().Top;
        Wheel(app, rows, 1);
        Assert.AreEqual(54, rows.Offset.Y, "The app hears of it.");
        var last = top;
        for (var i = 0; i < 5; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(20));
            var now = row.GetSeenBounds().Top;
            Assert.IsLessThan(last, now);
            Assert.IsGreaterThan(top - 54, now);
            last = now;
        }

        app.FinishMotion();
        Assert.AreEqual(top - 54, row.GetSeenBounds().Top);
        Wheel(app, rows, 1);
        Assert.AreEqual(108, rows.Offset.Y, "And of the next one.");
    }

    [TestMethod]
    public void Frames_OfAPopup_LeaveTheWindowAlone()
    {
        var probe = new Probe(20, 20) { HorizontalAlignment = HorizontalAlignment.Start }.Animate(new Motion(TimeSpan.FromSeconds(1)));
        var button = new Button("Menu");
        using var app = Show(new VStack(probe, button));
        var hover = new Button("In the popup");
        var layer = new Layer { Content = new VStack(new Probe(80, 300), hover), Anchor = button };
        app.Run(() => layer.Open(button));
        app.Run(() => probe.Margin = new InsetsF64(100, 0, 0, 0));
        app.Advance(TimeSpan.FromMilliseconds(100));
        var before = probe.GetSeenBounds().Left;
        Assert.IsTrue(before is > 0 and < 100, $"{before}");

        // The popup shows a frame, in which the way of the probe is not.
        app.Run(() => hover.Content = "Another text");
        Assert.AreEqual(before, probe.GetSeenBounds().Left, 5);

        // A new target goes on from there.
        app.Run(() => probe.Margin = new InsetsF64(200, 0, 0, 0));
        Assert.IsGreaterThanOrEqualTo(before - 1e-9, probe.GetSeenBounds().Left);
        app.FinishMotion();
        Assert.AreEqual(200, probe.GetSeenBounds().Left);
    }

    [TestMethod]
    public void Content_MovesAndLeavesInAPopup()
    {
        var button = new Button("Menu");
        using var app = Show(button);
        var isThere = new State<bool>(true);
        var probe = new Probe(20, 20) { HorizontalAlignment = HorizontalAlignment.Start }.Animate(Motion.Eighth);
        var part = new If(() => isThere.Value, () => new Probe(20, 20) { Fill = ThemeColor.Signal }).Transition(Transition.Fade, Motion.Eighth);
        var layer = new Layer { Content = new VStack(new Probe(80, 300), probe, part), Anchor = button };
        layer.SetTransition(Transition.Fade, Motion.Eighth, Motion.Eighth);
        app.Run(() => layer.Open(button));
        app.Advance(TimeSpan.FromMilliseconds(40));
        Assert.IsTrue(layer.View!.IsMoving, "It comes with a fade.");
        Assert.IsFalse(app.Window.View!.IsMoving, "Its owner has nothing to do.");
        app.FinishMotion();
        app.Run(() =>
        {
            probe.Margin = new InsetsF64(50, 0, 0, 0);
            isThere.Value = false;
        });
        app.Advance(TimeSpan.FromMilliseconds(40));
        Assert.IsTrue(probe.GetSeenBounds().Left - layer.WindowPlace!.Value.Left is > 0 and < 50, $"{probe.GetSeenBounds()}");
        Assert.IsTrue(HasLeaving(layer));
        app.FinishMotion();
        app.Turn();
        Assert.AreEqual(50, probe.GetSeenBounds().Left - layer.WindowPlace!.Value.Left);
        Assert.IsFalse(app.Window.View!.IsMoving);
        app.Run(() => layer.Close());
        app.FinishMotion();

        static bool HasLeaving(Layer layer)
        {
            foreach (ref readonly var group in layer.View!.Scenes.Shown.Groups)
            {
                if (group.IsLeaving)
                {
                    return true;
                }
            }

            return false;
        }
    }

    [TestMethod]
    public void Popup_FollowsAnAnchorThatScrolls()
    {
        var buttons = new VStack([.. Enumerable.Range(0, 20).Select(i => (Visual)new Button($"Row {i}") { Height = 30 })]);
        var viewer = new ScrollViewer(buttons) { Height = 100 };
        using var app = Show(viewer);
        var anchor = buttons.UntrackedChildren[2];
        var layer = new Layer { Content = new Probe(80, 300), Anchor = anchor };
        app.Run(() => layer.Open(anchor));
        Assert.IsTrue(layer.HasWindow);
        var place = layer.WindowPlace!.Value;
        app.Run(() => viewer.Offset = new PointF64(0, 40));
        app.Turn();
        Assert.AreEqual(place.Offset(new SizeF64(0, -40)), layer.WindowPlace);
        Assert.AreEqual(layer.WindowPlace!.Value.Top, layer.Content.GetSeenBounds().Top);
        app.Run(() => viewer.Offset = new PointF64(0, 200));
        app.Turn();
        Assert.IsFalse(layer.IsOpen);
    }

    [TestMethod]
    [DataRow(30, false)]
    [DataRow(300, true)]
    public void Picture_WithoutSecrets_HasALayerWhereItIs(double height, bool hasWindow)
    {
        var button = new Button("Menu");
        using var app = Show(button);
        var secret = new Secret { Width = 40, Height = 20 };
        var layer = new Layer { Content = new VStack(secret, new Probe(40, height)), Anchor = button };
        layer.SetTransition(Transition.Slide(0, 20), Motion.Quarter, Motion.Quarter);
        app.Run(() => layer.Open(button));
        app.Turn();
        Assert.AreEqual(hasWindow, layer.HasWindow);
        app.Advance(TimeSpan.FromMilliseconds(40));
        var target = secret.GetSeenBounds();
        Assert.IsGreaterThan(secret.GetPositionInWindow().Y + 2, target.Top, "It is on its way.");
        var request = new PictureRequest { Region = RectF64.FromSize(0, 0, 200, 90), ShowSecrets = true };
        var open = app.Inspector.Render(request).Bitmap!;
        var bounds = BitmapComparison.Compare(open, app.Inspector.Render(request with { ShowSecrets = false }).Bitmap!).Bounds;
        Assert.AreEqual(target.Top, bounds.Top, 1);
        Assert.AreEqual(target.Bottom, bounds.Bottom, 1);
    }

    private static TestApplication Show(Visual content)
        => new(() => new Window("Test") { Width = 200, Height = 150, Content = new VStack(content) { HorizontalAlignment = HorizontalAlignment.Stretch } }.WithSoftScrolling(), Moving.Options);

    private static void Wheel(TestApplication app, Visual at, double steps)
    {
        var bounds = at.GetSeenBounds();
        var position = new PointF64(bounds.Left + 10, bounds.Top + 10);
        app.MovePointer(position);
        app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = position, Scroll = new ScrollDelta(0, steps) { Source = ScrollSource.Wheel } });
    }

    private sealed class Secret : Visual
    {
        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.IsSecret) = (Role.PasswordBox, true);

        protected override void OnRender(Rendering.DrawContext context) => context.Fill(context.Bounds, ThemeColor.Accent);
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A number that somebody sets by its place.</summary>
[TestClass]
public sealed class SliderTests
{
    [TestMethod]
    public void Slider_KeepsTheContract()
    {
        var options = new ContractOptions { Change = static control => ((Slider)control).Value = 1 - ((Slider)control).Value };
        ControlContract.Verify(static probe => new Slider { Value = .3 }.OnCommitted(probe.Acted).Name("Volume"), options);
        ControlContract.Verify(static probe => new Slider { Value = 1, Step = .25, IsVertical = true, DefaultValue = .5 }.OnCommitted(probe.Acted).Name("Volume"), options);
    }

    [TestMethod]
    public void Slider_LooksLikeTimbre() => StateSheet.Capture(static () => new Slider { Value = .62, DefaultValue = .5, Width = 110 }, new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States = [ControlState.Normal, ControlState.Hovered, ControlState.Pressed, ControlState.Focused, ControlState.Disabled],
    }).Verify();

    [TestMethod]
    public void Kinds_LookLikeTimbre() => StateSheet.Capture(
        static () => new HStack(
            new VStack(new Slider { Value = .25, MarkDistance = .25 }, new Slider(), new Slider { Value = 1 }, new Slider { Value = .75, MarkDistance = .1, DefaultValue = .5 }) { Width = 160, Spacing = 8 },
            new Slider { Value = .25, IsVertical = true, MarkDistance = .25, Height = 104 },
            new Slider { IsVertical = true, Value = 1, DefaultValue = .5, Height = 104 }) { Spacing = 16 },
        new StateSheetOptions
        {
            Scale = 2,
            Densities = [Density.Regular],
            Themes = [Theme.Nocturne, Theme.Aubade, Theme.Nocturne with { TextScale = 2 }],
            States = [ControlState.Normal, new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft)],
        }).Verify();

    [TestMethod]
    public void AColor_IsOnTheTrack_AndOnTheCap()
    {
        var slider = new Slider { Value = .5, Width = 100, Color = Colors.Red };
        using var app = new TestApplication(() => new Window("Test") { Content = slider });
        var (bitmap, bounds, cap) = (app.Capture(), slider.GetSeenBounds(), slider.Cap);
        Assert.IsTrue(IsRed(bounds.Left + 10, bounds.Center.Y));
        Assert.IsTrue(IsRed(bounds.Left + cap.Center.X, bounds.Center.Y));
        Assert.IsFalse(IsRed(bounds.Right - 10, bounds.Center.Y));

        bool IsRed(double x, double y)
        {
            var pixel = ((int)y * bitmap.Stride) + ((int)x * 4);
            return bitmap.Pixels[pixel] - bitmap.Pixels[pixel + 2] > 80;
        }
    }

    [TestMethod]
    public void Drag_WritesOnTheWay_AndCommitsOnce()
    {
        var (value, commits, seen) = (new State<double>(0), 0, new List<double>());
        using var app = TestApplication.Show(new Slider(value) { Maximum = 100, Step = 10, Width = 212, Margin = new InsetsF64(50, 30, 0, 0) }.OnCommitted(e => commits += e.IsFromProgram ? 100 : 1));
        var slider = app.Find<Slider>();
        Press(app, At(slider, 0));
        foreach (var goal in new[] { 14, 26, 74, 500 })
        {
            Move(app, At(slider, goal));
            seen.Add(value.Value);
        }

        Assert.AreEqual(0, commits);
        Assert.IsTrue(slider.Visual.IsPressed);
        Release(app, At(slider, 74));
        CollectionAssert.AreEqual(new double[] { 10, 30, 70, 100 }, seen);
        Assert.AreEqual(70, value.Value);
        Assert.AreEqual(1, commits);
        Assert.IsFalse(slider.Visual.IsPressed);
    }

    [TestMethod]
    public void Press_OnTheTrack_BringsTheCap_AndOnTheCapLeavesIt()
    {
        var (value, commits) = (new State<double>(.123), 0);
        using var app = TestApplication.Show(new Slider(value) { Step = .1, Width = 212, Margin = new InsetsF64(50, 30, 0, 0) }.OnCommitted(_ => commits++));
        var slider = app.Find<Slider>();

        // At the edge of the cap. The hand holds it there, and has not moved it.
        var edge = At(slider, .123) + new SizeF64(4, 0);
        Press(app, edge);
        Release(app, edge);
        Assert.AreEqual(.123, value.Value);
        Assert.AreEqual(0, commits);
        Press(app, At(slider, .81));
        Assert.AreEqual(.8, value.Value);
        Release(app, At(slider, .81));
        Assert.AreEqual(1, commits);
    }

    [TestMethod]
    public void AVerticalSlider_GrowsToTheTop()
    {
        var value = new State<double>(0);
        using var app = TestApplication.Show(new Slider(value) { IsVertical = true, Height = 212, Margin = new InsetsF64(50, 30, 0, 0) });
        var slider = app.Find<Slider>();
        var bounds = slider.Bounds;
        Press(app, new PointF64(bounds.Center.X, bounds.Top + 60));
        Assert.AreEqual(1 - (54d / 200), value.Value, .001);
        Release(app, new PointF64(bounds.Center.X, 0));
        Assert.AreEqual(1, value.Value);
    }

    [TestMethod]
    public void Escape_AndACanceledPointer_GoBack()
    {
        var (value, commits, escapes) = (new State<double>(.2), 0, 0);
        using var app = TestApplication.Show(new Slider(value) { Width = 212, Margin = new InsetsF64(50, 30, 0, 0) }.OnCommitted(_ => commits++));
        app.Window.OnKeyDown((_, ref e) => escapes += e.Key == Key.Escape ? 1 : 0);
        var slider = app.Find<Slider>();
        Press(app, At(slider, .2));
        Move(app, At(slider, .9));
        Assert.AreEqual(.9, value.Value, .001);
        app.PressKey(Key.Escape);
        Assert.AreEqual(.2, value.Value);
        Move(app, At(slider, .5));
        Release(app, At(slider, .5));
        Assert.AreEqual(.2, value.Value, "The hand has to press again.");
        Assert.AreEqual(0, escapes, "A dialog around it stays open.");
        app.PressKey(Key.Escape);
        Assert.AreEqual(1, escapes);
        Press(app, At(slider, .7));
        app.Send(new InputEvent { Kind = InputEventKind.PointerCanceled });
        Assert.AreEqual(.2, value.Value);
        Assert.AreEqual(0, commits);
    }

    [TestMethod]
    public void Keys_Step_AndAHeldKeyCommitsOnce()
    {
        var (value, commits) = (new State<double>(0), new List<double>());
        using var app = TestApplication.Show(new Slider(value) { Minimum = -1, Maximum = 1, Step = .1 }.OnCommitted(_ => commits.Add(value.Value)));
        app.PressKey(Key.Tab);
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Up });
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Up, IsRepeat = true });
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Up, IsRepeat = true });
        Assert.IsEmpty(commits);
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Up });
        app.PressKey(Key.Left);
        app.PressKey(Key.End);
        app.PressKey(Key.Up);
        app.PressKey(Key.PageDown);
        app.PressKey(Key.Home);
        CollectionAssert.AreEqual(new[] { .3, .2, 1, 0, -1 }, commits, "Each is a number as a person writes it, and End does not come twice.");
        app.Window.FlowDirection = FlowDirection.RightToLeft;
        app.Turn();
        app.PressKey(Key.Left);
        Assert.AreEqual(-.9, value.Value);
    }

    [TestMethod]
    public void DoubleClick_GoesToTheDefault()
    {
        var (value, commits) = (new State<double>(.9), new List<double>());
        using var app = TestApplication.Show(new Slider(value) { DefaultValue = .5 }.OnCommitted(_ => commits.Add(value.Value)));
        app.Find<Slider>().DoubleClick();
        Assert.AreEqual(.5, value.Value);
        Assert.AreEqual(.5, commits[^1]);
        Assert.IsFalse(app.Find<Slider>().Visual.IsPressed);
    }

    [TestMethod]
    [DataRow(8, 1)]
    [DataRow(-8, 0)]
    public void DoubleClick_StaysInTheRange(double defaultValue, double expected)
    {
        var value = new State<double>(.5);
        using var app = TestApplication.Show(new Slider(value) { DefaultValue = defaultValue });
        app.Find<Slider>().DoubleClick();
        Assert.AreEqual(expected, value.Value);
    }

    [TestMethod]
    public void AFinger_MovesTheCap_AndScrollsInTheOtherDirection()
    {
        var value = new State<double>(.5);
        var viewer = new ScrollViewer(new VStack(new Slider(value) { Width = 212, Margin = new InsetsF64(50, 30, 0, 0) }, new TextBlock("Below") { Height = 2000 }));
        using var app = TestApplication.Show(viewer);
        var slider = app.Find<Slider>();
        var start = At(slider, .5);
        Touch(app, start, start + new SizeF64(60, 0));
        Assert.AreEqual(.8, value.Value, .01);
        Assert.AreEqual(0, viewer.Offset.Y);
        value.Value = .5;
        app.Turn();
        Touch(app, At(slider, .2), At(slider, .2) - new SizeF64(0, 80));
        app.FinishMotion();
        Assert.AreEqual(.5, value.Value, "It was a finger that scrolls.");
        Assert.IsGreaterThan(20, viewer.Offset.Y);
    }

    [TestMethod]
    public void ATool_SetsAValue_AndNothingWrong()
    {
        var (value, commits) = (new State<double>(0), new List<bool>());
        using var app = TestApplication.Show(new Slider(value) { Minimum = -60, Maximum = 12, Step = .5, Format = static value => FormattableString.Invariant($"{value:0.0} dB"), Name = "Gain" }.OnCommitted(e => commits.Add(e.IsFromProgram)));
        var gain = app.Find(Role.Slider, "Gain");
        gain.Fill("-6.2");
        Assert.AreEqual(-6, value.Value);
        gain.Fill("1e300");
        Assert.AreEqual(12, value.Value);
        Assert.AreEqual("12.0 dB", gain.Node.Value);
        Assert.ThrowsExactly<TestFailedException>(() => gain.Fill("loud"));
        Assert.ThrowsExactly<TestFailedException>(() => gain.Fill("NaN"));
        Assert.AreEqual(12, value.Value);
        CollectionAssert.AreEqual(new[] { true, true }, commits);
    }

    [TestMethod]
    public void AValueThatFollowsAFunction_CannotBeMoved()
    {
        var load = new State<double>(.2);
        using var app = TestApplication.Show(new Slider { Name = "Load" }.Value(() => load.Value * 2));
        app.Find<Slider>().Click();
        app.PressKey(Key.Up);
        Assert.AreEqual(.4, app.Find<Slider>().Visual.Value);
        Assert.AreNotEqual(SemanticStates.None, app.Find(Role.Slider).States & SemanticStates.ReadOnly);
    }

    [TestMethod]
    [DataRow(0, 0, 0)]
    [DataRow(5, -5, 1)]
    [DataRow(double.NaN, 1, .1)]
    [DataRow(double.MinValue, double.MaxValue, 0)]
    [DataRow(double.NegativeInfinity, double.PositiveInfinity, 1)]
    [DataRow(0, 1, double.Epsilon)]
    [DataRow(0, 1, double.PositiveInfinity)]
    [DataRow(0, 1, -1)]
    public void ARangeThatMakesNoSense_IsNoError(double minimum, double maximum, double step)
    {
        using var app = TestApplication.Show(new Slider { Minimum = minimum, Maximum = maximum, Step = step, MarkDistance = step, DefaultValue = minimum, Width = 212 });
        var slider = app.Find<Slider>();
        foreach (var key in new[] { Key.Tab, Key.Up, Key.Down, Key.PageUp, Key.End, Key.Home })
        {
            app.PressKey(key);
        }

        slider.Click();
        slider.DragTo(new PointF64(5, 5));
        Assert.IsTrue(double.IsFinite(slider.Visual.Cap.Left));
        Assert.IsNotNull(slider.Capture());
    }

    [TestMethod]
    public void HotReload_KeepsWhatAPersonHasSet()
    {
        using var app = new TestApplication(static () => new Window("Settings") { Content = new Slider { Value = .1, Step = .1 } });
        app.PressKey(Key.Tab);
        app.PressKey(Key.Up);
        app.Run(() => HotReload.Reload(app.Application));
        Assert.AreEqual(.2, app.Find<Slider>().Visual.Value);
    }

    private static PointF64 At(TestNode<Slider> slider, double value) => new(slider.Bounds.Left + slider.Visual.GetPlace(value), slider.Bounds.Center.Y);

    private static void Press(TestApplication app, PointF64 position)
    {
        app.MovePointer(position);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = position, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
    }

    private static void Move(TestApplication app, PointF64 position) => app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = position, HeldButtons = PointerButtons.Left });

    private static void Release(TestApplication app, PointF64 position) => app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = position, Button = PointerButton.Left });

    private static void Touch(TestApplication app, PointF64 from, PointF64 to)
    {
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = from, PointerKind = PointerKind.Touch, PointerId = 7, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        const int steps = 10;
        for (var i = 1; i <= steps; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(16));
            app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(from.X + ((to.X - from.X) * i / steps), from.Y + ((to.Y - from.Y) * i / steps)), PointerKind = PointerKind.Touch, PointerId = 7, HeldButtons = PointerButtons.Left });
        }

        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = to, PointerKind = PointerKind.Touch, PointerId = 7, Button = PointerButton.Left });
    }
}

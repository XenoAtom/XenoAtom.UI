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

/// <summary>A number that somebody sets by turning a knob.</summary>
[TestClass]
public sealed class DialTests
{
    private static readonly ColorScale s_blend = ColorScale.Blend((0, ThemeColor.Chart1), (1, ThemeColor.Chart3));

    [TestMethod]
    public void Dial_KeepsTheContract()
    {
        var options = new ContractOptions { Change = static control => ((Dial)control).Value = 1 - ((Dial)control).Value };
        ControlContract.Verify(static probe => new Dial { Value = .3 }.OnCommitted(probe.Acted).Name("Gain"), options);
        ControlContract.Verify(static probe => new Dial { Value = .75, Step = .25, IsEndless = true, Kind = DialKind.Lights }.OnCommitted(probe.Acted).Name("Angle"), options);
        ControlContract.Verify(static probe => new Dial { Value = .75, FillFrom = .5, DefaultValue = .5, Kind = DialKind.Ring, ShowsValue = true }.OnCommitted(probe.Acted).Name("Balance"), options);
    }

    [TestMethod]
    public void Dial_LooksLikeTimbre() => StateSheet.Capture(static () => new Dial { Value = .62, DefaultValue = .5 }, new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States = [ControlState.Normal, ControlState.Hovered, ControlState.Pressed, ControlState.Focused, ControlState.Disabled],
    }).Verify();

    [TestMethod]
    public void Kinds_LookLikeTimbre() => StateSheet.Capture(
        static () => new VStack(
            new HStack(
                new Dial { Value = .3, Width = 24 },
                new Dial { Value = .3, Width = 24, Kind = DialKind.Ring },
                new Dial { Value = .3, Width = 24, Kind = DialKind.Lights },
                new Dial { Value = .3, FillFrom = .5, DefaultValue = .5, Color = ThemeColor.Chart5 },
                new Dial { Value = .1, IsEndless = true, MarkDistance = .125 },
                new Dial { Value = 4, Maximum = 7, Step = 1, Kind = DialKind.Lights, Width = 56, Color = ThemeColor.Chart6 }) { Spacing = 12 },
            new HStack(
                new Dial { Value = -12.5, Minimum = -60, Maximum = 12, DefaultValue = 0, MarkDistance = 6, ShowsValue = true, Width = 96 },
                new Dial { Value = .72, Kind = DialKind.Ring, ShowsValue = true, Format = static value => FormattableString.Invariant($"{value * 100:0} %"), Colors = s_blend, Width = 96 },
                new Dial { Value = .72, Kind = DialKind.Lights, Colors = s_blend, Width = 96 }) { Spacing = 12 }) { Spacing = 12 },
        new StateSheetOptions
        {
            Scale = 1,
            Densities = [Density.Regular],
            Themes = [Theme.Nocturne, Theme.Aubade, Theme.Marcato],
            Skins = [Skin.Default, new DraftSkin()],
            States = [ControlState.Normal],
        }).Verify();

    [TestMethod]
    public void Drag_GoesUpOrToTheRight_AndCommitsOnce()
    {
        var (value, commits) = (new State<double>(20), 0);
        using var app = TestApplication.Show(new Dial(value) { Maximum = 100, Margin = new InsetsF64(200) }.OnCommitted(e => commits += e.IsFromProgram ? 100 : 1));
        var dial = app.Find<Dial>();
        var start = dial.Bounds.Center + new SizeF64(-9, 7);
        Press(app, start);
        Assert.AreEqual(20, value.Value, "A press changes nothing.");
        Move(app, start + new SizeF64(0, -20));
        Assert.AreEqual(30, value.Value, 1e-9);
        Move(app, start + new SizeF64(40, -20));
        Assert.AreEqual(50, value.Value, 1e-9);
        Move(app, start + new SizeF64(40, 60));
        Assert.AreEqual(10, value.Value, 1e-9);

        // At the end the way back begins at once.
        Move(app, start + new SizeF64(40, 160));
        Assert.AreEqual(0, value.Value);
        Move(app, start + new SizeF64(40, 140));
        Assert.AreEqual(10, value.Value, 1e-9);
        Assert.AreEqual(0, commits);
        Release(app, start + new SizeF64(40, 140));
        Assert.AreEqual(1, commits);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(3)]
    [DataRow(7)]
    [DataRow(13)]
    public void ADragToAndFro_EndsExactlyWhereItsWayEnds(int step)
    {
        // Many small ways are as long as one large one. Otherwise the largest value is nearly reached, and the first one is another one when the hand is back.
        var value = new State<double>(0);
        using var app = TestApplication.Show(new Dial(value) { Maximum = 1000, Margin = new InsetsF64(300) });
        var start = app.Find<Dial>().Bounds.Center;
        Press(app, start);
        for (var round = 0; round < 3; round++)
        {
            Go(0, 200);
            Assert.AreEqual(1000, value.Value);
            Go(200, 0);
            Assert.AreEqual(0, value.Value);
        }

        Release(app, start);
        app.Run(() => value.Value = 370);
        Press(app, start);
        Go(0, 60);
        Go(60, -70);
        Go(-70, 0);
        Assert.AreEqual(370, value.Value);

        void Go(int from, int to)
        {
            for (var way = from; way != to; way = to > from ? Math.Min(to, way + step) : Math.Max(to, way - step))
            {
                Move(app, start + new SizeF64(way, 0));
            }

            Move(app, start + new SizeF64(to, 0));
        }
    }

    [TestMethod]
    public void Shift_GoesTenTimesAsFar_AlsoInTheMiddleOfADrag()
    {
        var value = new State<double>(50);
        using var app = TestApplication.Show(new Dial(value) { Maximum = 100, Margin = new InsetsF64(200) });
        var start = app.Find<Dial>().Bounds.Center;
        Press(app, start);
        Move(app, start - new SizeF64(0, 20));
        Assert.AreEqual(60, value.Value, 1e-9);
        Move(app, start - new SizeF64(0, 40), KeyModifiers.Shift);
        Assert.AreEqual(61, value.Value, 1e-9);
        Move(app, start - new SizeF64(0, 60));
        Assert.AreEqual(71, value.Value, 1e-9);
    }

    [TestMethod]
    public void ASlowHand_ReachesTheNextStep()
    {
        var (value, seen) = (new State<double>(0), new List<double>());
        using var app = TestApplication.Show(new Dial(value) { Maximum = 10, Step = 5, Margin = new InsetsF64(200) });
        var start = app.Find<Dial>().Bounds.Center;
        Press(app, start);
        for (var i = 1; i <= 100; i++)
        {
            Move(app, start - new SizeF64(0, i));
            if (seen is [] || seen[^1] != value.Value)
            {
                seen.Add(value.Value);
            }
        }

        CollectionAssert.AreEqual(new double[] { 0, 5 }, seen);
    }

    [TestMethod]
    public void OneWithoutAnEnd_FollowsThePointerAround()
    {
        var value = new State<double>(0);
        using var app = TestApplication.Show(new Dial(value) { Maximum = 360, IsEndless = true, Width = 100, Margin = new InsetsF64(100) });
        var center = app.Find<Dial>().Bounds.Center;

        // A press on the mark leaves it, and one elsewhere brings it there.
        Press(app, center + new SizeF64(3, -40));
        Assert.AreEqual(0, value.Value);
        Release(app, center + new SizeF64(3, -40));
        Press(app, center + new SizeF64(40, 0));
        Assert.AreEqual(90, value.Value, 1e-6);
        Move(app, center + new SizeF64(0, 40));
        Assert.AreEqual(180, value.Value, 1e-6);
        Move(app, center + new SizeF64(-40, 0));
        Move(app, center + new SizeF64(-1, -40));
        Assert.AreEqual(358.57, value.Value, .01);

        // Over the top it begins again, in both directions.
        Move(app, center + new SizeF64(1, -40));
        Assert.AreEqual(1.43, value.Value, .01);
        Move(app, center + new SizeF64(-1, -40));
        Assert.AreEqual(358.57, value.Value, .01);
    }

    [TestMethod]
    public void Keys_GoAroundWithoutAnEnd_AndStopAtOneWithIt()
    {
        var value = new State<double>(330);
        var dial = new Dial(value) { Maximum = 360, IsEndless = true, Step = 45 };
        using var app = TestApplication.Show(dial);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Up);
        Assert.AreEqual(0, value.Value, "360 is the same as 0.");
        app.PressKey(Key.Left);
        Assert.AreEqual(315, value.Value);
        app.PressKey(Key.Home);
        Assert.AreEqual(0, value.Value);
        app.PressKey(Key.End);
        Assert.AreEqual(315, value.Value, "The last one before it begins again.");
        app.Run(() => dial.IsEndless = false);
        app.PressKey(Key.PageUp);
        app.PressKey(Key.Up);
        Assert.AreEqual(360, value.Value);

        // A turn to the right is more, wherever the text begins.
        app.Window.FlowDirection = FlowDirection.RightToLeft;
        app.Turn();
        app.PressKey(Key.Left);
        Assert.AreEqual(315, value.Value);
    }

    [TestMethod]
    public void ShiftWithAnArrow_IsAFineStep()
    {
        var (dial, slider) = (new State<double>(.5), new State<double>(.5));
        using var app = TestApplication.Show(new VStack(new Dial(dial), new Slider(slider), new Slider { Step = .1 }));
        app.PressKey(Key.Tab);
        app.PressKey(Key.Up, KeyModifiers.Shift);
        Assert.AreEqual(.501, dial.Value, 1e-9);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Down, KeyModifiers.Shift);
        Assert.AreEqual(.499, slider.Value, 1e-9);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Up, KeyModifiers.Shift);
        Assert.AreEqual(.1, app.FindAll<Slider>()[1].Visual.Value, 1e-9, "Between two steps there is nothing.");
    }

    [TestMethod]
    public void Escape_AndACanceledPointer_GoBack()
    {
        var (value, commits) = (new State<double>(.2), 0);
        using var app = TestApplication.Show(new Dial(value) { Margin = new InsetsF64(200) }.OnCommitted(_ => commits++));
        var center = app.Find<Dial>().Bounds.Center;
        Press(app, center);
        Move(app, center - new SizeF64(0, 50));
        Assert.AreEqual(.45, value.Value, 1e-9);
        app.PressKey(Key.Escape);
        Assert.AreEqual(.2, value.Value);
        Release(app, center);
        Press(app, center);
        Move(app, center - new SizeF64(0, 50));
        app.Send(new InputEvent { Kind = InputEventKind.PointerCanceled });
        Assert.AreEqual(.2, value.Value);
        Assert.AreEqual(0, commits);
    }

    [TestMethod]
    public void DoubleClick_GoesToTheDefault()
    {
        var (value, commits) = (new State<double>(.9), new List<double>());
        using var app = TestApplication.Show(new Dial(value) { DefaultValue = .5 }.OnCommitted(_ => commits.Add(value.Value)));
        app.Find<Dial>().DoubleClick();
        Assert.AreEqual(.5, value.Value);
        CollectionAssert.AreEqual(new[] { .5 }, commits);
    }

    [TestMethod]
    public void AFinger_TurnsUpAndDown_AndScrollsToTheSide()
    {
        var value = new State<double>(.5);
        using var app = TestApplication.Show(new Dial(value) { Margin = new InsetsF64(200) }, new TestOptions { HasMotion = true });
        Assert.AreEqual(DragDirections.Vertical, app.Find<Dial>().Visual.TouchDrag);
        var center = app.Find<Dial>().Bounds.Center;
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = center, PointerKind = PointerKind.Touch, PointerId = 7, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        for (var i = 1; i <= 10; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(16));
            app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = center - new SizeF64(0, 5 * i), PointerKind = PointerKind.Touch, PointerId = 7, HeldButtons = PointerButtons.Left });
        }

        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = center - new SizeF64(0, 50), PointerKind = PointerKind.Touch, PointerId = 7, Button = PointerButton.Left });
        Assert.AreEqual(.75, value.Value, .001);
    }

    [TestMethod]
    public void ATool_SetsAValue_AndAScreenReaderSaysIt()
    {
        var value = new State<double>(0);
        using var app = TestApplication.Show(new Dial(value) { Name = "Gain", Minimum = -60, Maximum = 12, Step = .5, Format = static value => FormattableString.Invariant($"{value:0.0} dB") });
        var gain = app.Find(Role.Slider, "Gain");
        gain.Fill("-6.2");
        Assert.AreEqual(-6, value.Value);
        Assert.AreEqual("-6.0 dB", gain.Node.Value);
        Assert.AreEqual(new SemanticRange(-6, -60, 12, .5), gain.Node.Range);
    }

    [TestMethod]
    public void TheHand_IsFollowedInTheNextFrame()
    {
        using var app = TestApplication.Show(new Dial { Kind = DialKind.Ring, Margin = new InsetsF64(200) }, new TestOptions { HasMotion = true });
        var center = app.Find<Dial>().Bounds.Center;
        Press(app, center);
        app.FinishMotion();
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = center - new SizeF64(0, 50), HeldButtons = PointerButtons.Left });
        app.Advance(TimeSpan.FromMilliseconds(17));
        var first = app.Capture();
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsTrue(first.Pixels.SequenceEqual(app.Capture().Pixels), "Nothing moves by itself.");
    }

    [TestMethod]
    [DoNotParallelize]
    public void ADrag_AllocatesNothing()
    {
        foreach (var kind in Enum.GetValues<DialKind>())
        {
            var value = new State<double>(.5);
            using var app = TestApplication.Show(new Dial(value) { Kind = kind, Width = 96, ShowsValue = true, MarkDistance = .1, Colors = s_blend, Margin = new InsetsF64(100) }, new TestOptions { HasMotion = true });
            var (center, step) = (app.Find<Dial>().Bounds.Center, 0);
            Press(app, center);
            Drag();
            Drag();
            Assert.AreEqual(0, app.Allocations(Drag), $"{kind}");

            void Drag()
            {
                for (var i = 0; i < 100; i++)
                {
                    app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = center + new SizeF64(0, 60 * Math.Sin(++step / 10d)), HeldButtons = PointerButtons.Left });
                    app.Advance(TimeSpan.FromMilliseconds(17));
                }
            }
        }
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
        foreach (var kind in Enum.GetValues<DialKind>())
        {
            foreach (var isEndless in new[] { false, true })
            {
                using var app = TestApplication.Show(new Dial { Kind = kind, IsEndless = isEndless, Minimum = minimum, Maximum = maximum, Step = step, MarkDistance = step, DefaultValue = minimum, FillFrom = maximum, ShowsValue = true, Colors = s_blend });
                var dial = app.Find<Dial>();
                foreach (var key in new[] { Key.Tab, Key.Up, Key.Down, Key.PageUp, Key.End, Key.Home })
                {
                    app.PressKey(key);
                }

                dial.Click();
                dial.DragTo(new PointF64(5, 5));
                Assert.IsNotNull(dial.Capture());
            }
        }
    }

    [TestMethod]
    public void HotReload_KeepsWhatAPersonHasSet()
    {
        using var app = new TestApplication(static () => new Window("Settings") { Content = new Dial { Value = .1, Step = .1 } });
        app.PressKey(Key.Tab);
        app.PressKey(Key.Up);
        app.Run(() => HotReload.Reload(app.Application));
        Assert.AreEqual(.2, app.Find<Dial>().Visual.Value);
    }

    [TestMethod]
    [DataRow(370, 0, 360, 10)]
    [DataRow(-10, 0, 360, 350)]
    [DataRow(360, 0, 360, 0)]
    [DataRow(-190, -180, 180, 170)]
    [DataRow(double.NaN, 0, 360, 0)]
    [DataRow(double.PositiveInfinity, 0, 360, 0)]
    [DataRow(-1e-300, 0, 360, 0)]
    [DataRow(5, 1, 1, 1)]
    public void Wrap_BringsANumberIntoTheTurn(double value, double minimum, double maximum, double expected) => Assert.AreEqual(expected, RangeMath.Wrap(value, minimum, maximum), 1e-9);

    private static void Press(TestApplication app, PointF64 position)
    {
        app.MovePointer(position);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = position, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
    }

    private static void Move(TestApplication app, PointF64 position, KeyModifiers modifiers = KeyModifiers.None)
        => app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = position, HeldButtons = PointerButtons.Left, Modifiers = modifiers });

    private static void Release(TestApplication app, PointF64 position) => app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = position, Button = PointerButton.Left });
}

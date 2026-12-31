// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Scales that are not linear, marks at chosen values, and a dial whose value something else moves.</summary>
[TestClass]
public sealed class ValueScaleTests
{
    private static readonly ValueMarks s_waves = ValueMarks.Named((0, "Sine"), (1, "Triangle"), (2, "Saw"), (3, "Square"), (4, "Noise"));

    private static readonly ValueMarks s_decades = ValueMarks.Named((20, "20"), (200, "200"), (2_000, "2k"), (20_000, "20k"));

    [TestMethod]
    [DoNotParallelize]
    public void ADragWithNamesAndModulation_AllocatesNothing()
    {
        var (value, live) = (new State<double>(640), new State<double>(900));
        var gauge = new Gauge { Kind = GaugeKind.Needle, Minimum = 20, Maximum = 20_000, Scale = ValueScale.Logarithmic, Marks = ValueMarks.At(20, 200, 2_000, 20_000), Width = 200 }.Value(value);
        var dial = new Dial(value) { Minimum = 20, Maximum = 20_000, Scale = ValueScale.Logarithmic, Modulation = .3, Marks = ValueMarks.Named((20, "20"), (200, "200"), (2_000, "2k"), (20_000, "20k")) }.LiveValue(live);
        using var app = TestApplication.Show(new VStack(dial, new Slider(value) { Minimum = 20, Maximum = 20_000, Scale = ValueScale.Power(2), Color = ThemeColor.Chart2 }, gauge) { Margin = new InsetsF64(100) });
        var (center, step) = (app.Find<Dial>().Bounds.Center, 0);
        Action change = () => live.Value = 700 + (step % 50);
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = center });
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = center, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        Drag();
        Drag();
        var before = value.Value;
        Assert.AreEqual(0, app.Allocations(Drag));
        Assert.AreNotEqual(before, value.Value);

        void Drag()
        {
            for (var i = 0; i < 100; i++)
            {
                app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = center + new SizeF64(0, 60 * Math.Sin(++step / 10d)), HeldButtons = PointerButtons.Left });
                app.Run(change);
                app.Advance(TimeSpan.FromMilliseconds(17));
            }
        }
    }

    [TestMethod]
    [DataRow(1, true)]
    [DataRow(2, false)]
    public void NamesThatDoNotFit_AreNotThere_AndTheKnobHasTheRoom(double textScale, bool hasNames)
    {
        var dial = new Dial { Maximum = 4, Step = 1, Value = 2, Width = 150, Marks = ValueMarks.Named((0, "Sine"), (1, "Triangle"), (2, "Saw"), (3, "Square"), (4, "Noise")) };
        using var app = new TestApplication(() => new Window("Test") { Content = dial });
        app.Run(() => app.Window.Use(Theme.Nocturne with { TextScale = textScale }));
        var place = DialShape.GetPlace(dial, dial.Bounds);
        Assert.AreEqual(hasNames, DialShape.ShowsNames(dial, dial.Bounds));
        Assert.AreEqual(150, dial.Size.Width);
        Assert.IsGreaterThan(hasNames ? 10 : 60, place.Radius);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public void WithoutAWidth_ADialHasTheRoomForItsNames(double textScale)
    {
        var dial = new Dial { Maximum = 1, Step = 1, Marks = ValueMarks.Named((0, "Sine"), (1, "Triangle")) };
        using var app = new TestApplication(() => new Window("Test") { Content = new HStack(dial) { VerticalAlignment = VerticalAlignment.Top } });
        app.Run(() => app.Window.Use(Theme.Nocturne with { TextScale = textScale }));
        app.Window.Resize(new SizeF64(600, 400));
        var place = DialShape.GetPlace(dial, dial.Bounds);
        Assert.IsTrue(DialShape.ShowsNames(dial, dial.Bounds));
        Assert.IsGreaterThan(16, place.Radius);
        var name = DialShape.GetNamePlace(dial, dial.Bounds, place.GetAngle(1), "Triangle");
        Assert.IsLessThanOrEqualTo(dial.Size.Width + 1, name.Right);
    }

    [TestMethod]
    public void Scale_GoesThereAndBack()
    {
        foreach (var (scale, minimum, maximum) in new[]
        {
            (ValueScale.Linear, -5d, 20d), (ValueScale.Logarithmic, 20, 20_000), (ValueScale.Logarithmic, -1, 1), (ValueScale.Decibels, -60, 6), (ValueScale.Decibels, -1e6, 0), (ValueScale.Power(3), 0, 10), (ValueScale.Power(.5), -1, 1),
        })
        {
            var last = double.NegativeInfinity;
            for (var i = 0; i <= 20; i++)
            {
                var value = scale.GetValue(i / 20d, minimum, maximum);
                Assert.IsGreaterThanOrEqualTo(last, value);
                Assert.IsTrue(value >= minimum - 1e-9 && value <= maximum + 1e-9, $"{value}");
                Assert.AreEqual(i / 20d, scale.GetFraction(value, minimum, maximum), 1e-6);
                last = value;
            }
        }

        Assert.AreEqual(1 / 3d, ValueScale.Logarithmic.GetFraction(200, 20, 20_000), 1e-9);
        Assert.AreEqual(2.5, ValueScale.Power(2).GetValue(.5, 0, 10), 1e-9);
        Assert.IsGreaterThan(.65, ValueScale.Decibels.GetFraction(0, -60, 6));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => ValueScale.Power(0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => ValueScale.Power(double.PositiveInfinity));
    }

    [TestMethod]
    public void FourControls_HaveTheSamePlaces()
    {
        Assert.AreEqual(.5, new Meter { Minimum = 1, Maximum = 100, Scale = ValueScale.Logarithmic, Value = 10 }.Fraction, 1e-9);
        Assert.AreEqual(.5, new Gauge { Minimum = 1, Maximum = 100, Scale = ValueScale.Logarithmic, Value = 10 }.Fraction, 1e-9);
        Assert.AreEqual(.5, new Dial { Minimum = 1, Maximum = 100, Scale = ValueScale.Logarithmic, Value = 10 }.Fraction, 1e-9);
        using var app = TestApplication.Show(new Slider { Minimum = 1, Maximum = 100, Scale = ValueScale.Logarithmic, Value = 10, Width = 200 });
        Assert.AreEqual(100, app.Find<Slider>().Visual.GetPlace(10), 1e-6);

        // An angle has no other scale.
        Assert.AreEqual(.25, new Dial { Maximum = 360, IsEndless = true, Scale = ValueScale.Power(2), Value = 90 }.Fraction);
    }

    [TestMethod]
    public void Hand_MovesEvenlyOverTheArc()
    {
        var cutoff = new State<double>(20);
        using var app = TestApplication.Show(new Dial(cutoff) { Minimum = 20, Maximum = 20_000, Scale = ValueScale.Logarithmic, Margin = new InsetsF64(200) });
        var start = app.Find<Dial>().Bounds.Center;
        Send(app, InputEventKind.PointerPressed, start);
        Send(app, InputEventKind.PointerMoved, new PointF64(start.X, start.Y - (Dial.WholeWay / 3)));
        Assert.AreEqual(200, cutoff.Value, .01);
        Send(app, InputEventKind.PointerMoved, new PointF64(start.X, start.Y - (Dial.WholeWay * 2 / 3)));
        Assert.AreEqual(2_000, cutoff.Value, .1);
    }

    [TestMethod]
    public void Hand_StopsAtStepsOnEachScale()
    {
        var cutoff = new State<double>(1);
        using var app = TestApplication.Show(new Slider(cutoff) { Minimum = 1, Maximum = 100, Step = 1, Scale = ValueScale.Logarithmic, Width = 200 });
        var slider = app.Find<Slider>();
        slider.Click();
        Assert.AreEqual(10, cutoff.Value);
    }

    [TestMethod]
    public void Keys_GoAPartOfTheWay_ToNumbersThatCanBeRead()
    {
        var cutoff = new State<double>(1_000);
        using var app = TestApplication.Show(new Dial(cutoff) { Minimum = 20, Maximum = 20_000, Scale = ValueScale.Logarithmic });
        app.Find<Dial>().Focus();
        Press(Key.Up, 1_070);
        Press(Key.Down, 1_000);
        Press(Key.PageUp, 2_000);
        Press(Key.Home, 20);
        Press(Key.Up, 21);
        Press(Key.End, 20_000);
        app.PressKey(Key.Down);
        Assert.IsLessThan(20_000, cutoff.Value);

        // Each step goes on, also a fine one, from end to end.
        app.PressKey(Key.Home);
        for (var (i, last) = (0, cutoff.Value); cutoff.Value < 20_000; i++, last = cutoff.Value)
        {
            app.PressKey(Key.Up, KeyModifiers.Shift);
            Assert.IsTrue(cutoff.Value > last && i < 1_500, $"{last} {cutoff.Value}");
        }

        void Press(Key key, double expected)
        {
            app.PressKey(key);
            Assert.AreEqual(expected, cutoff.Value);
        }
    }

    [TestMethod]
    public void Keys_OfAStep_GoOneStep()
    {
        var value = new State<double>(5);
        using var app = TestApplication.Show(new Slider(value) { Minimum = 1, Maximum = 100, Step = 1, Scale = ValueScale.Logarithmic });
        app.Find<Slider>().Focus();
        app.PressKey(Key.Right);
        Assert.AreEqual(6, value.Value);
    }

    [TestMethod]
    public void ScaleOfAnApp_CannotBreakAControl()
    {
        foreach (var answer in new[] { double.NaN, double.PositiveInfinity, -3, 7 })
        {
            var value = new State<double>(.5);
            using var app = TestApplication.Show(new VStack(
                new Dial(value) { Scale = new WrongScale(answer), MarkDistance = .1, ShowsValue = true, Width = 80 },
                new Slider(value) { Scale = new WrongScale(answer), MarkDistance = .1 },
                new Meter { Scale = new WrongScale(answer), CautionFrom = .5, Colors = ColorScale.Blend((0, ThemeColor.Ok), (1, ThemeColor.Fault)) }.Value(() => value.Value),
                new Gauge { Scale = new WrongScale(answer), CautionFrom = .5, MarkDistance = .1 }.Value(() => value.Value)));
            app.Find<Dial>().Focus();
            app.PressKey(Key.Up);
            Assert.IsTrue(value.Value is >= 0 and <= 1);
        }
    }

    [TestMethod]
    public void Marks_AreInOrder()
    {
        Assert.ThrowsExactly<ArgumentException>(static () => ValueMarks.At(1, 1));
        Assert.ThrowsExactly<ArgumentException>(static () => ValueMarks.At(double.NaN));
        Assert.ThrowsExactly<ArgumentException>(static () => ValueMarks.Named((2, "B"), (1, "A")));
        Assert.AreEqual(("Saw", null), (s_waves.All[2].Name, ValueMarks.At(1).All[0].Name));
    }

    [TestMethod]
    public void ScreenReader_SaysTheNameOfAMark()
    {
        var wave = new State<double>(1);
        using var app = TestApplication.Show(new Dial(wave) { Name = "Wave", Maximum = 4, Step = 1, Marks = s_waves });
        Assert.AreEqual("Triangle", app.Find<Dial>().Value);
        app.Find<Dial>().Focus();
        app.PressKey(Key.Up);
        Assert.AreEqual("Saw", app.Find<Dial>().Value);
    }

    /// <summary>All names have room, whether the size comes from the names or is set.</summary>
    [TestMethod]
    [DataRow(double.NaN, double.NaN)]
    [DataRow(160, double.NaN)]
    [DataRow(double.NaN, 100)]
    [DataRow(200, 90)]
    [DataRow(40, 40)]
    public void Names_AreInTheDial(double width, double height)
    {
        using var app = TestApplication.Show(new HStack(new Dial { Maximum = 4, Step = 1, Marks = s_waves, Width = width, Height = height, HorizontalAlignment = HorizontalAlignment.Start, VerticalAlignment = VerticalAlignment.Top }));
        var dial = app.Find<Dial>().Visual;
        var place = DialShape.GetPlace(dial, new RectF64(0, 0, dial.Size.Width, dial.Size.Height));
        Assert.IsGreaterThan(0, place.Radius);
        Assert.IsLessThanOrEqualTo(Math.Min(dial.Size.Width, dial.Size.Height) / 2, place.Radius);
        if (width is 40)
        {
            return;
        }

        foreach (var (value, text) in s_waves.All)
        {
            var name = DialShape.GetNamePlace(dial, new RectF64(0, 0, dial.Size.Width, dial.Size.Height), place.GetAngle(dial.GetFraction(value)), text!);
            Assert.IsTrue(name.Left >= -.01 && name.Top >= -.01 && name.Right <= dial.Size.Width + .01 && name.Bottom <= dial.Size.Height + .01, $"{name} in {dial.Size}");
            Assert.IsGreaterThan(place.Radius, new[] { name.Left, name.Right }.Min(x => double.Hypot(x - place.Center.X, Math.Clamp(place.Center.Y, name.Top, name.Bottom) - place.Center.Y)));
        }
    }

    [TestMethod]
    public void Modulation_KeepsTheSizeOfTheKnob()
    {
        var dial = new Dial { Value = .5, Modulation = 0, Width = 64 };
        using var app = TestApplication.Show(dial);
        var place = DialShape.GetPlace(dial, dial.Bounds);
        (dial.Modulation, dial.LiveValue) = (-.4, .3);
        Assert.AreEqual(place, DialShape.GetPlace(dial, dial.Bounds));
    }

    [TestMethod]
    public void Scales_LookLikeTimbre() => StateSheet.Capture(
        static () => new VStack(
            new HStack(
                new Dial { Maximum = 4, Step = 1, Value = 2, Marks = s_waves },
                new Dial { Minimum = 20, Maximum = 20_000, Value = 2_400, Scale = ValueScale.Logarithmic, Marks = s_decades, Modulation = .2, LiveValue = 5_000 },
                new Dial { Value = .6, Modulation = -.35, LiveValue = .4, Color = ThemeColor.Chart5, Width = 64 },
                new Dial { Value = .6, Modulation = .8, LiveValue = .7, Kind = DialKind.Ring, Width = 64 },
                new Dial { Value = 45, Maximum = 360, IsEndless = true, Marks = ValueMarks.Named((0, "N"), (90, "E"), (180, "S"), (270, "W")) }) { Spacing = 20 },
            new HStack(
                new Gauge { Minimum = -60, Maximum = 6, Value = -8, Unit = "dB", Scale = ValueScale.Decibels, Marks = ValueMarks.At(-60, -30, -20, -12, -6, 0, 6), FaultFrom = 0, Width = 160 },
                new Gauge { Minimum = 20, Maximum = 20_000, Value = 440, Unit = "Hz", Scale = ValueScale.Logarithmic, Marks = s_decades, Kind = GaugeKind.Band, Width = 160 },
                new Gauge { Minimum = -20, Maximum = 3, Value = -4, Unit = "VU", Scale = ValueScale.Decibels, Marks = ValueMarks.At(-20, -10, -7, -5, -3, 0, 3), FaultFrom = 0, Kind = GaugeKind.Needle, Arc = GaugeArc.Flat, Width = 200 }) { Spacing = 20 },
            new Slider { Minimum = 20, Maximum = 20_000, Value = 440, Scale = ValueScale.Logarithmic, Marks = ValueMarks.At(20, 50, 100, 200, 500, 1_000, 2_000, 5_000, 10_000, 20_000), Width = 300 },
            new Meter { Minimum = -60, Maximum = 6, Value = -4, Scale = ValueScale.Decibels, Colors = ColorScale.Zones((-60, ThemeColor.Ok), (-12, ThemeColor.Caution), (0, ThemeColor.Fault)), Width = 300 }) { Spacing = 16 },
        new StateSheetOptions
        {
            Scale = 1,
            Densities = [Density.Regular],
            Themes = [Theme.Nocturne, Theme.Aubade, Theme.Marcato],
            Skins = [Skin.Default, new DraftSkin()],
            States = [ControlState.Normal],
        }).Verify();

    [TestMethod]
    public void NewParts_KeepTheContract()
    {
        var options = new ContractOptions { Change = static control => ((Dial)control).Value = 1 - ((Dial)control).Value };
        ControlContract.Verify(static probe => new Dial { Value = .3, Scale = ValueScale.Power(2), Modulation = .4, LiveValue = .5, Marks = ValueMarks.Named((0, "Low"), (1, "High")) }.OnCommitted(probe.Acted).Name("Depth"), options);
    }

    private static void Send(TestApplication app, InputEventKind kind, PointF64 position)
        => app.Send(new InputEvent { Kind = kind, Position = position, Button = kind == InputEventKind.PointerPressed ? PointerButton.Left : default, HeldButtons = PointerButtons.Left });

    private sealed class WrongScale(double answer) : ValueScale
    {
        protected internal override double GetFraction(double value, double minimum, double maximum) => answer;

        protected internal override double GetValue(double fraction, double minimum, double maximum) => answer;
    }
}

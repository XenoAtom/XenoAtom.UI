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

/// <summary>Gauges and dials at the edges: ranges, steps, sizes and names that few apps have.</summary>
[TestClass]
public sealed class GaugeEdgeTests
{
    [TestMethod]
    [DataRow(GaugeArc.ThreeQuarters, GaugeKind.Marks)]
    [DataRow(GaugeArc.Half, GaugeKind.Needle)]
    public void VerySmallTexts_AreNoError(GaugeArc arc, GaugeKind kind)
    {
        var gauge = new Gauge { Name = "CPU", ShowsName = true, Width = 160, Value = .5, Arc = arc, Kind = kind };
        using var app = TestApplication.Show(gauge);
        app.Run(() => app.Window.Use(Theme.Nocturne with { TextScale = .5 }));
        Assert.AreEqual(160, gauge.Size.Width);
        _ = app.Capture();
    }

    [TestMethod]
    [DataRow(GaugeKind.Marks)]
    [DataRow(GaugeKind.Band)]
    [DataRow(GaugeKind.Needle)]
    public void AnInheritedColor_IsTheOneOfTheText(GaugeKind kind)
    {
        using var app = TestApplication.Show(new HStack(
            new Gauge { Name = "A", Kind = kind, Value = .4, Color = ThemeColor.Inherited },
            new Meter { Name = "B", Value = .4, Color = ThemeColor.Inherited, Width = 80 },
            new Dial { Name = "C", Value = .4, Colors = ColorScale.Zones((0, ThemeColor.Inherited), (.2, ThemeColor.Chart1)) }));
        _ = app.Capture();
        app.Run(() => app.Window.Use(new DraftSkin()));
        _ = app.Capture();
    }

    [TestMethod]
    [DataRow(1d, 1d)]
    [DataRow(5d, 1d)]
    [DataRow(1d, double.NaN)]
    public void WithoutARange_AScaleIsNotAsked(double minimum, double maximum)
    {
        using var app = TestApplication.Show(new HStack(
            new Dial { Name = "A", Minimum = minimum, Maximum = maximum, Value = 1, Scale = new StrictScale() },
            new Gauge { Name = "B", Minimum = minimum, Maximum = maximum, Value = 1, Scale = new StrictScale(), MarkDistance = .1 }));
        Assert.AreEqual(0, app.Find(Role.Slider, "A").Node.Range!.Value.Step);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Up);
        _ = app.Capture();
    }

    [TestMethod]
    public void AnUnevenStep_GoesAroundThroughAllValues()
    {
        var dial = new Dial { Name = "Angle", Maximum = 10, Step = 3, IsEndless = true, DefaultValue = 10 };
        using var app = TestApplication.Show(dial);
        app.PressKey(Key.Tab);
        AssertKeys(Key.Right, 3, 6, 9, 0, 3);
        AssertKeys(Key.Left, 0, 9, 6, 3, 0);
        AssertKeys(Key.End, 9);
        AssertKeys(Key.Home, 0);

        // Ten steps are two turns and two steps.
        AssertKeys(Key.PageUp, 6);
        var node = app.Find(Role.Slider, "Angle");
        app.Run(() => dial.Value = 9);
        node.Increase();
        Assert.AreEqual(0, dial.Value);

        // From 9 it is .9, and to the start only .1.
        node.Fill("9.9");
        Assert.AreEqual(0, dial.Value);
        node.Fill("9.2");
        Assert.AreEqual(9, dial.Value);
        app.Find<Dial>().DoubleClick();
        Assert.AreEqual(0, dial.Value);

        void AssertKeys(Key key, params ReadOnlySpan<double> values)
        {
            foreach (var value in values)
            {
                app.PressKey(key);
                Assert.AreEqual(value, dial.Value, key.ToString());
            }
        }
    }

    [TestMethod]
    [DataRow(1e-200, 1e200, 0, 1d)]
    [DataRow(0d, 1e-18, 1, 5e-19)]
    [DataRow(-1e308, 1e308, 2, -5e307)]
    [DataRow(-1e308, 1e308, 0, 0d)]
    [DataRow(20d, 20_000d, 0, 632.4555320336759)]
    public void AHugeOrTinyRange_KeepsItsPlaces(double minimum, double maximum, int scale, double middle)
    {
        var range = new ScaledRange(minimum, maximum, scale switch { 0 => ValueScale.Logarithmic, 1 => ValueScale.Decibels, _ => ValueScale.Power(2) });
        Assert.AreEqual(1, range.GetFraction(maximum));
        Assert.AreEqual(middle, range.GetValue(.5), Math.Max(Math.Abs(middle), maximum / 10) * 1e-6);
        Assert.AreEqual(.5, range.GetFraction(middle), 1e-6);
        Assert.IsTrue(range.GetFraction(range.GetNext(maximum, -.01)) is > .97 and < 1, $"{range.GetNext(maximum, -.01)}");
        Assert.IsTrue(range.GetFraction(range.GetNext(minimum, .01)) is > 0 and < .03, $"{range.GetNext(minimum, .01)}");
    }

    [TestMethod]
    public void AZoneAboveTheRange_IsNotSeen()
    {
        var colors = ColorScale.Zones((1, ThemeColor.Ok), (200, ThemeColor.Fault));
        foreach (var scale in new[] { ValueScale.Linear, ValueScale.Logarithmic })
        {
            Assert.AreEqual(ThemeColor.Ok, LevelShape.GetColor(colors, Theme.Nocturne, 1, new ScaledRange(1, 100, scale)));
            Assert.AreEqual(ThemeColor.Fault, LevelShape.GetColor(colors, Theme.Nocturne, 1, new ScaledRange(1, 200, scale)));
        }
    }

    [TestMethod]
    public void AnotherShape_IsNoStepOfTheValue()
    {
        var gauge = new Gauge { Kind = GaugeKind.Band, Width = 100, Height = 100, Value = .5 };
        using var app = TestApplication.Show(gauge, new TestOptions { HasMotion = true });
        app.FinishMotion();
        app.Run(() => gauge.Target = .8);
        app.Advance(TimeSpan.FromMilliseconds(30));
        var place = GaugeShape.GetPlace(gauge, gauge.Bounds);
        var ends = 0;
        foreach (var (group, sides) in GetSectors(app, gauge))
        {
            if (group.Part == 1)
            {
                ends++;
                Assert.AreEqual(.5, ((sides.Y / (place.Radius + 17)) - place.Start) / place.Sweep, 1e-6);
            }
        }

        Assert.AreEqual(1, ends);
    }

    [TestMethod]
    public void AFingerThatOnlyTaps_BringsTheMarkThere()
    {
        var dial = new Dial { Maximum = 360, IsEndless = true, Width = 100 };
        using var app = TestApplication.Show(dial);
        var target = app.Find<Dial>().Bounds.Center + new SizeF64(40, 0);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = target, PointerKind = PointerKind.Touch, PointerId = 7, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        Assert.AreEqual(0, dial.Value);
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = target, PointerKind = PointerKind.Touch, PointerId = 7, Button = PointerButton.Left });
        Assert.AreEqual(90, dial.Value, 1e-6);
    }

    [TestMethod]
    public void TheLiveDot_GoesTheShorterWay()
    {
        var dial = new Dial { IsEndless = true, Maximum = 360, LiveValue = 359, Width = 100 };
        using var app = TestApplication.Show(dial, new TestOptions { HasMotion = true });
        app.Advance(TimeSpan.FromSeconds(1));
        for (var turn = 0; turn < 3; turn++)
        {
            app.Run(() => dial.LiveValue = 1);
            AssertNearTheTop();
            app.Run(() => dial.LiveValue = 359);
            AssertNearTheTop();
        }

        void AssertNearTheTop()
        {
            var radius = DialShape.GetPlace(dial, dial.Bounds).Radius + 3.25;
            for (var i = 0; i < 6; i++)
            {
                app.Advance(TimeSpan.FromMilliseconds(30));
                var (_, sides) = GetSectors(app, dial).Single();
                Assert.AreEqual(0, Math.IEEERemainder((sides.X / radius) + (Math.PI / 2), Math.Tau), 2 * Math.PI / 180);
            }
        }
    }

    [TestMethod]
    public void Names_AreInTheDialAndApart_OrNotThere()
    {
        var wide = new Dial { Width = 50, Marks = ValueMarks.Named((.5, "Triangle oscillator")) };
        var near = new Dial { Width = 160, Marks = ValueMarks.Named((0, "Off"), (.49, "Alpha"), (.51, "Bravo"), (1, "On")) };
        using var app = TestApplication.Show(new HStack(wide, near));
        Assert.IsFalse(DialShape.ShowsNames(wide, wide.Bounds));
        Assert.IsTrue(DialShape.ShowsNames(near, near.Bounds));
        var before = app.Capture().Pixels.ToArray();

        // Only the name of the second one is not there: its mark is.
        app.Run(() => near.Marks = ValueMarks.Named((0, "Off"), (.49, "Alpha"), (.51, "Alpha"), (1, "On")));
        CollectionAssert.AreEqual(before, app.Capture().Pixels.ToArray());
    }

    [TestMethod]
    [DataRow(34)]
    [DataRow(40)]
    [DataRow(43)]
    [DataRow(44)]
    [DataRow(60)]
    public void ATarget_IsDrawnInTheGauge(int size)
    {
        var gauge = new Gauge { Width = size, Height = size, Arc = GaugeArc.Ring, Value = .2, Target = .5, Margin = new InsetsF64(30) };
        using var app = TestApplication.Show(gauge);
        app.FinishMotion();
        var bounds = app.Find<Gauge>().Bounds;
        var with = app.Capture();
        var before = with.Pixels.ToArray();
        app.Run(() => gauge.IsVisible = false);
        app.FinishMotion();
        var after = app.Capture();
        for (var i = 0; i < before.Length; i++)
        {
            if (after.Pixels[i] != before[i])
            {
                Assert.IsTrue(i / after.Stride < bounds.Bottom + 1, $"Line {i / after.Stride} is below {bounds}.");
            }
        }
    }

    [TestMethod]
    public void AnotherFormat_IsDrawn()
    {
        var dial = new Dial { Name = "Gain", Value = .5, Width = 180, ShowsValue = true, Format = static _ => "A" };
        using var app = TestApplication.Show(dial);
        var before = app.Capture().Pixels.ToArray();
        app.Run(() => dial.Format = static _ => "ZZZ");
        Assert.IsFalse(app.Capture().Pixels.SequenceEqual(before));
    }

    [TestMethod]
    public void TheNameOfAMark_IsSaid()
    {
        var gauge = new Gauge { Name = "Pump", Value = 1, Marks = ValueMarks.Named((0, "Off"), (1, "On")) };
        var dial = new Dial { Name = "Mode", Maximum = 100, Marks = ValueMarks.Named((7, "Seven")) };
        using var app = TestApplication.Show(new HStack(gauge, dial));
        Assert.AreEqual("On", app.Find(Role.Meter, "Pump").Value);
        app.Run(() => gauge.Value = .5);
        Assert.AreEqual("50 %", app.Find(Role.Meter, "Pump").Value);
        app.Find(Role.Slider, "Mode").Fill("7");
        Assert.AreEqual(7, dial.Value);
        Assert.AreEqual("Seven", app.Find(Role.Slider, "Mode").Value);
    }

    [TestMethod]
    public void AButtonOnTheFace_TakesThePointer_AndAnIconDoesNot()
    {
        var count = 0;
        var dial = new Dial { Width = 160, Content = new Button("Play").Click(() => count++) };
        using var app = TestApplication.Show(dial);
        app.Find<Button>().Click();
        Assert.AreEqual(1, count);
        app.Run(() => dial.Content = new Icon(Icons.Star));
        app.MovePointer(app.Find<Dial>().Bounds.Center);
        app.PointerDown();
        Assert.IsTrue(dial.IsPressed);
        app.PointerUp();
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void EachValue_HasALightOfItsOwn(bool isEndless)
    {
        var dial = new Dial { Width = 96, Maximum = 10, Step = 3, Kind = DialKind.Lights, IsEndless = isEndless };
        using var app = TestApplication.Show(dial);
        var place = DialShape.GetPlace(dial, dial.Bounds);
        var lights = new HashSet<int>();
        double[] values = isEndless ? [0, 3, 6, 9] : [0, 3, 6, 9, 10];
        foreach (var value in values)
        {
            app.Run(() => dial.Value = value);
            Assert.IsTrue(lights.Add(DialShape.GetLit(dial, place).Last), $"{value}");
        }
    }

    private static IEnumerable<(Scenes.SceneGroup Group, PointF64 Sides)> GetSectors(TestApplication app, Visual visual)
    {
        var scene = app.Window.View!.Scenes.Shown;
        var all = new List<(Scenes.SceneGroup, PointF64)>();
        for (var i = 0; i < scene.Groups.Length; i++)
        {
            if (scene.Groups[i] is { Sector: > 0 } group && group.Number == visual.Number)
            {
                all.Add((group, scene.GetShownPlace(i).Sides));
            }
        }

        return all;
    }

    private sealed class StrictScale : ValueScale
    {
        protected internal override double GetFraction(double value, double minimum, double maximum) => Verify(minimum, maximum, .5);

        protected internal override double GetValue(double fraction, double minimum, double maximum) => Verify(minimum, maximum, minimum);

        private static double Verify(double minimum, double maximum, double answer) => maximum > minimum ? answer : throw new ArgumentException("There is no range.");
    }
}

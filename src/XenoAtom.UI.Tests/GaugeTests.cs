// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A level on an arc.</summary>
[TestClass]
public sealed class GaugeTests
{
    private static readonly ColorScale s_zones = ColorScale.Zones((0, ThemeColor.Ok), (100, ThemeColor.Caution), (200, ThemeColor.Fault));
    private static readonly ColorScale s_blend = ColorScale.Blend((0, ThemeColor.Chart1), (150, ThemeColor.Chart5), (300, ThemeColor.Chart3));

    private static readonly StateSheetOptions s_sheet = new()
    {
        Scale = 1,
        Densities = [Density.Regular],
        Themes = [Theme.Nocturne, Theme.Aubade, Theme.Marcato],
        Skins = [Skin.Default, new DraftSkin()],
        States = [ControlState.Normal],
    };

    [TestMethod]
    public void Gauge_KeepsTheContract()
    {
        var options = new ContractOptions { Change = static gauge => ((Gauge)gauge).Value = ((Gauge)gauge).Value == .4 ? .6 : .4 };
        ControlContract.Verify(static () => new Gauge { Name = "Memory", Value = .4 }, options);
        ControlContract.Verify(static () => new Gauge { Name = "Memory", Value = .4, Kind = GaugeKind.Band, FillFrom = .5, Target = .7, ShowsName = true }, options);
        ControlContract.Verify(static () => new Gauge { Name = "Memory", Value = .4, Kind = GaugeKind.Needle, MarkDistance = .1, HoldsPeak = true }, options);
    }

    [TestMethod]
    public void Gauge_LooksLikeTimbre() => StateSheet.Capture(
        static () => new HStack(
            Create(12.4, 140, static gauge => (gauge.MarkDistance, gauge.ShowsName) = (4, true)),
            Create(31, 96),
            Create(double.NaN, 72),
            new VStack(Create(12.4, 24), Create(26, 24), Create(31, 32)) { Spacing = 6 },
            new Gauge { Value = .5, IsEnabled = false, Width = 72, CautionFrom = .7 }) { Spacing = 12 },
        s_sheet).Verify();

    [TestMethod]
    public void Kinds_LookLikeTimbre() => StateSheet.Capture(
        static () => new VStack(
            new HStack(
                CreateAir(GaugeKind.Marks, GaugeArc.Half, s_zones),
                CreateAir(GaugeKind.Band, GaugeArc.ThreeQuarters, s_zones),
                CreateAir(GaugeKind.Band, GaugeArc.Ring, s_blend),
                CreateAir(GaugeKind.Marks, GaugeArc.ThreeQuarters, s_blend)) { Spacing = 12 },
            new HStack(
                CreateAir(GaugeKind.Needle, GaugeArc.Half, s_zones),
                CreateAir(GaugeKind.Needle, GaugeArc.ThreeQuarters, s_blend),
                new Gauge { Minimum = -20, Maximum = 3, FaultFrom = 0, Unit = "VU", MarkDistance = 5, Value = -4, Kind = GaugeKind.Needle, Arc = GaugeArc.Flat, Width = 140 },
                CreateRings()) { Spacing = 12 }) { Spacing = 12 },
        s_sheet).Verify();

    [TestMethod]
    [DataRow(GaugeArc.ThreeQuarters)]
    [DataRow(GaugeArc.Half)]
    [DataRow(GaugeArc.Flat)]
    [DataRow(GaugeArc.Ring)]
    [DataRow(GaugeArc.FromTop)]
    public void TheLight_EndsAtTheValue_AlsoFromRightToLeft(GaugeArc arc)
    {
        foreach (var kind in new[] { GaugeKind.Marks, GaugeKind.Band })
        {
            foreach (var isRightToLeft in new[] { false, true })
            {
                var gauge = new Gauge { Width = 200, Arc = arc, Kind = kind, Color = Colors.Red, Value = .5 };
                using var app = Show(gauge);
                app.Window.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
                foreach (var value in new[] { .5, .2, .8 })
                {
                    app.Run(() => gauge.Value = value);
                    app.FinishMotion();
                    Assert.IsTrue(HasColor(app, gauge, value - .08), $"{kind} {value}: the light is there up to the value.");
                    Assert.IsFalse(HasColor(app, gauge, value + .08), $"{kind} {value}: the light goes over the value.");
                }
            }
        }
    }

    [TestMethod]
    public void FillFrom_LightsTheWayToTheValue_OnBothSides()
    {
        foreach (var kind in new[] { GaugeKind.Marks, GaugeKind.Band })
        {
            var gauge = new Gauge { Width = 200, Kind = kind, Color = Colors.Red, Minimum = -50, Maximum = 50, FillFrom = 0, Value = 30 };
            using var app = Show(gauge);
            app.FinishMotion();
            CollectionAssert.AreEqual(new[] { false, false, true, false }, Look());
            app.Run(() => gauge.Value = -30);
            app.FinishMotion();
            CollectionAssert.AreEqual(new[] { false, true, false, false }, Look());

            bool[] Look() => [HasColor(app, gauge, .1), HasColor(app, gauge, .35), HasColor(app, gauge, .65), HasColor(app, gauge, .9)];
        }
    }

    [TestMethod]
    public void AStep_GlidesEvenly_AndThenNothingRuns()
    {
        foreach (var kind in Enum.GetValues<GaugeKind>())
        {
            var gauge = new Gauge { Width = 200, Kind = kind, Value = .2 };
            using var app = Show(gauge);
            app.Advance(TimeSpan.FromSeconds(1));
            app.Run(() => gauge.Value = .2);
            app.Run(() => gauge.Value = .6);
            app.Advance(TimeSpan.FromMilliseconds(50));
            var early = GetEnd(app, gauge);
            app.FinishMotion();
            Assert.IsTrue(early is > .2 and < .6, $"{kind}: {early}");
            Assert.AreEqual(.6, GetEnd(app, gauge), 1e-6);
            Assert.AreEqual(0, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(3))).Frames, "Nothing changes.");
        }
    }

    [TestMethod]
    [DoNotParallelize]
    public void AValue_AllocatesNothing()
    {
        foreach (var kind in Enum.GetValues<GaugeKind>())
        {
            var level = new LiveState<double>(0);
            var gauge = Create(0, 140, gauge => (gauge.Kind, gauge.HoldsPeak, gauge.MarkDistance, gauge.Colors) = (kind, true, 4, kind == GaugeKind.Band ? s_blend : null)).Value(() => level.Value);
            using var app = Show(gauge);
            var step = 0;
            Write();
            Write();
            Assert.AreEqual(0, app.Allocations(Write), $"{kind}");

            void Write()
            {
                for (var i = 0; i < 200; i++)
                {
                    level.Set(16 + (16 * Math.Sin(++step / 20d)));
                    app.Advance(TimeSpan.FromMilliseconds(17));
                }
            }
        }
    }

    [TestMethod]
    public void TheHighestValue_HasItsPlace_AndThenTheNextOne()
    {
        var gauge = new Gauge { Width = 200, HoldsPeak = true, Value = .9 };
        using var app = Show(gauge);
        app.Advance(TimeSpan.FromSeconds(3));
        app.Run(() => gauge.Value = .3);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(.9, GetPeak(), .02);
        app.Advance(TimeSpan.FromSeconds(2));
        Assert.AreEqual(.3, GetPeak(), .02);

        double GetPeak()
        {
            var scene = app.Window.View!.Scenes.Shown;
            for (var i = 0; i < scene.Groups.Length; i++)
            {
                if (scene.Groups[i] is { PointCount: > 0, Sector: > 0 } group && group.Number == gauge.Number)
                {
                    return GetFraction(gauge, scene.GetShownPlace(i).Sides.X);
                }
            }

            throw new AssertFailedException("There is no line.");
        }
    }

    [TestMethod]
    public void OneThatLeaves_KeepsItsLight()
    {
        var isShown = new State<bool>(true);
        var (first, second) = (new Gauge { Width = 60, Value = .3 }, new Gauge { Width = 200, Color = Colors.Red, Value = .5 });
        using var app = Show(new If(() => isShown.Value, () => new HStack(first, second)).Transition(Transition.Fade, Motion.Quarter));
        app.FinishMotion();
        app.Run(() => isShown.Value = false);
        app.Advance(TimeSpan.FromMilliseconds(30));

        // It is no part of the window any more, and its picture is still there.
        var (bitmap, place) = (app.Capture(), GaugeShape.GetPlace(second, RectF64.FromSize(0, 0, 200, 171)));
        Assert.IsTrue(IsRed(.3));
        Assert.IsFalse(IsRed(.7));

        bool IsRed(double fraction) => Enumerable.Range(-2, 5).Any(step =>
        {
            var point = place.GetPoint(place.GetAngle(fraction) + (step / place.Radius), place.Radius - (place.Thickness / 2));
            var pixel = ((int)point.Y * bitmap.Stride) + ((int)(60 + point.X) * 4);
            return bitmap.Pixels[pixel] - bitmap.Pixels[pixel + 2] > 80;
        });
    }

    [TestMethod]
    public void AWidth_SaysTheHeight_AndTheOtherWayAround()
    {
        AssertSize(new Gauge { Width = 200, Arc = GaugeArc.Ring }, 200, 200);
        AssertSize(new Gauge { Height = 100, Arc = GaugeArc.Half }, 200, 100);
        AssertSize(new Gauge { Width = 200, Arc = GaugeArc.Half }, 200, 100);
        AssertSize(new Gauge { Width = 24 }, 24, 21);

        static void AssertSize(Gauge gauge, double width, double height)
        {
            using var app = Show(gauge);
            Assert.AreEqual((width, height), (gauge.Size.Width, gauge.Size.Height));
        }
    }

    [TestMethod]
    [DataRow(GaugeArc.Flat, 180, 0)]
    [DataRow(GaugeArc.Half, 180, 0)]
    [DataRow(GaugeArc.ThreeQuarters, 0, 180)]
    [DataRow(GaugeArc.Ring, 200, 200)]
    public void ANeedle_EndsBeforeTheNumbers_AndTheyAreInTheGauge(GaugeArc arc, double width, double height)
    {
        var gauge = new Gauge { Kind = GaugeKind.Needle, Arc = arc, Minimum = -20, Maximum = 3, Marks = ValueMarks.At(-20, -10, -5, 0, 3), Value = 0 };
        gauge.Width = width > 0 ? width : double.NaN;
        gauge.Height = height > 0 ? height : double.NaN;
        using var app = Show(gauge);
        var place = GaugeShape.GetPlace(gauge, gauge.Bounds);
        Assert.IsGreaterThan(0, place.LabelRoom);

        // The arc is between the needle and the numbers, and all of their room is in the gauge.
        foreach (var value in new double[] { -20, -10, -5, 0, 3 })
        {
            var point = place.GetPoint(place.GetAngle(gauge.GetFraction(value)), place.Radius + 3 + (place.LabelRoom / 2));
            Assert.IsTrue(point.X >= 10 && point.X <= gauge.Size.Width - 10 && point.Y >= 6 && point.Y <= gauge.Size.Height - 6, $"{value} is at {point} in {gauge.Size}");
        }
    }

    [TestMethod]
    public void ASmallNeedle_KeepsItsArc_AndHasNoNumbers()
    {
        var gauge = new Gauge { Kind = GaugeKind.Needle, Arc = GaugeArc.Half, Minimum = -20, Maximum = 3, MarkDistance = 5, Value = 0, Width = 80 };
        using var app = Show(gauge);
        var place = GaugeShape.GetPlace(gauge, gauge.Bounds);
        Assert.AreEqual(0, place.LabelRoom);
        Assert.IsGreaterThan(35, place.Radius);
    }

    [TestMethod]
    public void AContent_LeavesTheNumbersOfTheScaleFree()
    {
        var content = new TextBlock("Living room");
        var gauge = new Gauge { Kind = GaugeKind.Band, Arc = GaugeArc.Ring, MarkDistance = .25, Value = .4, Content = content };
        using var app = Show(gauge);
        var place = GaugeShape.GetPlace(gauge, gauge.Bounds);
        Assert.IsLessThanOrEqualTo(place.InnerRadius - GaugeShape.MarkRoom - place.LabelRoom, double.Hypot(content.Size.Width, content.Size.Height) / 2);
        Assert.IsGreaterThan(0, place.LabelRoom);
    }

    [TestMethod]
    public void Rings_HaveTheSameCenter_AndTheSameThickness_AndEachHasItsName()
    {
        var gauge = CreateRings();
        using var app = Show(gauge);
        var rings = app.FindAll<Gauge>().Select(static node => node.Visual).ToArray();
        Assert.HasCount(3, rings);
        var places = rings.Select(static ring => (Seen: ring.GetSeenBounds(), Place: GaugeShape.GetPlace(ring, ring.Bounds))).ToArray();
        foreach (var (seen, place) in places)
        {
            Assert.AreEqual(places[0].Seen.Left + places[0].Place.Center.X, seen.Left + place.Center.X, 1);
            Assert.AreEqual(places[0].Seen.Top + places[0].Place.Center.Y, seen.Top + place.Center.Y, 1);
            Assert.AreEqual(places[0].Place.Thickness, place.Thickness, .7);
        }

        Assert.IsGreaterThan(places[1].Place.Radius, places[0].Place.InnerRadius);
        Assert.IsGreaterThan(places[2].Place.Radius, places[1].Place.InnerRadius);
        Assert.AreEqual("62 %", app.Find(Role.Meter, "CPU").Value);
        Assert.AreEqual("41 %", app.Find(Role.Meter, "Memory").Value);
        Assert.AreEqual("83 %", app.Find(Role.Meter, "Disk").Value);
    }

    [TestMethod]
    public void AContent_IsInTheMiddle_AndNeverGetsASecondLine()
    {
        foreach (var arc in Enum.GetValues<GaugeArc>())
        {
            var text = new TextBlock("1 234.5 of 2 000");
            var gauge = new Gauge { Arc = arc, Content = text, Width = 90 };
            using var app = Show(gauge);
            var (line, bounds) = (app.Find<TextBlock>().Visual, gauge.GetSeenBounds());
            Assert.IsLessThan(30, line.Size.Height, $"{arc}");
            Assert.AreEqual(bounds.Center.X, line.GetSeenBounds().Center.X, 1.5, $"{arc}");
        }
    }

    [TestMethod]
    [DataRow("en-US", "12.4 of 32 GiB")]
    [DataRow("de-DE", "12,4 of 32 GiB")]
    public void AScreenReader_GetsTheNumberOfTheUser(string culture, string text)
    {
        using var app = new TestApplication(static () => new Window("Test") { Content = Create(12.4, 100) }, new TestOptions { Culture = CultureInfo.GetCultureInfo(culture) });
        Assert.AreEqual(text, app.Find(Role.Meter, "Memory").Value);
    }

    [TestMethod]
    [DataRow(0, 0, 0)]
    [DataRow(5, -5, 1)]
    [DataRow(double.NaN, 1, .1)]
    [DataRow(double.MinValue, double.MaxValue, 1)]
    [DataRow(double.NegativeInfinity, double.PositiveInfinity, 1)]
    [DataRow(0, 1, double.Epsilon)]
    [DataRow(0, 1, double.PositiveInfinity)]
    [DataRow(0, 1, -1)]
    public void ARangeThatMakesNoSense_IsNoError(double minimum, double maximum, double distance)
    {
        foreach (var kind in Enum.GetValues<GaugeKind>())
        {
            foreach (var colors in new[] { null, s_zones, s_blend })
            {
                var gauge = new Gauge { Kind = kind, Minimum = minimum, Maximum = maximum, MarkDistance = distance, Value = .5, CautionFrom = minimum, FaultFrom = maximum, FillFrom = distance, Target = distance, HoldsPeak = true, Colors = colors };
                using var app = Show(gauge);
                app.Run(() => gauge.Value = distance);
                app.FinishMotion();
                Assert.IsNotNull(app.Capture());
            }
        }
    }

    [TestMethod]
    public void ASmallPlace_IsNoError()
    {
        foreach (var kind in Enum.GetValues<GaugeKind>())
        {
            foreach (var arc in Enum.GetValues<GaugeArc>())
            {
                foreach (var size in new[] { 0, 1, 5, 17, 43, 45 })
                {
                    var gauge = new Gauge { Kind = kind, Arc = arc, Value = .5, Colors = s_zones, Target = .4, MarkDistance = .1, MaxWidth = size, MaxHeight = size, ShowsName = true, Name = "Small", Content = size == 17 ? new Gauge() : null };
                    using var app = Show(gauge);
                    Assert.IsNotNull(app.Capture());
                }
            }
        }
    }

    private static Gauge Create(double value, double width, Action<Gauge>? change = null)
    {
        var gauge = new Gauge { Name = "Memory", Value = value, Maximum = 32, Unit = "GiB", CautionFrom = 24, FaultFrom = 29, Width = width };
        change?.Invoke(gauge);
        return gauge;
    }

    private static Gauge CreateAir(GaugeKind kind, GaugeArc arc, ColorScale colors) => new() { Name = "Air", Value = 130, Maximum = 300, Unit = "AQI", Colors = colors, Kind = kind, Arc = arc, Width = 128, ShowsName = true, Target = 220 };

    private static Gauge CreateRings()
    {
        return Ring("CPU", .62, ThemeColor.Chart2, Ring("Memory", .41, ThemeColor.Chart1, Ring("Disk", .83, ThemeColor.Chart5, null))).Width(180);

        static Gauge Ring(string name, double value, ThemeColor color, Gauge? inner)
            => new() { Name = name, Value = value, Color = color, Content = inner, Kind = GaugeKind.Band, Arc = GaugeArc.FromTop, ShowsName = true };
    }

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 400, Height = 300, Content = new VStack(content) { HorizontalAlignment = HorizontalAlignment.Start } }, new TestOptions { HasMotion = true });

    /// <summary>Gets where the light, the mark or the needle ends, from 0 to 1.</summary>
    private static double GetEnd(TestApplication app, Gauge gauge)
    {
        var scene = app.Window.View!.Scenes.Shown;
        for (var i = 0; i < scene.Groups.Length; i++)
        {
            if (scene.Groups[i] is { Sector: > 0, PointCount: 0 } group && group.Number == gauge.Number)
            {
                // The light has its end at the second side, and the needle turns with the first one.
                var sides = scene.GetShownPlace(i).Sides;
                return gauge.Kind == GaugeKind.Needle ? GetFraction(gauge, sides.X, isTurn: true) : GetFraction(gauge, sides.Y);
            }
        }

        throw new AssertFailedException("There is no light.");
    }

    private static double GetFraction(Gauge gauge, double length, bool isTurn = false)
    {
        var place = GaugeShape.GetPlace(gauge, gauge.Bounds);
        return ((length / (isTurn ? place.Radius : place.Radius + GaugeShape.Outside + 12)) - place.Start) / place.Sweep;
    }

    /// <summary>Gets whether there is much more red than blue around a place of the arc.</summary>
    private static bool HasColor(TestApplication app, Gauge gauge, double fraction)
    {
        var (bitmap, bounds, place) = (app.Capture(), gauge.GetSeenBounds(), GaugeShape.GetPlace(gauge, gauge.Bounds));

        // One pixel can be between two marks.
        var count = 0;
        for (var step = -2; step <= 2; step++)
        {
            var point = place.GetPoint(place.GetAngle(fraction) + (step / place.Radius), place.Radius - (place.Thickness / 2));
            var pixel = ((int)(bounds.Top + point.Y) * bitmap.Stride) + ((int)(bounds.Left + point.X) * 4);
            count += bitmap.Pixels[pixel] - bitmap.Pixels[pixel + 2] > 100 ? 1 : 0;
        }

        return count > 0;
    }
}

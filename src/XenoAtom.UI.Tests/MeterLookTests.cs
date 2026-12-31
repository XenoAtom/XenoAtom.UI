// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Reflection;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What all looks of a meter have in common: <see cref="MeterLooks"/> and <see cref="MeterLook"/>.</summary>
[TestClass]
public sealed class MeterLookTests
{
    public static IEnumerable<object[]> Looks => typeof(MeterLooks).GetProperties(BindingFlags.Public | BindingFlags.Static).Select(static look => new object[] { look.Name });

    [TestMethod]
    [DynamicData(nameof(Looks))]
    public void ALook_KeepsTheContract(string name)
        => ControlContract.Verify(() => Create(name, .4), new ContractOptions { Change = static meter => ((Meter)meter).Value = ((Meter)meter).Value == .4 ? .9 : .4 });

    [TestMethod]
    [DynamicData(nameof(Looks))]
    public void ALook_LightsMore_WhenThereIsMore(string name)
    {
        if (name == nameof(MeterLooks.Marker))
        {
            return;     // It has a marker instead. AMarker_StandsAtTheValue looks at it.
        }

        foreach (var (isVertical, isRightToLeft) in new[] { (false, false), (false, true), (true, false) })
        {
            var meter = Create(name, 0);
            (meter.Color, meter.IsVertical) = (Colors.Red, isVertical);
            (meter.Width, meter.Height) = isVertical ? (double.NaN, 200d) : (200d, double.NaN);
            using var app = Show(meter, isRightToLeft);
            app.Run(() => meter.Value = .3);
            var last = CountRed(app);
            foreach (var value in new[] { .6, .95 })
            {
                app.Run(() => meter.Value = value);
                var seen = CountRed(app);
                Assert.IsGreaterThan(last, seen, $"{value}, vertical {isVertical}, {isRightToLeft}");
                last = seen;
            }
        }
    }

    [TestMethod]
    public void AMarker_StandsAtTheValue()
    {
        var meter = new Meter { Look = MeterLooks.Marker, CautionFrom = .6, FaultFrom = .8, Width = 200 };
        using var app = Show(meter);
        var last = 0;
        foreach (var value in new[] { .1, .5, .9 })
        {
            app.Run(() => meter.Value = value);
            var place = FindInk(app, (int)meter.GetSeenBounds().Top + 1);
            Assert.AreEqual(value * 196, place, 3, $"{value}");
            Assert.IsGreaterThan(last, place);
            last = place;
        }

        static int FindInk(TestApplication app, int row)
        {
            var bitmap = app.Capture();
            return Enumerable.Range(0, 200).First(x => bitmap.Pixels[(row * bitmap.Stride) + (x * 4) + 1] > 150);
        }
    }

    [TestMethod]
    [DynamicData(nameof(Looks))]
    public void WithoutAValue_NothingIsLit_AndItIsNotZero(string name)
    {
        var meter = Create(name, double.NaN);
        meter.Color = Colors.Red;
        using var app = Show(meter);
        Assert.AreEqual(0, CountRed(app));
        app.Run(() => meter.Value = 1);
        if (name != nameof(MeterLooks.Marker))
        {
            Assert.IsGreaterThan(20, CountRed(app));
        }
    }

    [TestMethod]
    [DoNotParallelize]
    [DynamicData(nameof(Looks))]
    public void AValueThatChanges_AllocatesNothing(string name)
    {
        var meter = Create(name, .1);
        (meter.HoldsPeak, meter.Target) = (true, .7);
        meter.Colors = ColorScale.Blend((0, ThemeColor.Ok), (.7, ThemeColor.Caution), (1, ThemeColor.Fault));
        using var app = Show(meter, hasMotion: true);
        var step = 0;
        for (var round = 0; round < 2; round++)
        {
            Change();
        }

        Assert.AreEqual(0, app.Allocations(Change));

        void Change()
        {
            for (var i = 0; i < 200; i++)
            {
                meter.Value = .5 + (.55 * Math.Sin(++step / 20d));
                app.Turn();
                app.Advance(TimeSpan.FromMilliseconds(17));
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Looks))]
    public void AfterAValue_ItRests(string name)
    {
        var meter = Create(name, .2);
        using var app = Show(meter, hasMotion: true);
        app.Run(() => meter.Value = .9);
        app.FinishMotion();
        Assert.AreEqual(0, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(3))).Frames);
    }

    [TestMethod]
    [DataRow(nameof(MeterLooks.Blocks))]
    [DataRow(nameof(MeterLooks.Dots))]
    [DataRow(nameof(MeterLooks.Leaning))]
    public void ASegment_IsLitAsAWhole(string name)
    {
        // Between two steps of the light the picture is the same.
        var meter = Create(name, .5);
        using var app = Show(meter);
        var pictures = new List<Bitmap>();
        for (var i = 0; i <= 100; i++)
        {
            app.Run(() => meter.Value = i / 100d);
            var picture = app.Capture();
            if (pictures.Count == 0 || !BitmapComparison.Compare(picture, pictures[^1], tolerance: 0).IsEqual)
            {
                pictures.Add(picture);
            }
        }

        // One for each segment, and one without a light.
        Assert.IsLessThanOrEqualTo(200 / 7 + 2, pictures.Count);
        Assert.IsGreaterThan(8, pictures.Count);
    }

    [TestMethod]
    public void Clipping_IsSeenForTwoSeconds_WithoutWorkOfTheApp()
    {
        var meter = new Meter { Look = MeterLooks.Channel, HoldsPeak = true, Width = 200, Value = .5 };
        using var app = Show(meter);
        Assert.IsFalse(IsLampLit());
        app.Run(() => meter.Value = 1.2);
        Assert.IsTrue(IsLampLit());
        app.Run(() => meter.Value = .5);
        var work = app.CountWork(() => app.Advance(TimeSpan.FromMilliseconds(1900)));
        Assert.IsTrue(IsLampLit());
        Assert.AreEqual((0, 0), (work.Scenes, work.RecordedGroups));
        app.Advance(TimeSpan.FromMilliseconds(200));
        Assert.IsFalse(IsLampLit());

        // Without a highest value it is lit only as long as the value is there.
        app.Run(() => (meter.HoldsPeak, meter.Value) = (false, 1));
        Assert.IsTrue(IsLampLit());
        app.Run(() => meter.Value = .5);
        Assert.IsFalse(IsLampLit());

        bool IsLampLit()
        {
            var (bitmap, bounds) = (app.Capture(), meter.GetSeenBounds());
            var pixel = ((int)bounds.Center.Y * bitmap.Stride) + ((int)(bounds.Right - 4) * 4);
            return bitmap.Pixels[pixel] - bitmap.Pixels[pixel + 1] > 80;
        }
    }

    [TestMethod]
    public void ABattery_ChangesItsColor_WhenLittleIsLeft()
    {
        var meter = new Meter { Look = MeterLooks.Battery, Value = .15 };
        using var app = Show(meter);
        Assert.IsGreaterThan(0, CountRed(app));
        app.Run(() => meter.Value = .5);
        Assert.AreEqual(0, CountRed(app));

        // It is full from its lower end, wherever the light of another look begins.
        var full = app.Capture();
        app.Run(() => meter.FillFrom = .8);
        Assert.IsTrue(BitmapComparison.Compare(app.Capture(), full, tolerance: 1).IsEqual);
        app.Run(() => meter.FillFrom = double.NaN);

        // Limits of the app take the place of its own.
        app.Run(() => (meter.FaultFrom, meter.Value) = (.9, .15));
        Assert.AreEqual(0, CountRed(app));
        var before = app.Capture();
        app.Run(() => meter.Trend = ValueTrend.Rising);
        Assert.IsFalse(BitmapComparison.Compare(app.Capture(), before, tolerance: 4).IsEqual, "The bolt.");
    }

    [TestMethod]
    public void Parts_AreALevel_WithEachLook_AndAScreenReaderSaysThem()
    {
        var meter = new Meter { Name = "Disk", Maximum = 500, Unit = "GB", Width = 300, Parts = [new("Photos", 120), new("Apps", 80.5), new("Nothing", 0), new("Gone", double.NaN)] };
        using var app = TestApplication.Show(meter, new TestOptions { Culture = CultureInfo.InvariantCulture });
        Assert.AreEqual(200.5 / 500, meter.Fraction, 1e-9);
        Assert.AreEqual("200.5 of 500 GB, Photos 120 GB, Apps 80.5 GB", GetValue());
        app.Run(() => (meter.Look, meter.Value) = (MeterLooks.Parts, 300));
        Assert.AreEqual(300d / 500, meter.Fraction, 1e-9);
        Assert.AreEqual("300 of 500 GB, Photos 120 GB, Apps 80.5 GB", GetValue());
        app.Run(() => (meter.Unit, meter.Value) = (null, double.NaN));
        Assert.AreEqual("40 %, Photos 24 %, Apps 16 %", GetValue());

        string? GetValue()
        {
            var semantics = default(Semantics);
            meter.Describe(ref semantics);
            return semantics.Value;
        }
    }

    [TestMethod]
    [DynamicData(nameof(Looks))]
    public void ALevelOfParts_LooksLikeTheSameValue(string name)
    {
        if (name == nameof(MeterLooks.Parts))
        {
            return;     // It shows each of them.
        }

        // Also below the start of the light, and in the other skin.
        var look = Create(name, 0).Look;
        foreach (var other in new[] { look, DraftMeter.Default })
        {
            var (value, parts) = (new Meter { Look = other, Value = .2, FillFrom = .5, Width = 200 }, new Meter { Look = other, Value = double.NaN, FillFrom = .5, Width = 200, Parts = [new("Photos", .125), new("Apps", .075)] });
            Assert.IsTrue(BitmapComparison.Compare(Capture(value), Capture(parts), tolerance: 1).IsEqual, $"{other}");
        }

        static Drawing.Bitmap Capture(Meter meter)
        {
            using var app = Show(meter);
            return app.Capture();
        }
    }

    [TestMethod]
    public void PartsThatFillTheMeter_EndAtItsEnd()
    {
        foreach (var isRightToLeft in new[] { false, true })
        {
            var meter = new Meter { Look = new PartMeterLook { ShowsNames = false }, Width = 200, Parts = [new("Films", .75, Colors.Blue), new("Other", .25, Colors.Red)] };
            using var app = Show(meter, isRightToLeft);
            var (bitmap, bounds) = (app.Capture(), meter.GetSeenBounds());
            var last = isRightToLeft ? (int)bounds.Left : (int)bounds.Right - 1;
            Assert.AreEqual(255, bitmap.Pixels[((int)bounds.Center.Y * bitmap.Stride) + (last * 4)], 1.0, $"{isRightToLeft}");
        }
    }

    [TestMethod]
    public void NamesOfParts_StayInTheirPlace()
    {
        // With all numbers, without them, and with only some of the names. Nothing is drawn beside the meter.
        foreach (var isRightToLeft in new[] { false, true })
        {
            foreach (var width in new[] { 320, 200, 90, 24 })
            {
                var meter = new Meter { Look = MeterLooks.Parts, Maximum = 500, Unit = "GB", Width = width, Parts = [new("Photos", 120), new("Apps", 80), new("System", 60)] };
                using var app = Show(meter, isRightToLeft);
                var (bitmap, bounds) = (app.Capture(), meter.GetSeenBounds());
                var plate = bitmap.Pixels[((bitmap.Height - 2) * bitmap.Stride) + 4];
                for (var y = 0; y < bitmap.Height; y++)
                {
                    for (var x = 0; x < bitmap.Width; x++)
                    {
                        if (x < bounds.Left - 1 || x > bounds.Right + 1)
                        {
                            Assert.AreEqual(plate, bitmap.Pixels[(y * bitmap.Stride) + (x * 4)], 3.0, $"{width}, {x}, {y}, {isRightToLeft}");
                        }
                    }
                }
            }
        }
    }

    [TestMethod]
    public void TheLookOfTheMeterCountsFirst_AndItsOwnColor()
    {
        var (one, other) = (new Meter { Look = MeterLooks.Battery }, new Meter());
        using var app = TestApplication.Show(new VStack(one, other).Use(MeterLooks.Dots));
        Assert.AreSame(MeterLooks.Battery, one.Scope!.GetRenderer(one));
        Assert.AreSame(MeterLooks.Dots, other.Scope!.GetRenderer(other));
        Assert.IsTrue(one.Color.IsInherited);
    }

    [TestMethod]
    public void ANumberOutsideOfTheRange_ThrowsForALook()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new MeterLook { Breadth = 0 });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new MeterLook { Radius = -1 });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new MeterLook { Gap = double.NaN });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new SegmentMeterLook { Length = 0 });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new SegmentMeterLook { Space = 0 });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new BatteryMeterLook { Low = 2 });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new SignalMeterLook { Bars = 1 });
    }

    private static Meter Create(string name, double value)
        => new() { Name = "Level", Look = (ControlRenderer<Meter>)typeof(MeterLooks).GetProperty(name)!.GetValue(null)!, Value = value, Width = 200 };

    private static TestApplication Show(Visual content, bool isRightToLeft = false, bool hasMotion = false) => new(
        () => new Window("Test")
        {
            Width = 340,
            Height = 220,
            TitleBar = null,
            Content = new VStack(content) { HorizontalAlignment = HorizontalAlignment.Start },
            FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
        },
        new TestOptions { Scale = 1, HasMotion = hasMotion });

    private static int CountRed(TestApplication app)
    {
        var bitmap = app.Capture();
        var count = 0;
        for (var i = 0; i < bitmap.Pixels.Length; i += 4)
        {
            count += bitmap.Pixels[i] - bitmap.Pixels[i + 1] > 100 && bitmap.Pixels[i] - bitmap.Pixels[i + 2] > 80 ? 1 : 0;
        }

        return count;
    }
}

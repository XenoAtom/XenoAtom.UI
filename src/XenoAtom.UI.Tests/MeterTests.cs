// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class MeterTests
{
    private static readonly StateSheetOptions s_sheet = new()
    {
        Scale = 2,
        Densities = [Density.Regular],
        Themes = [Theme.Nocturne, Theme.Aubade, Theme.Marcato],
        Skins = [Skin.Default, new DraftSkin()],
        States = [ControlState.Normal, new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft)],
    };

    [TestMethod]
    public void Meter_KeepsTheContract()
    {
        ControlContract.Verify(static () => new Meter { Name = "Memory", Value = .4 }, new ContractOptions { Change = static meter => ((Meter)meter).Value = ((Meter)meter).Value == .4 ? .6 : .4 });
        ControlContract.Verify(static () => Create(29));
        ControlContract.Verify(static () => new Meter { Name = "Nothing", Value = double.NaN }, new ContractOptions().Skip(ContractCheck.Meaning, "Without a value there is no number to say. AScreenReader_GetsWhatFits checks what it says instead."));
    }

    [TestMethod]
    public void Meter_LooksLikeTimbre() => StateSheet.Capture(
        static () => new VStack(Create(0), Create(.3), Create(12.4), Create(26), Create(31), Create(40), Create(double.NaN), new Meter { Value = .5, IsEnabled = false, HoldsPeak = true }) { Spacing = 10, Width = 160 },
        s_sheet).Verify();

    [TestMethod]
    public void TheHighestValue_StaysForTwoSeconds_AndThenTheNextOne()
    {
        var meter = new Meter { Width = 202, HoldsPeak = true, Value = .2 };
        using var app = Show(meter);
        app.Advance(TimeSpan.FromSeconds(3));
        AssertRests(app);
        Assert.AreEqual(40, GetPeak(app, meter));
        Set(.9);
        Assert.AreEqual(180, GetPeak(app, meter));
        app.Advance(TimeSpan.FromSeconds(1));
        Set(.5);
        app.Advance(TimeSpan.FromSeconds(1));
        Set(.1);
        Assert.AreEqual(180, GetPeak(app, meter));

        // The first one ends two seconds after the value has left it, the second one a second later. Nothing of this needs the app.
        app.FinishMotion();
        var work = app.CountWork(() =>
        {
            app.Advance(TimeSpan.FromMilliseconds(900));
            Assert.AreEqual(100, GetPeak(app, meter));
            app.Advance(TimeSpan.FromSeconds(1));
            Assert.AreEqual(20, GetPeak(app, meter));
        });
        Assert.AreEqual((2, 0), (work.Frames, work.Scenes));
        AssertRests(app);

        void Set(double value)
        {
            meter.Value = value;
            app.Turn();
            app.Advance(TimeSpan.FromMilliseconds(17));
        }
    }

    [TestMethod]
    public void ManyValues_KeepOnlyThePeaksThatCount()
    {
        var meter = new Meter { HoldsPeak = true };
        using var app = Show(meter);
        var values = new List<(TimeSpan Time, double Value)>();
        var random = new Random(3);
        for (var i = 0; i < 3000; i++)
        {
            // It falls for some seconds at a time, so there are as many peaks as there can be.
            var value = i % 700 == 0 ? 1 : Math.Max(0, meter.Value - (random.NextDouble() * .003));
            app.Run(() => meter.Value = value);
            var now = ApplicationInfo.GetTime(app.Application.TimeProvider);
            values.Add((now, value));
            MeterPeak[] peaks = [];
            app.Run(() => peaks = meter.GetPeaks().ToArray());
            Assert.IsLessThanOrEqualTo(18, peaks.Length);
            Assert.AreEqual((value, TimeSpan.MaxValue), (peaks[^1].Value, peaks[^1].Until));
            for (var j = 1; j < peaks.Length; j++)
            {
                Assert.IsTrue(peaks[j].Value < peaks[j - 1].Value && peaks[j].Until > peaks[j - 1].Until);
            }

            // What was the value within the last two seconds. A peak that is the highest only for a moment can be missing.
            var high = values.Where(one => one.Time > now - TimeSpan.FromMilliseconds(1850)).Max(static one => one.Value);
            var highest = values.Where(one => one.Time > now - TimeSpan.FromMilliseconds(2050)).Max(static one => one.Value);
            Assert.IsTrue(peaks[0].Value >= high && peaks[0].Value <= highest, $"{i}: {peaks[0].Value} is not in {high} to {highest}");
            app.Advance(TimeSpan.FromMilliseconds(7));
        }
    }

    [TestMethod]
    [DataRow("en-US", "12.4 of 32 GiB, rising")]
    [DataRow("de-DE", "12,4 of 32 GiB, rising")]
    public void AScreenReader_GetsTheNumberOfTheUser(string culture, string text)
    {
        var meter = Create(12.4);
        meter.Trend = ValueTrend.Rising;
        using var app = new TestApplication(() => new Window("Test") { Content = meter }, new TestOptions { Culture = CultureInfo.GetCultureInfo(culture) });
        var node = app.Find(Role.Meter, "Memory");
        Assert.AreEqual(text, node.Value);
        Assert.AreEqual(new SemanticRange(12.4, 0, 32, 0), node.Node.Range);
    }

    [TestMethod]
    public void AScreenReader_GetsWhatFits()
    {
        var meter = new Meter { Name = "Level", Value = .614 };
        using var app = Show(meter);
        var node = app.Find(Role.Meter, "Level");
        AssertSays("61 %");
        app.Run(() => (meter.Trend, meter.Value) = (ValueTrend.Falling, .3));
        AssertSays("30 %, falling");
        app.Run(() => (meter.Trend, meter.Minimum, meter.Maximum, meter.Value, meter.Unit) = (ValueTrend.Steady, -60, 12, -8.2, "dB"));
        AssertSays("-8.2 dB, steady");
        app.Run(() => (meter.Trend, meter.Minimum, meter.Maximum, meter.Value, meter.Unit, meter.Format) = (ValueTrend.None, 0, 100, 61.25, "%", "0.00"));
        AssertSays("61.25 %");
        app.Run(() => meter.Value = double.NaN);
        AssertSays("No signal");
        Assert.IsNull(node.Node.Range);
        app.Window.Use(new Words());
        app.Turn();
        AssertSays("Kein Signal");
        app.Run(() => (meter.Trend, meter.Value, meter.Format, meter.Unit) = (ValueTrend.Rising, 1234.5, null, "MB"));
        AssertSays("1234.5 von 100 MB, steigt");

        void AssertSays(string text) => Assert.AreEqual(text, node.Value);
    }

    [TestMethod]
    [DoNotParallelize]
    public void AValueFromAnotherThread_AllocatesNothing_AndNeedsNothingWhileItIsHidden()
    {
        var level = new LiveState<double>(0);
        var meter = Create(0).Value(() => level.Value);
        var place = new VStack(meter);
        using var app = Show(place);
        var step = 0;
        Write();
        Write();
        Assert.AreEqual(0, app.Allocations(Write));
        app.Run(() => place.IsVisible = false);
        app.FinishMotion();
        level.Set(1);
        app.Advance(TimeSpan.FromMilliseconds(100));
        var log = Inspection.AppInspector.Get(app.Application).Frames;
        using (log.Listen())
        {
            var work = app.CountWork(Write);
            Assert.AreEqual((0, 0, 0), (work.Frames, work.Scenes, work.RecordedGroups));
            Assert.AreEqual(0, log.GetWakes(TimeSpan.FromSeconds(1)).Wakes);
        }

        level.Set(24);
        app.Run(() => place.IsVisible = true);
        app.Advance(TimeSpan.FromMilliseconds(17));
        Assert.AreEqual(24, meter.Value);
        Assert.AreEqual("24 of 32 GiB", app.Find(Role.Meter).Value);

        void Write()
        {
            for (var i = 0; i < 200; i++)
            {
                level.Set(16 + (16 * Math.Sin(++step / 20d)));
                app.Advance(TimeSpan.FromMilliseconds(17));
            }
        }
    }

    [TestMethod]
    public void TheLight_EndsAtTheValue()
    {
        foreach (var isRightToLeft in new[] { false, true })
        {
            var meter = new Meter { Width = 200, Value = .5 };
            using var app = Show(meter);
            app.Window.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            app.FinishMotion();
            foreach (var value in new[] { .5, .25, .75, 1, 0 })
            {
                app.Run(() => meter.Value = value);
                app.FinishMotion();
                var (first, last) = FindLight(app);
                if (value == 0)
                {
                    Assert.AreEqual(-1, last);
                    continue;
                }

                // It can end in the gap between two marks.
                var bounds = meter.GetSeenBounds();
                Assert.AreEqual(isRightToLeft ? bounds.Right : bounds.Left, isRightToLeft ? last + 1 : first, 1);
                Assert.AreEqual(isRightToLeft ? bounds.Right - (200 * value) : bounds.Left + (200 * value), isRightToLeft ? first : last + 1, 3);
            }
        }
    }

    private static Meter Create(double value) => new() { Name = "Memory", Value = value, Maximum = 32, Unit = "GiB", CautionFrom = 24, FaultFrom = 29, HoldsPeak = true };

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 400, Height = 200, Content = new VStack(content) { HorizontalAlignment = HorizontalAlignment.Start } }, Moving.Options);

    private static void AssertRests(TestApplication app) => Assert.AreEqual(0, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(3))).Frames);

    private static double GetPeak(TestApplication app, Meter meter)
    {
        var scene = app.Window.View!.Scenes.Shown;
        for (var i = 0; i < scene.Groups.Length; i++)
        {
            if (scene.Groups[i] is { PointCount: > 0 } group && group.Number == meter.Number)
            {
                return Math.Round(scene.GetShownPlace(i).Offset.X, 6);
            }
        }

        throw new AssertFailedException("There is no line.");
    }

    /// <summary>Finds the first and the last column with the color of a signal: much more red than blue.</summary>
    private static (int First, int Last) FindLight(TestApplication app)
    {
        var bitmap = app.Capture();
        var columns = Enumerable.Range(0, bitmap.Size.Width).Where(x =>
        {
            var pixel = (6 * bitmap.Stride) + (x * 4);
            return bitmap.Pixels[pixel] - bitmap.Pixels[pixel + 2] > 60;
        }).ToArray();
        return columns is [] ? (-1, -1) : (columns[0], columns[^1]);
    }

    private sealed class Words : UIStrings
    {
        public override string NoSignal => "Kein Signal";

        public override string GetMeasure(string value, string? maximum, string unit) => maximum is null ? $"{value} {unit}" : $"{value} von {maximum} {unit}";

        public override string GetMeasureTrend(string measure, ValueTrend trend) => trend == ValueTrend.Rising ? $"{measure}, steigt" : measure;
    }
}

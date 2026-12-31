// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A meter that goes up, with several colors, and with a start of its own.</summary>
[TestClass]
public sealed class MeterKindTests
{
    private static readonly ColorScale s_zones = ColorScale.Zones((-60, ThemeColor.Ok), (-12, ThemeColor.Caution), (-3, ThemeColor.Fault));

    [TestMethod]
    public void Kinds_LookLikeTimbre() => StateSheet.Capture(
        static () => new HStack(
            Up(-20, static meter => meter.Colors = s_zones),
            Up(2, static meter => (meter.Colors, meter.HoldsPeak, meter.Target) = (s_zones, true, -9)),
            Up(-9, static meter => (meter.FillFrom, meter.Color) = (6, ThemeColor.Chart5)),
            Up(0, static meter => meter.Colors = ColorScale.Blend((-60, ThemeColor.Chart1), (6, ThemeColor.Chart3))),
            new VStack(
                new Meter { Minimum = -50, Maximum = 50, FillFrom = 0, Value = -30, Width = 120 },
                new Meter { Minimum = -50, Maximum = 50, FillFrom = 0, Value = 20, Width = 120 },
                new Meter { Colors = ColorScale.Blend((0, ThemeColor.Chart1), (1, ThemeColor.Chart3)), Value = .8, Target = .5, Width = 120 }) { Spacing = 10 }) { Spacing = 12 },
        new StateSheetOptions
        {
            Scale = 2,
            Densities = [Density.Regular],
            Themes = [Theme.Nocturne, Theme.Aubade, Theme.Marcato],
            Skins = [Skin.Default, new DraftSkin()],
            States = [ControlState.Normal, new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft)],
        }).Verify();

    [TestMethod]
    public void AVerticalOne_KeepsTheContract()
        => ControlContract.Verify(static () => new Meter { Name = "Left", Value = .4, IsVertical = true }, new ContractOptions { Change = static meter => ((Meter)meter).Value = ((Meter)meter).Value == .4 ? .6 : .4 });

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    public void TheLight_IsBetweenItsStartAndTheValue(bool isVertical, bool isRightToLeft)
    {
        var meter = new Meter { IsVertical = isVertical, Color = Colors.Red, Minimum = -50, Maximum = 50, FillFrom = 0, Width = isVertical ? 12 : 200, Height = isVertical ? 200 : 12 };
        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 300, Content = new VStack(meter) { HorizontalAlignment = HorizontalAlignment.Start } }, new TestOptions { HasMotion = true });
        app.Window.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        foreach (var (value, look) in new[] { (30, "..*."), (-30, ".*.."), (0, "...."), (50, "..**"), (-50, "**..") })
        {
            app.Run(() => meter.Value = value);
            app.FinishMotion();
            Assert.AreEqual(look, Look(), $"{value}");
        }

        app.Run(() => (meter.FillFrom, meter.Value) = (double.NaN, 0));
        app.FinishMotion();
        Assert.AreEqual("**..", Look());

        string Look() => string.Concat(new[] { .1, .3, .7, .93 }.Select(fraction => IsLit(fraction) ? '*' : '.'));

        bool IsLit(double fraction)
        {
            var (bitmap, bounds) = (app.Capture(), meter.GetSeenBounds());
            return Enumerable.Range(-2, 5).Any(step =>
            {
                var place = (200 * (isRightToLeft || isVertical ? 1 - fraction : fraction)) + step;
                var (x, y) = isVertical ? (bounds.Center.X, bounds.Top + place) : (bounds.Left + place, bounds.Center.Y);
                var pixel = ((int)y * bitmap.Stride) + ((int)x * 4);
                return bitmap.Pixels[pixel] - bitmap.Pixels[pixel + 2] > 100;
            });
        }
    }

    [TestMethod]
    [DoNotParallelize]
    public void AValue_AllocatesNothing()
    {
        var level = new LiveState<double>(0);
        var meter = Up(0, static meter => (meter.Colors, meter.HoldsPeak, meter.FillFrom) = (s_zones, true, -12)).Value(() => level.Value);
        using var app = TestApplication.Show(meter, new TestOptions { HasMotion = true });
        var step = 0;
        Write();
        Write();
        Assert.AreEqual(0, app.Allocations(Write));

        void Write()
        {
            for (var i = 0; i < 200; i++)
            {
                level.Set(-27 + (33 * Math.Sin(++step / 20d)));
                app.Advance(TimeSpan.FromMilliseconds(17));
            }
        }
    }

    [TestMethod]
    public void Colors_NeedValuesInTheirOrder()
    {
        Assert.ThrowsExactly<ArgumentException>(static () => ColorScale.Zones());
        Assert.ThrowsExactly<ArgumentException>(static () => ColorScale.Zones((1, ThemeColor.Ok), (1, ThemeColor.Fault)));
        Assert.ThrowsExactly<ArgumentException>(static () => ColorScale.Blend((double.NaN, ThemeColor.Ok)));
        Assert.HasCount(1, ColorScale.Blend((3, Colors.Red)).Stops.ToArray());
    }

    [TestMethod]
    [DataRow(false, -5, "Red")]
    [DataRow(false, .5, "Red")]
    [DataRow(false, 1, "Lime")]
    [DataRow(false, 3, "Lime")]
    [DataRow(true, 0, "Red")]
    [DataRow(true, 1, "Lime")]
    [DataRow(true, 3, "Lime")]
    public void AColor_BeginsAtItsValue(bool isBlend, double value, string expected)
    {
        ReadOnlySpan<(double, ThemeColor)> stops = [(0, Colors.Red), (1, Colors.Lime)];
        var range = new ScaledRange(0, 2, ValueScale.Linear);
        var color = LevelShape.GetColor(isBlend ? ColorScale.Blend(stops) : ColorScale.Zones(stops), Theme.Nocturne, range.GetStop(value), range);
        Assert.AreEqual((ThemeColor)(expected == "Red" ? Colors.Red : Colors.Lime), color);
    }

    private static Meter Up(double value, Action<Meter> change)
    {
        var meter = new Meter { Name = "Level", Minimum = -60, Maximum = 6, Value = value, Unit = "dB", IsVertical = true, Height = 120 };
        change(meter);
        return meter;
    }
}

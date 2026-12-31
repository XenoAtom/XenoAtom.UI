// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Reflection;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Pictures that repeat, and the looks of a spinner that are made of them.</summary>
[TestClass]
public sealed class LoopTests
{
    private static readonly SpinnerLook s_own = new(TimeSpan.FromSeconds(1), LoopMark.Bar(24, 24, 0).Opacity(LoopValue.Through((0, 1, LoopEase.Hold), (.5, 0, LoopEase.Hold))));

    public static IEnumerable<object[]> Looks => typeof(SpinnerLooks).GetProperties(BindingFlags.Public | BindingFlags.Static).Select(static look => new object[] { look.Name });

    [TestMethod]
    public void AValue_HasItsNumbersAtItsMoments()
    {
        Assert.AreEqual(3, ((LoopValue)3).GetValue(.7));
        Assert.AreEqual(2.5, LoopValue.Line(2, 4).GetValue(.25), 1e-9);
        Assert.AreEqual(.2, LoopValue.Wave(.2, 1).GetValue(0), 1e-9);
        Assert.AreEqual(1, LoopValue.Wave(.2, 1).GetValue(.5), 1e-9);
        Assert.AreEqual(1, LoopValue.Flash(.2, 1).GetValue(.12), 1e-9);
        var steps = LoopValue.Through((.2, 1, LoopEase.Even), (.4, 3, LoopEase.Hold), (.8, 5, LoopEase.Even));
        Assert.AreEqual(2, steps.GetValue(.3), 1e-9);
        Assert.AreEqual(3, steps.GetValue(.79), 1e-9);

        // From the last one around the end of the loop to the first one.
        Assert.AreEqual(3, steps.GetValue(0), 1e-9);
        Assert.AreEqual(steps.GetValue(.3), steps.GetValue(-1.7), 1e-9);
    }

    [TestMethod]
    public void AValue_RefusesWhatIsNone()
    {
        Assert.ThrowsExactly<ArgumentException>(static () => LoopValue.Through());
        Assert.ThrowsExactly<ArgumentException>(static () => LoopValue.Through((.5, 1), (.4, 1)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => LoopValue.Through((1.1, 1)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => LoopValue.Wave(0, double.NaN));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new LoopPicture(TimeSpan.Zero));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => LoopMark.Dot(1).Ring(0, 5));
        Assert.ThrowsExactly<ArgumentNullException>(static () => new LoopPicture(TimeSpan.FromSeconds(1), (LoopMark)null!));
    }

    [TestMethod]
    [DynamicData(nameof(Looks))]
    public void ALook_MovesEvenly_AndHasNoJerkAtItsEnd(string name)
    {
        var look = GetLook(name);
        const int Steps = 60;
        using var app = Show(look, 48);
        app.Advance(look.Picture.Period);
        var changes = new double[Steps];
        var before = app.Capture();
        for (var i = 0; i < Steps; i++)
        {
            app.Advance(look.Picture.Period / Steps);
            var now = app.Capture();
            changes[i] = GetDifference(before, now);
            before = now;
        }

        // The loop begins again somewhere in these. A jump would change much more at once than the fastest part of the way.
        var sorted = changes.Order().ToArray();
        Assert.IsGreaterThan(0, sorted[Steps / 4], "It stands still for a part of the loop.");
        Assert.IsLessThan(3 * sorted[Steps * 9 / 10], sorted[^1], "It jumps.");
    }

    [TestMethod]
    [DynamicData(nameof(Looks))]
    public void ALook_StaysInItsPlace(string name)
    {
        // What is drawn outside of the bounds of the figure would be left behind on the screen, or cut off.
        var look = GetLook(name);
        using var app = Show(look, 48);
        var bounds = app.Find<Spinner>().Bounds;
        for (var i = 0; i < 12; i++)
        {
            app.Advance(look.Picture.Period / 12);
            var picture = app.Capture();
            var ground = picture.GetRow(0)[..4].ToArray();
            for (var y = 0; y < picture.Height; y++)
            {
                var row = picture.GetRow(y);
                for (var x = 0; x < picture.Width; x++)
                {
                    var isBeside = x + 1 < bounds.Left - 1 || x > bounds.Right + 1 || y + 1 < bounds.Top - 1 || y > bounds.Bottom + 1;
                    Assert.IsFalse(isBeside && !row.Slice(x * 4, 4).SequenceEqual(ground), $"{x}, {y} at {i}");
                }
            }
        }
    }

    [TestMethod]
    public void TheNearestLookCounts_AndThatOfTheSpinnerFirst()
    {
        var (one, other) = (new Spinner { Look = s_own }, new Spinner());
        using var app = TestApplication.Show(new VStack(one, other).Use(SpinnerLooks.Orbit));
        Assert.AreSame(s_own, one.Scope!.GetRenderer(one));
        Assert.AreSame(SpinnerLooks.Orbit, other.Scope!.GetRenderer(other));
        app.Run(() => one.Look = null);
        Assert.AreSame(SpinnerLooks.Orbit, one.Scope!.GetRenderer(one));
    }

    [TestMethod]
    [DynamicData(nameof(Looks))]
    public void ALook_AndOneThatIsUsed_GiveTheSamePicture(string name)
    {
        var look = GetLook(name);
        Assert.AreEqual(0, GetDifference(Capture(new Spinner { Look = look }), Capture(new Spinner().Use(look))));

        static Bitmap Capture(Spinner spinner)
        {
            using var app = TestApplication.Show(new VStack(spinner));
            app.Advance(TimeSpan.FromSeconds(1.33));
            return app.Capture();
        }
    }

    /// <summary>A look can be any renderer, for what no mark describes.</summary>
    [TestMethod]
    public void ARendererThatDrawsFreely_IsALookToo()
    {
        var spinner = new Spinner { Look = new SquareLook() };
        using var app = TestApplication.Show(new VStack(spinner) { HorizontalAlignment = HorizontalAlignment.Start });
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(new SizeF64(30, 20), spinner.Size);
        var pixel = app.Capture().GetRow(10).Slice(4 * 15, 4);
        var color = (ColorRgba8)spinner.Scope!.Theme[ThemeColor.Ok];
        Assert.IsTrue(Math.Abs(pixel[0] - color.R) < 4 && Math.Abs(pixel[1] - color.G) < 4 && Math.Abs(pixel[2] - color.B) < 4);
        app.Run(() => spinner.Look = SpinnerLooks.Dots);
        Assert.AreEqual(new SizeF64(16, 16), spinner.Size);
    }

    [TestMethod]
    public void ItsSize_IsThatOfALine_OrTheOneThatTheAppHasSet()
    {
        var (line, large, wide) = (new Spinner { Look = s_own }, new Spinner { Look = s_own, Height = 64 }, new Spinner { Look = SpinnerLooks.Wave, Height = 48 });
        using var app = TestApplication.Show(new VStack(new HStack(line, large, wide)));
        Assert.AreEqual(new SizeF64(16, 16), line.Size);
        Assert.AreEqual(new SizeF64(64, 64), large.Size);
        Assert.AreEqual(new SizeF64(64, 48), wide.Size);
    }

    [TestMethod]
    public void ItsSpeed_GoesOnFromWhereItIs()
    {
        // It is seen in the first half of a second, and then not.
        var spinner = new Spinner { Look = s_own };
        using var app = TestApplication.Show(new VStack(spinner));
        app.Advance(TimeSpan.FromMilliseconds(1200));
        Assert.IsTrue(IsSeen());
        app.Run(() => spinner.Speed = .1);
        Assert.IsTrue(IsSeen());
        app.Advance(TimeSpan.FromSeconds(2));
        Assert.IsTrue(IsSeen());
        app.Advance(TimeSpan.FromSeconds(1.5));
        Assert.IsFalse(IsSeen());

        app.Run(() => spinner.Speed = 0);
        Assert.AreEqual(0, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(1))).Frames);

        bool IsSeen()
        {
            var picture = app.Capture();
            var row = picture.GetRow((int)spinner.Size.Height / 2);
            return !row.Slice(8 * 4, 4).SequenceEqual(row[^4..]);
        }
    }

    /// <summary>A renderer that makes a spinner of others gives them the look of the first one. This one is already around them.</summary>
    [TestMethod]
    public void AComposedLook_IsNotUsedAgainInItself()
    {
        var look = new FramedLook();
        using var app = TestApplication.Show(new VStack(new Spinner { Look = look }));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(1, look.Count);
    }

    /// <summary>In each theme and size, a look says that something goes on also when it stands still.</summary>
    [TestMethod]
    [DynamicData(nameof(Looks))]
    public void WithLessMotion_EachLookIsSeen_InEachTheme(string name)
    {
        foreach (var theme in (Theme[])[Theme.Nocturne, Theme.Aubade, Theme.Marcato])
        {
            foreach (var height in (double[])[16, 64])
            {
                using var app = new TestApplication(
                    () => new Window("Test") { Content = new Plate(new Spinner { Look = GetLook(name), Height = height }).Use(theme) },
                    new TestOptions { SystemSettings = new() { HasReducedMotion = true } });
                var empty = app.Capture();

                // The weakest moment of the fade is in the middle of its three seconds.
                for (var i = 0; i < 6; i++)
                {
                    app.Advance(TimeSpan.FromSeconds(.5));
                    var picture = app.Capture();
                    var (largest, seen) = (0, 0);
                    for (var y = 0; y < picture.Height; y++)
                    {
                        var (row, ground) = (picture.GetRow(y).ToArray(), empty.GetRow(y).ToArray());
                        for (var x = 0; x < row.Length; x++)
                        {
                            var difference = Math.Abs(row[x] - ground[x]);
                            (largest, seen) = (Math.Max(largest, difference), seen + (difference > 24 ? 1 : 0));
                        }
                    }

                    Assert.IsTrue(largest > 48 && seen > height, $"{theme.Name}, {height} high, {(i + 1) * .5} s: {largest}, {seen}");
                }
            }
        }
    }

    [TestMethod]
    public void WithLessMotion_ItOnlyFades()
    {
        using var app = new TestApplication(static () => new Window("Test") { Content = new VStack(new Spinner { Look = SpinnerLooks.Orbit, Name = "Loading" }) }, new TestOptions { SystemSettings = new() { HasReducedMotion = true } });
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsTrue(app.Find<Spinner>().States.HasFlag(XenoAtom.UI.Accessibility.SemanticStates.Busy));
        var work = app.CountWork(() => app.Advance(TimeSpan.FromSeconds(1)));
        Assert.IsTrue(work.Frames is >= 19 and <= 21, $"{work}");

        // The same part of the fade has the same picture, wherever the loop would be.
        var picture = app.Capture();
        app.Advance(TimeSpan.FromSeconds(3));
        Assert.AreEqual(0, GetDifference(picture, app.Capture()));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsGreaterThan(0, GetDifference(picture, app.Capture()));
    }

    [TestMethod]
    public void OnAButtonWithAColor_ItHasTheColorOfTheText()
    {
        var (plain, main) = (new Spinner { Look = s_own, Speed = 0 }, new Spinner { Look = s_own, Speed = 0 });
        using var app = TestApplication.Show(new VStack(new Button(plain), new Button(main) { Kind = ButtonKind.Primary }));
        app.Advance(TimeSpan.FromSeconds(1));
        AssertColor(ThemeColor.Signal, plain);
        AssertColor(ThemeColor.OnAccent, main);
        app.Run(() => main.Color = ThemeColor.Ok);
        AssertColor(ThemeColor.Ok, main);

        void AssertColor(ThemeColor expected, Spinner spinner)
        {
            var place = new RectF64(spinner.GetPositionInWindow(), spinner.Bind.Size.Peek()).Center;
            var pixel = app.Capture().GetRow((int)place.Y).Slice((int)place.X * 4, 4);
            var color = (ColorRgba8)spinner.Scope!.Theme[expected];

            // The linear colors of a scene are rounded once more on their way to a picture.
            Assert.IsLessThan(4, Math.Max(Math.Abs(color.R - pixel[0]), Math.Max(Math.Abs(color.G - pixel[1]), Math.Abs(color.B - pixel[2]))), $"{color} {pixel[0]} {pixel[1]} {pixel[2]}");
        }
    }

    [TestMethod]
    [DoNotParallelize]
    public void WhileItSpins_NothingIsAllocated()
    {
        using var app = TestApplication.Show(new VStack([.. Looks.Select(static look => (Visual)new Spinner { Look = GetLook((string)look[0]) })]));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(0, app.Allocations(() => app.Advance(TimeSpan.FromMilliseconds(100))));
    }

    [TestMethod]
    public void AWeakMark_HasTheSameShareOfTheContrast_InEachTheme()
    {
        foreach (var theme in (Theme[])[Theme.Nocturne, Theme.Aubade, Theme.Marcato])
        {
            var (color, ground) = (theme[ThemeColor.Signal], theme[ThemeColor.Plate]);
            var contrast = LoopPainter.GetContrast(color, ground);
            var weak = LoopPainter.GetContrast(Color.Lerp(ground, color, LoopPainter.GetAlpha(.32, contrast), ColorSpace.Linear), ground);
            Assert.AreEqual(.32, Math.Log(weak) / Math.Log(contrast), .01, $"{contrast} {weak}");
        }
    }

    [TestMethod]
    [DataRow("Bounce", true)]
    [DataRow("Swell", true)]
    [DataRow("Comet", false)]
    public void WhatGoesInTheDirectionOfReading_IsMirrored(string name, bool isMirrored)
    {
        var (there, back) = (Capture(FlowDirection.LeftToRight), Capture(FlowDirection.RightToLeft));
        double same = GetDifference(there, back), mirrored = 0;
        for (var y = 0; y < there.Height; y++)
        {
            for (var x = 0; x < there.Width; x++)
            {
                mirrored += Math.Abs(there.GetRow(y)[4 * x] - back.GetRow(y)[4 * (there.Width - 1 - x)]);
            }
        }

        Assert.AreEqual(isMirrored, mirrored < same, $"{same} {mirrored}");

        Bitmap Capture(FlowDirection direction)
        {
            using var app = TestApplication.Show(new Spinner { Look = GetLook(name), Height = 64 }.FlowDirection(direction));
            app.Advance(TimeSpan.FromSeconds(1.33));
            return app.Capture();
        }
    }

    private sealed class FramedLook : ComposedRenderer<Spinner>
    {
        public int Count { get; private set; }

        protected override Visual Build(Spinner control)
        {
            Assert.IsLessThan(5, ++Count, "It is made in itself.");
            return new Plate(new Spinner().Look(() => control.Look));
        }
    }

    private sealed class SquareLook : ControlRenderer<Spinner>
    {
        public override SizeHints Measure(Spinner control, MeasureContext context) => new(new SizeF64(30, 20));

        public override void Render(Spinner control, DrawContext context) => context.Fill(context.Bounds, ThemeColor.Ok);
    }

    private static SpinnerLook GetLook(string name) => (SpinnerLook)typeof(SpinnerLooks).GetProperty(name)!.GetValue(null)!;

    private static TestApplication Show(SpinnerLook look, double height)
    {
        var app = TestApplication.Show(new VStack(new Spinner { Look = look, Height = height, Margin = new InsetsF64(12), HorizontalAlignment = HorizontalAlignment.Center }));
        app.Advance(TimeSpan.FromSeconds(1));
        return app;
    }

    private static double GetDifference(Bitmap a, Bitmap b)
    {
        var sum = 0L;
        for (var y = 0; y < a.Height; y++)
        {
            var one = a.GetRow(y);
            var other = b.GetRow(y);
            for (var x = 0; x < one.Length; x++)
            {
                sum += Math.Abs(one[x] - other[x]);
            }
        }

        return sum;
    }
}

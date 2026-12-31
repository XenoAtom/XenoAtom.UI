// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Reflection;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Scenes;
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

    /// <summary>The window thread draws a mark, so an error there would end the app. A formula can be a little below 0 by rounding, and somebody can also say it.</summary>
    [TestMethod]
    public void ASizeBelowZero_DrawsNothing()
    {
        var rounded = LoopValue.Through((0, 10), (.5, 0), (1, 10));
        LoopMark[] marks =
        [
            LoopMark.Dot(rounded), LoopMark.Bar(3, rounded), LoopMark.Bar(rounded, 3, rounded), LoopMark.Arc(rounded, 2, .5), LoopMark.Arc(8, rounded, .5), LoopMark.Arc(8, 2, rounded), LoopMark.Tail(rounded, 2, .5),
            LoopMark.Tail(8, rounded, .5), LoopMark.Wave(rounded, 8, 1, 2), LoopMark.Wave(16, 8, 1, rounded), LoopMark.Icon(Icons.Plus, rounded), LoopMark.Dot(8).Scale(rounded),
            LoopMark.Dot(-4), LoopMark.Bar(-3, 8), LoopMark.Bar(8, -3), LoopMark.Bar(8, 8, -2), LoopMark.Arc(-8, 2, .5), LoopMark.Arc(8, -2, 1), LoopMark.Arc(8, 2, -.5), LoopMark.Tail(8, -2, .5), LoopMark.Wave(16, 8, 1, -2),
            LoopMark.Icon(Icons.Plus, -8), LoopMark.Dot(8).Scale(-1), LoopMark.Dot(8).Opacity(-1),
        ];
        foreach (var rest in (double[])[.49999995, .5, .50000005])
        {
            Assert.IsGreaterThan(-.001, rounded.GetValue(rest));
            foreach (var mark in marks)
            {
                using var app = TestApplication.Show(new Spinner { Look = new SpinnerLook(new LoopPicture(TimeSpan.FromSeconds(1), mark) { RestTime = rest }), Speed = 0, Height = 48 });
                app.Advance(TimeSpan.FromSeconds(1));
                app.Capture();
            }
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

    /// <summary>What is outside of the bounds of a figure is cut off or left behind. What is drawn is compared with them for marks that turn, move and leave the grid.</summary>
    [TestMethod]
    public void WhatAMarkDraws_IsInItsBounds()
    {
        var turn = LoopValue.Line(0, 1);
        var icon = new IconData("M-6 2 L20 8 L2 14 Z") { IsFilled = true };
        LoopMark[] marks =
        [
            LoopMark.Dot(8).X(21), LoopMark.Dot(LoopValue.Wave(2, 9)).Y(-20).Orbit(LoopValue.Line(.1, .4)), LoopMark.Bar(4, 20).Turn(LoopValue.Wave(-.1, .15), new PointF64(0, 12)),
            LoopMark.Bar(12, 6, 1).X(LoopValue.Wave(-9, 14)).Turn(turn), LoopMark.Bar(5, 9).Scale(LoopValue.Wave(.4, 2)).Y(5).Orbit(LoopValue.Line(.9, 1.2)), LoopMark.Arc(9, 3, .3).X(8).Turn(turn),
            LoopMark.Tail(11, 4, .6).Y(-7).Turn(turn), LoopMark.Wave(40, LoopValue.Wave(-20, 26), 2, 3).Turn(LoopValue.Wave(0, .2)), LoopMark.Icon(icon, 18).Turn(LoopValue.Wave(0, .6)).X(6), LoopMark.Icon(Icons.Plus, 30).Y(4),
            LoopMark.Bar(3, 8).Ring(5, LoopValue.Wave(6, 16))[3], LoopMark.Dot(5).Grid(4, 3, 11, static (_, _) => 0)[11],
        ];
        foreach (var isRightToLeft in (bool[])[false, true])
        {
            for (var i = 0; i < marks.Length; i++)
            {
                var picture = new LoopPicture(TimeSpan.FromSeconds(1), marks[i]) { IsDirectional = true };
                var probe = new LoopProbe(context => context.Loop(picture, RectF64.FromSize(76, 76, 48, 48), ThemeColor.Signal)) { Width = 200, Height = 200 };
                using var app = TestApplication.Show(new VStack(probe) { HorizontalAlignment = HorizontalAlignment.Start }.FlowDirection(isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight));
                var node = app.Window.View!.Scenes.Front.Nodes.ToArray().Single(static node => node.Segment.Figure.Painter is not null);
                var bounds = node.Segment.GetBounds().Offset(new SizeF64(node.Offset.X, node.Offset.Y));
                var isSeen = false;
                for (var step = 0; step < 25; step++)
                {
                    app.Advance(picture.Period / 25);
                    var bitmap = app.Capture();
                    var ground = bitmap.GetRow(0)[..4].ToArray();
                    for (var y = 0; y < bitmap.Height; y++)
                    {
                        var row = bitmap.GetRow(y);
                        for (var x = 0; x < bitmap.Width; x++)
                        {
                            if (!row.Slice(x * 4, 4).SequenceEqual(ground))
                            {
                                isSeen = true;
                                Assert.IsTrue(x + 1 > bounds.Left && x < bounds.Right && y + 1 > bounds.Top && y < bounds.Bottom, $"Mark {i}, step {step}: {x}, {y} is not in {bounds}.");
                            }
                        }
                    }
                }

                Assert.IsTrue(isSeen, $"Mark {i}");
            }
        }
    }

    [TestMethod]
    public void AMarkOutsideOfTheGrid_IsCutWhereTheClipIs()
    {
        // The middle of the dot is at 43.
        Assert.IsFalse(IsSeen(RectF64.FromSize(5, 5, 34, 34)), "It leaves the clip.");
        Assert.IsTrue(IsSeen(RectF64.FromSize(39, 10, 20, 24)), "It is not drawn in the clip.");

        static bool IsSeen(RectF64 clip)
        {
            using var app = TestApplication.Show(new VStack(new LoopProbe(context =>
            {
                using (context.Clipping(clip))
                {
                    context.Loop(new LoopPicture(TimeSpan.FromSeconds(1), LoopMark.Dot(8).X(21)), RectF64.FromSize(10, 10, 24, 24), ThemeColor.Signal);
                }
            })));
            var row = app.Capture().GetRow(22);
            return !row.Slice(43 * 4, 4).SequenceEqual(row[..4]);
        }
    }

    [TestMethod]
    [DynamicData(nameof(Looks))]
    public void ALookThatIsScrolledOut_NeedsNoFrame(string name)
    {
        var spinner = new Spinner { Look = GetLook(name), Height = 32 };
        var viewer = new ScrollViewer(new VStack(spinner, new Probe(20, 800))) { Height = 100 };
        using var app = TestApplication.Show(viewer);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsGreaterThan(20, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(1))).Frames);
        app.Run(() => viewer.Offset = new PointF64(0, 33));
        app.FinishMotion();
        Assert.AreEqual(0, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(1))).Frames);
    }

    [TestMethod]
    public void WhatCannotChange_NeedsNoFrame()
    {
        var second = TimeSpan.FromSeconds(1);
        var moving = LoopMark.Dot(LoopValue.Wave(3, 10));
        Check("moving", new Spinner { Look = new SpinnerLook(second, moving) }, false);
        Check("empty", new Spinner { Look = new SpinnerLook(second) });
        Check("always the same", new Spinner { Look = new SpinnerLook(second, LoopMark.Dot(LoopValue.Wave(6, 6)), LoopMark.Bar(3, LoopValue.Through((0, 5), (.5, 5)))) });
        Check("too short", new Spinner { Look = new SpinnerLook(TimeSpan.FromTicks(1), moving) });
        Check("too fast", new Spinner { Look = new SpinnerLook(second, moving), Speed = double.MaxValue });
        Check("clear", new Spinner { Look = new SpinnerLook(second, moving), Color = Colors.Transparent });
        Check("no place", new LoopProbe(context => context.Loop(new LoopPicture(second, moving), RectF64.FromSize(10, 10, 0, 24), ThemeColor.Signal)));

        static void Check(string name, Visual content, bool isStill = true)
        {
            using var app = TestApplication.Show(new VStack(content));
            app.Advance(TimeSpan.FromSeconds(1));
            Assert.AreEqual(isStill, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(1))).Frames == 0, name);
        }
    }

    [TestMethod]
    public void WithoutSpeed_ItStandsWhereItIs_AndGoesOnFromThere()
    {
        var spinner = new Spinner { Look = SpinnerLooks.Comet };
        using var app = TestApplication.Show(new VStack(spinner));
        app.Advance(TimeSpan.FromMilliseconds(700));
        var running = app.Capture();
        app.Run(() => spinner.Speed = 0);
        AssertSame(running, app.Capture());
        app.Advance(TimeSpan.FromMilliseconds(400));
        AssertSame(running, app.Capture());
        app.Run(() => spinner.Speed = 1);
        AssertSame(running, app.Capture());
        app.Advance(TimeSpan.FromMilliseconds(250));
        Assert.AreNotEqual(0, GetDifference(running, app.Capture()));
        app.Advance(TimeSpan.FromMilliseconds(750));
        AssertSame(running, app.Capture());

        // A few edges can differ by the rounding of the time.
        static void AssertSame(Bitmap expected, Bitmap actual) => Assert.IsLessThan(50, GetDifference(expected, actual));
    }

    [TestMethod]
    public void ASmallPicture_HasTheProportionsOfTheOther()
    {
        var second = TimeSpan.FromSeconds(1);
        var wide = new LoopPicture(second, LoopMark.Dot(20)) { Width = 48 };
        Assert.ThrowsExactly<ArgumentException>(() => new SpinnerLook(wide) { SmallPicture = new LoopPicture(second, LoopMark.Dot(20)) { Width = 36 } });
        Assert.IsNotNull(new SpinnerLook(wide) { SmallPicture = new LoopPicture(second, LoopMark.Dot(8)) { Width = 24, Height = 12 } }.SmallPicture);
    }

    /// <summary>Only an icon with a direction is another one from right to left, in a picture that is mirrored and in one that is not.</summary>
    [TestMethod]
    [DataRow(false, false, false)]
    [DataRow(true, false, true)]
    [DataRow(false, true, false)]
    [DataRow(true, true, true)]
    public void AnIcon_IsMirrored_WhenItHasADirection(bool isIconDirectional, bool isPictureDirectional, bool isMirrored)
    {
        var icon = new IconData("M0 0 L16 8 L0 16 Z") { IsFilled = true, IsDirectional = isIconDirectional };
        var look = new SpinnerLook(new LoopPicture(TimeSpan.FromSeconds(1), LoopMark.Icon(icon, 18)) { IsDirectional = isPictureDirectional });
        var spinner = new Spinner { Look = look, Height = 48 };
        using var app = TestApplication.Show(new VStack(spinner) { HorizontalAlignment = HorizontalAlignment.Center });
        app.Advance(TimeSpan.FromSeconds(1));
        var before = app.Capture();
        app.Run(() => spinner.FlowDirection = FlowDirection.RightToLeft);
        Assert.AreEqual(isMirrored, GetDifference(before, app.Capture()) > 1000);
    }

    [TestMethod]
    public void ManyMarks_HaveALimit()
    {
        Assert.HasCount(1024, LoopMark.Dot(2).Grid(32, 32, 1, static (_, _) => 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => LoopMark.Dot(2).Grid(65536, 65536, 1, static (_, _) => 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => LoopMark.Dot(2).Row(1025, 1, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => LoopMark.Dot(2).Ring(1025, 1));
    }

    [TestMethod]
    [DoNotParallelize]
    public void ATailInManyColors_IsKept()
    {
        ThemeColor[] colors = [ThemeColor.Signal, ThemeColor.Ok, ThemeColor.Accent, ThemeColor.Fault, ThemeColor.Ink, ThemeColor.InkSoft];
        var probe = new Probe(10, 10);
        using var app = TestApplication.Show(new VStack([probe, .. colors.Select(static color => new Spinner { Look = SpinnerLooks.Comet, Color = color })]));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(0, app.Allocations(() =>
        {
            for (var i = 0; i < 10; i++)
            {
                probe.Fill = i % 2 == 0 ? ThemeColor.Ok : ThemeColor.Accent;
                app.Turn();
            }
        }));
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

            // The ground shines through a color that is not opaque, so its contrast is a smaller one.
            var clear = color.WithAlpha(.25);
            var clearContrast = LoopPainter.GetContrast(clear, ground);
            Assert.AreEqual(LoopPainter.GetContrast(Color.Lerp(ground, color, .25, ColorSpace.Linear), ground), clearContrast, .001);
            var half = LoopPainter.GetContrast(Color.Lerp(ground, color, .25 * LoopPainter.GetAlpha(.5, clearContrast), ColorSpace.Linear), ground);
            Assert.AreEqual(.5, Math.Log(half) / Math.Log(clearContrast), .01);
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

    private sealed class LoopProbe(Action<DrawContext> draw) : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(100, 100));

        protected override void OnRender(DrawContext context) => draw(context);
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

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Reflection;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What all looks of a progress bar have in common: <see cref="ProgressBarLooks"/> and <see cref="ProgressBarLook"/>.</summary>
[TestClass]
public sealed class ProgressLookTests
{
    private static readonly string[] s_steps = ["Download", "Check", "Install"];

    public static IEnumerable<object[]> Looks => typeof(ProgressBarLooks).GetProperties(BindingFlags.Public | BindingFlags.Static).Select(static look => new object[] { look.Name });

    [TestMethod]
    [DynamicData(nameof(Looks))]
    public void ALook_KeepsTheContract(string name) => ControlContract.Verify(() => Create(name, .4));

    [TestMethod]
    [DynamicData(nameof(Looks))]
    public void ALook_ShowsMore_WhenMoreIsDone(string name)
    {
        foreach (var isRightToLeft in new[] { false, true })
        {
            var bar = Create(name, 0);
            using var app = Show(bar, isRightToLeft: isRightToLeft, hasMotion: false);
            Assert.AreEqual(0, CountSignal(app), "Nothing is done.");
            var last = 0;
            foreach (var value in new[] { .1, .3, .6, .95 })
            {
                app.Run(() => bar.Value = value);
                var seen = CountSignal(app);
                Assert.IsGreaterThan(last, seen, $"{value}");
                last = seen;
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Looks))]
    public void EachState_HasItsOwnPicture(string name)
    {
        var bar = Create(name, .5);
        using var app = Show(bar, hasMotion: false);
        var pictures = new List<(string State, Bitmap Picture)> { ("at work", app.Capture()) };
        Add("a second value", () => bar.SecondValue = .8);
        Add("paused", () => (bar.SecondValue, bar.IsPaused) = (null, true));
        Add("failed", () => (bar.IsPaused, bar.IsFailed) = (false, true));
        Add("done", () => (bar.IsFailed, bar.Value) = (false, 1));
        Add("unknown", () => bar.Value = null);

        void Add(string state, Action change)
        {
            app.Run(change);
            var picture = app.Capture();
            foreach (var (other, before) in pictures)
            {
                Assert.IsFalse(BitmapComparison.Compare(picture, before, tolerance: 4).IsEqual, $"{state} looks as {other}.");
            }

            pictures.Add((state, picture));
        }
    }

    [TestMethod]
    [DynamicData(nameof(Looks))]
    public void WhatWaitsBeforeItBegins_IsSeen(string name)
    {
        var bar = Create(name, 0);
        using var app = Show(bar, hasMotion: false);
        var ready = app.Capture();
        app.Run(() => bar.IsPaused = true);
        var paused = app.Capture();
        app.Run(() => (bar.IsPaused, bar.IsFailed) = (false, true));
        var failed = app.Capture();
        Assert.IsFalse(BitmapComparison.Compare(ready, paused, tolerance: 4).IsEqual, "Paused");
        Assert.IsFalse(BitmapComparison.Compare(ready, failed, tolerance: 4).IsEqual, "Failed");
        Assert.IsGreaterThan(0, CountSignal(app), "The color of a failure.");
    }

    [TestMethod]
    [DataRow(nameof(ProgressBarLooks.Solid))]
    [DataRow(nameof(ProgressBarLooks.Stripes))]
    [DataRow(nameof(ProgressBarLooks.Gradient))]
    [DataRow(nameof(ProgressBarLooks.Leaning))]
    public void NothingLiesBelowASign(string name)
    {
        // The rest is darker than the plate, and the sign is lighter. So nothing in its square may be darker than the plate, also with a second value.
        var bar = Create(name, .5);
        using var app = Show(bar, hasMotion: false);
        foreach (var isFailed in new[] { false, true })
        {
            app.Run(() => (bar.IsPaused, bar.IsFailed) = (!isFailed, isFailed));
            var picture = app.Capture();
            var (plate, middle) = (GetLight(330, 90), (int)bar.Bounds.Center.Y);
            for (var x = 143; x < 149; x++)
            {
                for (var y = middle - 3; y < middle + 3; y++)
                {
                    Assert.IsGreaterThanOrEqualTo(plate - 2, GetLight(x, y), $"{x}, {y}, failed {isFailed}");
                }
            }

            Assert.IsLessThan(plate - 2, GetLight(250, middle) + GetLight(251, middle) + GetLight(252, middle) + GetLight(253, middle) + GetLight(254, middle) - (4 * plate), "The rest is there.");

            int GetLight(int x, int y) => picture.Pixels[(y * picture.Stride) + (x * 4) + 1];
        }
    }

    [TestMethod]
    public void TheNumber_IsThereAlsoWithLargeTexts()
    {
        var bar = Create(nameof(ProgressBarLooks.Percent), .2);
        using var app = Show(bar, hasMotion: false);
        app.Run(() => app.Window.Use(Theme.Nocturne with { TextScale = 2 }));
        var before = app.Capture();
        Assert.IsGreaterThan(30, bar.Size.Height);
        app.Run(() => bar.Value = .21);
        var after = app.Capture();

        // The number in the middle is another one. The front of the filling is far away from it.
        var changed = 0;
        for (var y = 0; y < (int)bar.Size.Height; y++)
        {
            for (var x = 110; x < 190; x++)
            {
                changed += before.Pixels[(y * before.Stride) + (x * 4)] != after.Pixels[(y * after.Stride) + (x * 4)] ? 1 : 0;
            }
        }

        Assert.IsGreaterThan(5, changed);
    }

    [TestMethod]
    public void ASignWithItsNumber_IsInOnePiece()
    {
        for (var front = 0; front <= 150; front++)
        {
            var start = PercentProgressLook.GetStart(150, 50, front);
            Assert.IsTrue(start >= 0 && start + 50 <= 150, $"{front}: {start} is outside.");
            Assert.IsTrue(front <= start - 7 || front >= start + 57, $"{front} goes through {start}.");
        }

        Assert.AreEqual(50, PercentProgressLook.GetStart(150, 50, 20), "In the middle when it can be.");
        Assert.AreEqual(5, PercentProgressLook.GetStart(60, 50, 30), "Without room at both sides it stays in the middle.");
    }

    [TestMethod]
    [DynamicData(nameof(Looks))]
    public void WhatWaits_NeedsNoFrame(string name)
    {
        foreach (var isUnknown in new[] { false, true })
        {
            var bar = Create(name, isUnknown ? null : .5);
            using var app = Show(bar);
            app.Advance(TimeSpan.FromSeconds(2));
            foreach (var stop in new Action[] { () => bar.IsPaused = true, () => (bar.IsPaused, bar.IsFailed) = (false, true), () => (bar.IsFailed, bar.Speed) = (false, 0) })
            {
                app.Run(stop);
                app.FinishMotion();
                Assert.AreEqual(0, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(2))).Frames, $"{isUnknown}, {bar.IsPaused}, {bar.IsFailed}");
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Looks))]
    public void WhatRepeats_IsNoWorkOfTheApp(string name)
    {
        var bar = Create(name, null);
        using var app = Show(bar);
        app.Advance(TimeSpan.FromSeconds(1));
        var work = app.CountWork(() => app.Advance(TimeSpan.FromSeconds(2)));
        Assert.AreEqual((0, 0), (work.Scenes, work.RecordedGroups));
        Assert.IsGreaterThan(100, work.Frames);
    }

    [TestMethod]
    [DoNotParallelize]
    [DynamicData(nameof(Looks))]
    public void AValueThatChanges_AllocatesNothing(string name)
    {
        var bar = Create(name, .1);
        using var app = Show(bar);
        app.Advance(TimeSpan.FromSeconds(1));
        for (var round = 0; round < 2; round++)
        {
            Change();
        }

        Assert.AreEqual(0, app.Allocations(Change));

        void Change()
        {
            for (var i = 0; i < 60; i++)
            {
                bar.Value = .1 + (i % 30 * .02);
                app.Turn();
                app.Advance(TimeSpan.FromMilliseconds(16));
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Looks))]
    public void TheEnd_IsSeenOnce_AndOnlyWhenTheBarHasSeenTheLastStep(string name)
    {
        var (quiet, seen) = (Create(name, 1), Create(name, .9));
        Bitmap? made;
        using (var app = Show(quiet))
        {
            made = app.Capture();
            Assert.AreEqual(0, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(2))).Frames);
        }

        using (var app = Show(seen))
        {
            app.Advance(TimeSpan.FromSeconds(1));
            seen.Value = 1;
            app.Turn();
            app.Advance(TimeSpan.FromSeconds(2));
            var full = app.Capture();
            Assert.AreEqual(0, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(2))).Frames);

            // A bar that was made full looks the same afterwards.
            var comparison = BitmapComparison.Compare(full, made!, tolerance: 1);
            Assert.IsTrue(comparison.IsEqual, comparison.ToString());
        }
    }

    [TestMethod]
    [DataRow(nameof(ProgressBarLooks.Steps))]
    [DataRow(nameof(ProgressBarLooks.Gradient))]
    public void TheFilling_StandsStill_WhileItsWindowOpens(string name)
    {
        // What the bar shows on its way has the same pixels as the full one, up to its front.
        var bar = Create(name, .1);
        bar.Look = bar.Look is GradientProgressLook ? new GradientProgressLook(ThemeColor.Chart5, ThemeColor.Signal) { Glows = false, DoneColor = ThemeColor.Inherited } : bar.Look;
        using var app = Show(bar, scale: 2);
        app.Advance(TimeSpan.FromSeconds(1));
        app.Run(() => bar.Value = .99);
        app.FinishMotion();
        var full = app.Capture();
        app.Run(() => bar.Value = .3);
        app.FinishMotion();
        bar.Value = .8;
        app.Turn();
        var row = (int)((bar.Bounds.Top + 3) * 2);
        for (var i = 0; i < 12; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(17));
            var picture = app.Capture();
            for (var x = 20; x < .25 * 2 * bar.Bounds.Width; x++)
            {
                var at = (row * picture.Stride) + (x * 4);
                Assert.AreEqual(full.Pixels[at], picture.Pixels[at], 1.0, $"Frame {i}, {x}");
            }
        }
    }

    [TestMethod]
    public void WhenAValueComes_ThePieceRunsOut_AndThenItRests()
    {
        foreach (var look in new ControlRenderer<ProgressBar>?[] { null, ProgressBarLooks.Solid, DraftProgressBar.Default })
        {
            var bar = new ProgressBar { Width = 300, Look = look };
            using var app = Show(bar);

            // In the middle of its way.
            app.Advance(TimeSpan.FromMilliseconds(1500 - (ApplicationInfo.GetTime(bar.SystemWindow!.Application!.TimeProvider).TotalMilliseconds % 1500) + 700));
            var before = CountSignal(app);
            Assert.IsGreaterThan(50, before);
            app.Run(() => bar.Value = 0);
            Assert.AreEqual(before, CountSignal(app), .1 * before, "It is still there.");
            app.Advance(TimeSpan.FromMilliseconds(400));
            Assert.IsGreaterThan(20, CountSignal(app));
            app.Advance(TimeSpan.FromMilliseconds(500));
            Assert.AreEqual(0, CountSignal(app));
            Assert.AreEqual(0, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(2))).Frames);
        }
    }

    [TestMethod]
    public void TheNearestLookCounts_AndThatOfTheBarFirst()
    {
        var (one, other) = (new ProgressBar { Look = ProgressBarLooks.Wave }, new ProgressBar());
        using var app = TestApplication.Show(new VStack(one, other).Use(ProgressBarLooks.Dots));
        Assert.AreSame(ProgressBarLooks.Wave, one.Scope!.GetRenderer(one));
        Assert.AreSame(ProgressBarLooks.Dots, other.Scope!.GetRenderer(other));
        app.Run(() => one.Look = null);
        Assert.AreSame(ProgressBarLooks.Dots, one.Scope!.GetRenderer(one));
    }

    [TestMethod]
    public void AScreenReader_HearsTheStep_AndThatItWaits()
    {
        var bar = new ProgressBar { Name = "Update", Steps = s_steps, Value = .5 };
        using var app = TestApplication.Show(bar, new TestOptions { Culture = CultureInfo.InvariantCulture });
        Assert.AreEqual("Check, step 2 of 3, 50 %", GetValue());
        app.Run(() => bar.IsPaused = true);
        Assert.AreEqual($"Check, step 2 of 3, 50 %, {UIStrings.English.Paused}", GetValue());
        app.Run(() => (bar.IsPaused, bar.Value) = (false, 1));
        Assert.AreEqual("100 %", GetValue());
        app.Run(() => (bar.Steps, bar.Value, bar.IsPaused) = (null, null, true));
        Assert.AreEqual(UIStrings.English.Paused, GetValue());

        string? GetValue()
        {
            var semantics = default(Semantics);
            bar.Describe(ref semantics);
            return semantics.Value;
        }
    }

    [TestMethod]
    public void TheLastStep_IsSaidUntilAllIsDone()
    {
        var bar = new ProgressBar { Steps = s_steps, Value = Math.BitDecrement(1d) };
        using var app = TestApplication.Show(bar, new TestOptions { Culture = System.Globalization.CultureInfo.InvariantCulture });
        StringAssert.Contains(app.Find(Role.ProgressBar).Value, s_steps[^1]);
    }

    [TestMethod]
    [DynamicData(nameof(Looks))]
    public void ABarThatIsStopped_CanGetAValue(string name)
    {
        foreach (var speed in new[] { 0, 1e-12 })
        {
            var bar = Create(name, null);
            using var app = Show(bar);
            app.Advance(TimeSpan.FromMilliseconds(300));
            app.Run(() => bar.Speed = speed);
            app.Advance(TimeSpan.FromMilliseconds(300));
            app.Run(() => bar.Speed = 1);
            app.Run(() => (bar.Speed, bar.Value) = (speed, .4));
            app.Advance(TimeSpan.FromMilliseconds(500));
            Assert.IsGreaterThan(0, CountSignal(app));
        }
    }

    [TestMethod]
    public void ANumberWithoutRoom_IsNotThere()
    {
        // All of them end in their place, with a sign and without one.
        foreach (var isPaused in new[] { false, true })
        {
            foreach (var width in new[] { 60, 40, 30, 20, 8 })
            {
                var bar = new ProgressBar { Look = ProgressBarLooks.Percent, Value = .42, Width = width, IsPaused = isPaused };
                using var app = Show(new HStack(new TextBlock { Width = 40 }, bar));
                var (bitmap, bounds) = (app.Capture(), bar.GetSeenBounds());
                var row = (int)bounds.Center.Y;
                var plate = bitmap.Pixels[(row * bitmap.Stride) + 4];
                for (var y = (int)bounds.Top; y < bounds.Bottom; y++)
                {
                    for (var x = 0; x < bitmap.Width; x++)
                    {
                        if (x < bounds.Left - 1 || x > bounds.Right)
                        {
                            Assert.AreEqual(plate, bitmap.Pixels[(y * bitmap.Stride) + (x * 4)], 3.0, $"{width}, {isPaused}, {x}, {y}");
                        }
                    }
                }
            }
        }
    }

    [TestMethod]
    [DataRow(nameof(ProgressBarLooks.Solid), 22)]
    [DataRow(nameof(ProgressBarLooks.Leaning), 8)]
    public void TheFilling_EndsBeforeItsSign_AtEachValue(string name, int height)
    {
        // Draft has the same places as the one of Timbre.
        foreach (var isRightToLeft in new[] { false, true })
        {
            var bar = Create(name, .5);
            (bar.Width, bar.Height, bar.IsFailed) = (200, height, true);
            using var app = Show(bar, isRightToLeft: isRightToLeft, hasMotion: false);
            foreach (var value in new[] { 0, .001, .05, .07, .5, .93, .995, 1 })
            {
                app.Run(() => bar.Value = value);

                // Between the filling and the sign is a column without the color, and the sign itself is a cross and no block.
                var (picture, bounds, row) = (app.Capture(), bar.GetSeenBounds(), 0);
                var columns = new int[(int)bounds.Width];
                for (var x = 0; x < columns.Length; x++)
                {
                    for (row = (int)bounds.Top; row < (int)bounds.Bottom; row++)
                    {
                        var at = (row * picture.Stride) + (((int)bounds.Left + x) * 4);
                        columns[x] += picture.Pixels[at + 2] - picture.Pixels[at + 1] > 40 || picture.Pixels[at] - picture.Pixels[at + 1] > 40 ? 1 : 0;
                    }
                }

                if (isRightToLeft)
                {
                    Array.Reverse(columns);
                }

                var end = Array.FindLastIndex(columns, static count => count > 0);
                Assert.IsTrue(end > 5, $"{value}: nothing is there.");
                var sign = columns.AsSpan(end - 6, 7).ToArray().Sum();
                Assert.IsLessThan(7 * height * .8, sign, $"{value}, {isRightToLeft}: the sign is covered: {string.Join(' ', columns)}");
                Assert.IsTrue(value == 0 || columns.AsSpan(Math.Max(0, end - 14), 14).Contains(0), $"{value}, {isRightToLeft}: no space before the sign: {string.Join(' ', columns)}");
            }
        }
    }

    [TestMethod]
    public void MoreBlocksThanAPictureCanRepeat_AreFewerAndWider()
    {
        var bar = new ProgressBar { Look = new BlockProgressLook { BlockWidth = 1, Space = 1 }, Width = 2101, Value = .4 };
        using var app = Show(bar);
        app.Run(() => bar.Value = null);
        app.Advance(TimeSpan.FromMilliseconds(500));
        Assert.IsGreaterThan(0, CountSignal(app));
    }

    [TestMethod]
    public void Blocks_KeepTheirSpace_InEachLength()
    {
        for (var length = 1.0; length < 200; length += .5)
        {
            foreach (var (block, space) in new[] { (10.0, 3.0), (1.0, 3.0), (12.0, 3.0), (12.0, 12.0), (1.0, 1.0) })
            {
                var row = BlockRow.Get(length, block, space);
                Assert.IsTrue(row.Length > 0 && row.Length <= Math.Min(block, length), $"{length}, {block}, {space}: {row}");
                Assert.AreEqual(length, ((row.Count - 1) * row.Pitch) + row.Length, row.Count == 1 ? length : 1e-9);
                Assert.IsTrue(row.Count == 1 || row.Pitch - row.Length >= (space / 2) - 1e-9, $"{length}, {block}, {space}: {row}");
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Looks))]
    public void ABarThatIsLow_DrawsNothingBelowIt(string name)
    {
        var bar = Create(name, .5);
        (bar.Height, bar.VerticalAlignment) = (14, VerticalAlignment.Top);
        using var app = Show(new HStack(bar) { Height = 60 }, hasMotion: false);

        // While it is at work, some of them have a glow around their front.
        foreach (var change in new Action[] { () => bar.IsPaused = true, () => bar.IsFailed = true })
        {
            app.Run(change);
            var (picture, bounds) = (app.Capture(), bar.GetSeenBounds());
            Assert.AreEqual(14, bounds.Height);
            for (var y = (int)bounds.Bottom + 1; y < 60; y++)
            {
                for (var x = 0; x < 320; x++)
                {
                    Assert.AreEqual(picture.Pixels[(90 * picture.Stride) + (330 * 4)], picture.Pixels[(y * picture.Stride) + (x * 4)], 3.0, $"{x}, {y}");
                }
            }
        }
    }

    [TestMethod]
    public void Steps_HaveASign_WhenTheyStop()
    {
        // Without names, at the last step, and when nobody knows the step.
        foreach (var (steps, value) in new[] { ((string[]?)null, (double?)0), (null, .5), (null, null), (s_steps, 0), (s_steps, 1), (s_steps, null) })
        {
            var bar = new ProgressBar { Look = ProgressBarLooks.Steps, Steps = steps, Value = value, Width = 300, Color = ThemeColor.InkSoft };
            using var app = Show(bar, hasMotion: false);
            var before = app.Capture();
            app.Run(() => bar.IsPaused = true);
            var paused = app.Capture();
            app.Run(() => (bar.IsPaused, bar.IsFailed) = (false, true));
            Assert.IsFalse(BitmapComparison.Compare(before, paused, tolerance: 4).IsEqual, $"Paused, {steps?.Length}, {value}");
            Assert.IsFalse(BitmapComparison.Compare(before, app.Capture(), tolerance: 4).IsEqual, $"Failed, {steps?.Length}, {value}");
        }
    }

    [TestMethod]
    public void AThinBarThatHasFailed_IsNeverFull()
    {
        foreach (var value in new double?[] { null, 1 })
        {
            var bar = new ProgressBar { Look = ProgressBarLooks.Line, Value = value, Width = 300 };
            using var app = Show(bar, hasMotion: false);
            app.Run(() => bar.IsFailed = true);
            var (picture, bounds) = (app.Capture(), bar.GetSeenBounds());
            var plate = picture.Pixels[(90 * picture.Stride) + (330 * 4) + 1];
            Assert.AreEqual(plate, picture.Pixels[((int)bounds.Center.Y * picture.Stride) + (((int)bounds.Right - 2) * 4) + 1], 3.0, $"{value}");
            Assert.IsGreaterThan(50, CountSignal(app));
        }
    }

    [TestMethod]
    [DynamicData(nameof(Looks))]
    public void WhatEndsWhileTheBarIsHidden_IsNoNewsLater(string name)
    {
        foreach (var value in new double?[] { .7, null })
        {
            var bar = Create(name, value);
            using var app = Show(bar);
            app.Advance(TimeSpan.FromSeconds(1));
            app.Run(() => bar.IsVisible = false);
            app.Run(() => bar.Value = 1);
            app.Advance(TimeSpan.FromSeconds(3));
            app.Run(() => bar.IsVisible = true);
            app.Advance(TimeSpan.FromMilliseconds(280));
            Assert.AreEqual(0, app.CountWork(() => app.Advance(TimeSpan.FromMilliseconds(450))).Frames, $"{value}");
        }
    }

    [TestMethod]
    [DynamicData(nameof(Looks))]
    public void WithLessMotion_NothingRepeats(string name)
    {
        var bar = Create(name, null);
        using var app = Show(bar);
        app.System.HasReducedMotion = true;
        app.Turn();
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsGreaterThan(0, CountSignal(app));
        Assert.AreEqual(0, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(2))).Frames);
    }

    [TestMethod]
    [DataRow(nameof(ProgressBarLooks.Solid))]
    [DataRow(nameof(ProgressBarLooks.Leaning))]
    [DataRow(nameof(ProgressBarLooks.Ring))]
    public void WhenAValueComes_TheFillingGrowsFromTheStart(string name)
    {
        // Without its speed the piece is not there while the value comes.
        var bar = Create(name, null);
        bar.Speed = 0;
        using var app = Show(bar);
        app.Advance(TimeSpan.FromSeconds(1));
        bar.Value = .9;
        app.Turn();
        app.Advance(TimeSpan.FromMilliseconds(17));
        var first = CountSignal(app);
        app.FinishMotion();
        Assert.IsLessThan(.8 * CountSignal(app), first);
    }

    [TestMethod]
    [DoNotParallelize]
    public void TheLayoutOfSteps_AllocatesNothing()
    {
        var bar = Create(nameof(ProgressBarLooks.Steps), .5);
        using var app = Show(bar);
        Change();
        Assert.AreEqual(0, app.Allocations(Change));

        void Change()
        {
            for (var i = 0; i < 40; i++)
            {
                bar.Width = 280 + (10 * (i % 3));
                app.Turn();
            }
        }
    }

    [TestMethod]
    public void ANumberOutsideOfTheRange_ThrowsForALook()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new ProgressBarLook { Height = 0 });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new ProgressBarLook { Height = double.NaN });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new ProgressBarLook { Radius = -1 });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new ProgressBarLook { Gap = double.PositiveInfinity });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new StripedProgressLook { Pitch = 1 });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new BlockProgressLook { BlockWidth = 0 });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new WaveProgressLook { WaveLength = 0 });
        Assert.ThrowsExactly<ArgumentException>(static () => new GradientProgressLook(ThemeColor.Signal));
    }

    [TestMethod]
    public void ARoundWindow_CutsTheCorners_AlsoWhileItMoves()
    {
        var piece = new Piece();
        using var app = TestApplication.Show(piece, new TestOptions { Scale = 1 });
        var picture = app.Capture();
        Assert.IsLessThan(60, GetLight(31, 1), "The corner is cut.");
        Assert.IsGreaterThan(200, GetLight(50, 1));
        Assert.IsGreaterThan(200, GetLight(31, 10));
        Assert.IsGreaterThan(200, GetLight(69, 10));
        Assert.IsLessThan(60, GetLight(69, 1));
        Assert.IsLessThan(60, GetLight(72, 10));

        int GetLight(int x, int y) => picture.Pixels[(y * picture.Stride) + (x * 4) + 1];
    }

    private static ProgressBar Create(string name, double? value)
    {
        var look = (ControlRenderer<ProgressBar>)typeof(ProgressBarLooks).GetProperty(name)!.GetValue(null)!;
        return new ProgressBar { Name = "Copying", Look = look, Value = value, Width = look is RingProgressLook ? 48 : 300, Steps = look is StepProgressLook ? s_steps : null };
    }

    private static TestApplication Show(Visual content, double scale = 1, bool isRightToLeft = false, bool hasMotion = true) => new(
        () => new Window("Test")
        {
            Width = 340,
            Height = 100,
            TitleBar = null,
            Content = new VStack(content) { HorizontalAlignment = HorizontalAlignment.Start },
            FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
        },
        new TestOptions { Scale = scale, HasMotion = hasMotion });

    /// <summary>Counts the pixels with much more red than blue or much more blue than green, which only the light of a bar has.</summary>
    private static int CountSignal(TestApplication app)
    {
        var bitmap = app.Capture();
        var count = 0;
        for (var i = 0; i < bitmap.Pixels.Length; i += 4)
        {
            count += bitmap.Pixels[i] - bitmap.Pixels[i + 2] > 60 || bitmap.Pixels[i + 2] - bitmap.Pixels[i + 1] > 60 ? 1 : 0;
        }

        return count;
    }

    /// <summary>A white area behind a round window of 40 x 20 that has moved by 30.</summary>
    private sealed class Piece : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(100, 20));

        protected override void OnRender(DrawContext context)
        {
            context.Fill(context.Bounds, Colors.Black);
            using (context.Moving(1, new PointF64(30, 0)))
            using (context.ClippingRound(RectF64.FromSize(0, 0, 40, 20), 10))
            {
                context.Fill(RectF64.FromSize(-50, 0, 200, 20), Colors.White);
            }
        }
    }
}

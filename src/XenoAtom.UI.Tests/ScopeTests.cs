// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class ScopeTests
{
    // The group that RecordRun gives to a way.
    private const int WayPart = -6;

    private static readonly TimeSpan s_interval = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan s_refresh = new(166_667);

    private static readonly StateSheetOptions s_sheet = new()
    {
        Scale = 2,
        Densities = [Density.Regular],
        Themes = [Theme.Nocturne, Theme.Aubade, Theme.Marcato],
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("Paused", static (app, _) => app.Find<Scope>().Visual.IsPaused = true),
            new("No signal", static (app, _) => app.Advance(TimeSpan.FromSeconds(16))),
        ],
    };

    [TestMethod]
    public void Scope_KeepsTheContract()
    {
        ControlContract.Verify(static () => Create(), new ContractOptions { Change = static scope => ((Scope)scope).Maximum = ((Scope)scope).Maximum == 100 ? 90 : 100 });
        ControlContract.Verify(static () => new Scope { Name = "Nothing" });
    }

    [TestMethod]
    public void Scope_LooksLikeTimbre() => StateSheet.Capture(static () => Create(), s_sheet).Verify();

    [TestMethod]
    [DataRow(200, 1.0)]
    [DataRow(190, 1.0)]
    [DataRow(30, 2.0)]
    public void TheCurve_MovesByTheSameWayInEachFrame(int milliseconds, double scale)
    {
        using var app = Show(out var scope, scale);
        var history = scope.History!;
        app.Advance(TimeSpan.FromSeconds(1));
        var (next, time) = (TimeSpan.Zero, TimeSpan.Zero);
        var (places, heads) = (new List<double>(), new List<double>());
        for (var i = 0; i < 400; i++)
        {
            for (; next <= time; next += TimeSpan.FromMilliseconds(milliseconds))
            {
                history.Add(GetValue(next));
            }

            app.Advance(s_refresh);
            time += s_refresh;
            var (curve, head) = GetPlaces(app, scope);
            places.Add(curve.X);
            heads.Add(head.Y);
        }

        // 346 units of the plot are 59 intervals. The start of the coordinates changes only once in a very long time.
        var way = -346 / (59 * .2) / 60;
        foreach (var (from, to) in places.Zip(places.Skip(1)))
        {
            Assert.AreEqual(way, to - from, .02);
        }

        // The head goes along the curve, so it never jumps: the value changes by 40 at most in a second, which are 34 units.
        foreach (var (from, to) in heads.Skip(30).Zip(heads.Skip(31)))
        {
            Assert.AreEqual(from, to, 1.2);
        }
    }

    [TestMethod]
    public void TheHead_IsWhereTheCurveComesIn()
    {
        using var app = Show(out var scope, 2);
        for (var i = 0; i < 40; i++)
        {
            scope.History!.Add(50 + (45 * Math.Sin(i * .3)));
            for (var j = 0; j < 6; j++)
            {
                app.Advance(TimeSpan.FromMilliseconds(200 / 6d));
                if (i < 10)
                {
                    continue;
                }

                // The line beside the plot, just before the head, is as high as the head.
                var bitmap = app.Capture();
                var bounds = scope.GetSeenBounds();
                var (_, head) = GetPlaces(app, scope);
                var column = (int)((bounds.Left + bounds.Width - 14 - 4) * 2);
                var rows = Enumerable.Range(0, bitmap.Size.Height).Where(y => bitmap.Pixels[(y * bitmap.Stride) + (column * 4)] > 200).ToArray();
                Assert.IsNotEmpty(rows);
                Assert.IsInRange(rows[0] - 20, rows[^1] + 20, head.Y * 2);
            }
        }
    }

    [TestMethod]
    [DataRow(200)]
    [DataRow(330)]
    [DataRow(700)]
    [DataRow(1300)]
    public void WhatIsSeen_DoesNotChangeAnyMore(int milliseconds)
    {
        // Also with values that come late: the picture with a new value is the one without it, at the same moment.
        using var app = Show(out var scope, 1);
        for (var i = 0; i < 30; i++)
        {
            // Each picture is one of a frame for this moment.
            app.Advance(TimeSpan.FromMilliseconds(milliseconds));
            app.Run(app.Window.InvalidateScene);
            var before = app.Capture();
            scope.History!.Add(GetValue(TimeSpan.FromMilliseconds(i * milliseconds)));
            app.Run(app.Window.InvalidateScene);
            var after = app.Capture();

            // The glow of what comes next reaches a little into what is seen, below the head.
            var bounds = scope.GetSeenBounds();
            var head = new Rect32((int)bounds.Right - 14 - 7, 0, (int)bounds.Right - 7, before.Size.Height);

            // A level line alone in a picture has a round end that is a little brighter than with another line beside it.
            var comparison = BitmapComparison.Compare(before, after, tolerance: 13, head);
            Assert.IsTrue(comparison.IsEqual, $"Value {i}: {comparison}");
        }
    }

    [TestMethod]
    public void WhatWasDrawnBefore_IsAsIfItWereDrawnNow()
    {
        // Also at the left side, where a piece goes out: the round end of its line leaves after the piece.
        using var app = Show(out var scope, 1);
        for (var i = 0; i < 150; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(17));
            app.Run(app.Window.InvalidateScene);
            var before = app.Capture();
            app.Run(() => scope.Maximum = 99);
            app.Run(() => scope.Maximum = 100);
            var comparison = BitmapComparison.Compare(before, app.Capture());
            Assert.IsTrue(comparison.IsEqual, $"{i}: {comparison}");
        }
    }

    /// <summary>The curve is drawn in pieces, whose places depend on the clock. Nobody sees where one ends, also not in the glow around both ends of the curve.</summary>
    [TestMethod]
    public void ThePicture_IsTheSameAtEachTime()
    {
        Bitmap? expected = null;
        for (var shift = 0; shift < 20; shift++)
        {
            LiveHistory history = null!;
            using var app = new TestApplication(() =>
            {
                history = new LiveHistory(TimeSpan.FromMilliseconds(100), 40);
                return new Window("Test") { Width = 200, Height = 100, Content = new Scope { Name = "Load", History = history, Maximum = 10, Width = 140, Height = 60 } };
            });
            app.Advance(TimeSpan.FromMilliseconds(shift * 100));
            app.Run(() => history.Fill([5, 5, 5, 5, 5]));
            app.Advance(TimeSpan.FromMilliseconds(1700));
            app.Run(app.Window.InvalidateScene);
            var picture = app.Capture();
            expected ??= picture;

            // The line has an end in each piece, and two that lie on each other are a little brighter at their edges.
            var comparison = BitmapComparison.Compare(expected, picture, tolerance: 20);
            Assert.IsTrue(comparison.IsEqual, $"{shift}: {comparison}");
        }
    }

    /// <summary>The curve holds its last value for a while. The piece before the end draws this line, and it has to stay until the end has left.</summary>
    [TestMethod]
    public void TheEndOfTheCurve_GoesOutWhole()
    {
        // Each of these begins at another part of a piece.
        for (var shift = 0; shift < 800; shift += 50)
        {
            LiveHistory history = null!;
            Scope scope = null!;
            using var app = new TestApplication(() =>
            {
                history = new LiveHistory(TimeSpan.FromMilliseconds(100), 40);
                return new Window("Test") { Width = 200, Height = 100, Content = scope = new Scope { Name = "Load", History = history, Maximum = 10, Width = 140, Height = 60 } };
            });
            app.Advance(TimeSpan.FromMilliseconds(shift));
            app.Run(() => history.Fill([3, 1, 4, 1, 5]));
            app.Advance(TimeSpan.FromMilliseconds(4300));
            for (var i = 0; i < 60; i++)
            {
                app.Advance(TimeSpan.FromMilliseconds(7));
                app.Run(app.Window.InvalidateScene);
                var before = app.Capture();
                app.Run(() => scope.Maximum = 9);
                app.Run(() => scope.Maximum = 10);
                var comparison = BitmapComparison.Compare(before, app.Capture());
                Assert.IsTrue(comparison.IsEqual, $"{shift} ms, {i}: {comparison}");
            }
        }
    }

    [TestMethod]
    public void OnlyTheEndOfTheCurve_IsDrawnAgain()
    {
        using var app = Show(out var scope, 1);
        for (var i = 0; i < 80; i++)
        {
            scope.History!.Add(i % 100);
            app.Advance(s_interval);
        }

        var (kept, made) = (0, 0);
        for (var i = 0; i < 40; i++)
        {
            var before = GetSegments();
            scope.History!.Add(i);
            app.Advance(s_interval);
            var after = GetSegments();
            kept += after.Count(before.Contains);
            made += after.Count(segment => !before.Contains(segment));
        }

        // Of eight or nine tiles, the last one and sometimes the one before it. The way of the head and the words are no pictures.
        Assert.IsLessThanOrEqualTo(2.6, made / 40d, $"{made / 40d} new and {kept / 40d} kept");
        Assert.IsGreaterThan(8, kept / 40d);

        object[] GetSegments()
        {
            var found = new List<object>();
            foreach (ref readonly var node in app.Window.View!.Scenes.Shown.Nodes)
            {
                found.Add(node.Segment);
            }

            return [.. found];
        }
    }

    [TestMethod]
    [DoNotParallelize]
    public void AValue_CostsOneScene_AndNoMemory()
    {
        using var app = Show(out var scope, 1);
        var step = 0;
        Write();
        Write();
        var work = app.CountWork(Write);
        Assert.IsInRange(49, 51, work.Scenes, $"{work}");

        // A scene that comes between two refreshes of the test has a frame of its own.
        Assert.IsInRange(598, 652, work.Frames, $"{work}");
        Assert.AreEqual((0, 0), (work.Measured, work.Arranged));
        Assert.AreEqual(0, app.Allocations(Write));

        void Write()
        {
            // Another thread writes a hundred values in a second. The app hears of five.
            for (var i = 0; i < 1000; i++)
            {
                scope.History!.Add(50 + (40 * Math.Sin(++step / 90d)));
                app.Advance(TimeSpan.FromMilliseconds(10));
            }
        }
    }

    [TestMethod]
    public void WhileNobodySeesIt_NothingRuns_AndThenItHasTheValuesOfNow()
    {
        var place = new VStack();
        Scope scope = null!;
        using var app = new TestApplication(() =>
        {
            place.Add(scope = Create());
            return new Window("Test") { Width = 400, Height = 200, Content = new VStack(place) };
        });
        Write(10);
        app.Run(() => place.IsVisible = false);
        app.FinishMotion();
        Write(5);
        AssertRests(() => app.Run(() => place.IsVisible = true), 0);
        app.ChangeState(WindowState.Hidden);
        app.Advance(TimeSpan.FromSeconds(2));
        AssertRests(() => app.ChangeState(WindowState.None), 2);

        void AssertRests(Action show, int wakes)
        {
            var log = AppInspector.Get(app.Application).Frames;
            using (log.Listen())
            {
                var work = app.CountWork(() => Write(50));
                Assert.AreEqual((0, 0, 0), (work.Frames, work.Scenes, work.RecordedGroups));
                Assert.IsLessThanOrEqualTo(wakes, log.GetWakes(TimeSpan.FromSeconds(10)).Wakes);
            }

            show();
            app.Advance(TimeSpan.FromMilliseconds(34));
            app.Run(app.Window.InvalidateScene);
            var seen = app.Capture();
            Assert.IsTrue(scope.HasSignal);

            // The same picture as one that is made from nothing.
            app.Run(() => (scope.Maximum, scope.Minimum) = (50, 1));
            app.Run(() => (scope.Maximum, scope.Minimum) = (100, 0));
            Assert.IsTrue(BitmapComparison.Compare(seen, app.Capture()).IsEqual);
        }

        void Write(int count)
        {
            for (var i = 0; i < count; i++)
            {
                scope.History!.Add(i * 37 % 100);
                app.Advance(s_interval);
            }
        }
    }

    [TestMethod]
    public void TheWordsNoSignal_AreInTheTree_OnlyWithoutASignal()
    {
        using var app = Show(out var scope, 1);
        Assert.IsTrue(scope.HasSignal);
        Assert.DoesNotContain("No signal", app.GetTree());
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsFalse(scope.HasSignal);
        Assert.Contains("Text \"No signal\"", app.GetTree());
        app.Run(() => scope.History!.Add(20));
        Assert.DoesNotContain("No signal", app.GetTree());
    }

    [TestMethod]
    public void WhenNoValueComes_TheCurveGoesOut_AndAllRests()
    {
        using var app = Show(out var scope, 1);
        var node = app.Find(Role.Chart, "Processor");
        Assert.IsTrue(scope.HasSignal);
        Assert.StartsWith("55 %", node.Value);
        app.Advance(TimeSpan.FromMilliseconds(700));
        Assert.IsTrue(scope.HasSignal);
        app.Advance(TimeSpan.FromMilliseconds(200));
        Assert.IsFalse(scope.HasSignal);
        Assert.AreEqual("No signal", node.Value);

        // The curve still goes out, and then the words are there with one frame.
        Assert.IsGreaterThan(55, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(1))).Frames);
        app.Advance(TimeSpan.FromSeconds(12));
        app.Capture().Verify();
        var log = AppInspector.Get(app.Application).Frames;
        using (log.Listen())
        {
            Assert.AreEqual(0, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(10))).Frames);
            Assert.AreEqual(0, log.GetWakes(TimeSpan.FromSeconds(10)).Wakes);
        }

        // The next value brings it back.
        scope.History!.Add(20);
        app.Advance(TimeSpan.FromMilliseconds(17));
        Assert.IsTrue(scope.HasSignal);
        Assert.StartsWith("20 %", node.Value);
        Assert.IsGreaterThan(20, app.CountWork(() => app.Advance(TimeSpan.FromMilliseconds(600))).Frames);
    }

    [TestMethod]
    public void APause_StandsStill_WhileValuesCome_AndGoesOnWithNow()
    {
        using var app = Show(out var scope, 1);
        Write(10);
        app.Run(() => scope.IsPaused = true);
        var node = app.Find(Role.Chart, "Processor");
        Assert.AreEqual("Paused", node.Value);
        var picture = app.Capture();
        Write(5);
        var work = app.CountWork(() => Write(30));
        Assert.AreEqual((0, 0, 0), (work.Frames, work.Scenes, work.RecordedGroups));
        Assert.IsTrue(BitmapComparison.Compare(picture, app.Capture()).IsEqual);

        // Something that draws it again keeps the picture.
        app.Run(() => scope.Unit = "x");
        app.Run(() => scope.Unit = "%");
        Assert.IsTrue(BitmapComparison.Compare(picture, app.Capture()).IsEqual);
        app.Run(() => scope.IsPaused = false);
        Assert.IsFalse(BitmapComparison.Compare(picture, app.Capture()).IsEqual);
        Assert.IsGreaterThan(55, app.CountWork(() => Write(5)).Frames);

        void Write(int count)
        {
            for (var i = 0; i < count; i++)
            {
                scope.History!.Add(i * 37 % 100);
                app.Advance(s_interval);
            }
        }
    }

    [TestMethod]
    public void WithReducedMotion_ItGoesOneStepForEachValue()
    {
        Scope scope = null!;
        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 120, Content = new VStack(scope = Create()) }, new TestOptions { SystemSettings = new() { HasReducedMotion = true } });
        var work = app.CountWork(() =>
        {
            for (var i = 0; i < 20; i++)
            {
                scope.History!.Add(i * 5);
                app.Advance(s_interval);
            }
        });
        Assert.IsInRange(19, 21, work.Frames, $"{work}");
        app.Capture().Verify();

        // The user wants motion again.
        app.System.HasReducedMotion = false;
        app.Turn();
        Assert.IsGreaterThan(30, app.CountWork(() => app.Advance(TimeSpan.FromMilliseconds(600))).Frames);
    }

    /// <summary>The computer has slept, or the window was hidden: when it is drawn again, the last value is hours old.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AfterALongTimeWithoutAFrame_ThereIsNoSignal(bool isHidden)
    {
        using var app = Show(out var scope, 1);
        if (isHidden)
        {
            app.ChangeState(WindowState.Hidden);
        }

        app.Advance(TimeSpan.FromHours(3));
        app.ChangeState(WindowState.Active);
        app.Run(() => scope.Unit = "W");
        Assert.IsFalse(scope.HasSignal);
        app.Run(() => scope.History!.Add(20));
        app.Advance(TimeSpan.FromMilliseconds(300));
        Assert.IsTrue(scope.HasSignal);
    }

    [TestMethod]
    public void ALongTime_ChangesNothing()
    {
        // The start of the coordinates moves on after eight widths of the screen. Nobody sees it.
        using var app = Show(out var scope, 1);
        var last = GetPlaces(app, scope).Curve.X;
        var jumps = 0;
        for (var i = 0; i < 1000; i++)
        {
            scope.History!.Add(50);
            app.Advance(s_interval);
            var place = GetPlaces(app, scope).Curve.X;
            if (place > last)
            {
                jumps++;
            }
            else
            {
                Assert.AreEqual(-346 / 59d, place - last, .6, $"{i}");
            }

            last = place;
            if (i > 60)
            {
                Assert.IsTrue(IsLineWhole(app, scope), $"{i}");
            }
        }

        Assert.IsInRange(1, 3, jumps);
    }

    private static bool IsLineWhole(TestApplication app, Scope scope)
    {
        var (bitmap, bounds) = (app.Capture(), scope.GetSeenBounds());
        var y = (int)(bounds.Top + 48);
        for (var x = (int)bounds.Left + 1; x < (int)bounds.Right - 20; x++)
        {
            if (Enumerable.Range(y - 2, 4).Max(row => bitmap.Pixels[(row * bitmap.Stride) + (x * 4)]) < 170)
            {
                return false;
            }
        }

        return true;
    }

    private static double GetValue(TimeSpan time) => 50 + (20 * Math.Sin(time.TotalSeconds * 2));

    /// <summary>A scope of 360 to 96 with a curve that is there already.</summary>
    private static Scope Create()
    {
        var history = new LiveHistory(s_interval, 60);
        history.Fill([.. Enumerable.Range(0, 60).Select(static i => 55 + (20 * Math.Sin((i - 59) / 5d)) + (8 * Math.Sin((i - 59) * 1.3)))]);
        return new Scope { Name = "Processor", Maximum = 100, Unit = "%", History = history, Width = 360, Height = 96 };
    }

    private static TestApplication Show(out Scope scope, double scale)
    {
        Scope? created = null;
        var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 120, Content = new VStack(created = Create()) }, scale);
        scope = created!;
        return app;
    }

    /// <summary>Gets where the curve and its head are in the last frame. The words that there is no signal are the third one.</summary>
    private static (PointF64 Curve, PointF64 Head) GetPlaces(TestApplication app, Scope scope)
    {
        var scene = app.Window.View!.Scenes.Shown;
        var found = new List<PointF64>();
        for (var i = 0; i < scene.Groups.Length; i++)
        {
            if (scene.Groups[i] is var group && group.Number == scope.Number && group.Part == WayPart)
            {
                var (offset, bounds) = (scene.GetShownPlace(i).Offset, scope.GetSeenBounds());
                found.Add(new PointF64(offset.X - bounds.Left, offset.Y - bounds.Top));
            }
        }

        Assert.HasCount(3, found);
        return (found[0], found[1]);
    }
}

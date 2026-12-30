// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Live curves with values that come at a bad moment, histories that change, and places that are very small.</summary>
[TestClass]
public sealed class LiveCurveEdgeTests
{
    private static readonly TimeSpan s_interval = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan s_frame = TimeSpan.FromMilliseconds(17);

    private readonly ManualTime _time = new();

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhatHasNoPointYet_DoesNotCountAfterFillOrALongPause(bool isPause)
    {
        var history = new LiveHistory(s_interval, 10, _time);
        history.Add(1);
        _time.Advance(s_interval / 2);
        history.Add(100);
        if (isPause)
        {
            _time.Advance(TimeSpan.FromHours(5));
        }
        else
        {
            history.Fill([]);
        }

        history.Add(2);
        Assert.AreEqual(2, GetPoints(history)[^1].Value);
    }

    [TestMethod]
    public void TheValue_IsNoneOnlyWhenTheCurveHasNoneEither()
    {
        var history = new LiveHistory(s_interval, 10, _time);
        history.Add(1);
        _time.Advance(s_interval / 2);
        history.Add(100);
        _time.Advance(s_interval / 2);
        history.Add(double.NaN);
        Assert.AreEqual((100, 100), (history.Value, GetPoints(history)[^1].Value));
        _time.Advance(s_interval);
        history.Add(double.NaN);
        Assert.AreEqual((double.NaN, double.NaN), (history.Value, GetPoints(history)[^1].Value));
        history.Fill([1, double.PositiveInfinity]);
        Assert.AreEqual((double.NaN, double.NaN), (history.Value, GetPoints(history)[^1].Value));
    }

    /// <summary>The points that the readers know are gone already. The new ones one frame early are better than an empty curve for a frame.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhenAllValuesAreOthers_TheCurveIsNeverEmpty(bool isFill)
    {
        var history = new LiveHistory(s_interval, 4, _time);
        history.Fill([1, 2, 3, 4]);
        using var app = Show(() => new Scope { Name = "Test", Maximum = 10, History = history }, out _);
        app.Run(() =>
        {
            if (isFill)
            {
                history.Fill([5, 6, 7, 8]);
            }
            else
            {
                for (var i = 0; i < history.Capacity + 2; i++)
                {
                    _time.Advance(s_interval);
                    history.Add(9);
                }
            }

            Assert.IsNotEmpty(GetPoints(history));
        });
    }

    [TestMethod]
    public void ASignalThatIsLost_IsLostWithTheNextFrame()
    {
        using var app = Show(static () => Create(s_interval, 10, [1, 5]), out var scope);
        app.Advance(s_interval);
        app.Run(() =>
        {
            scope.History!.Add(double.NaN);
            Assert.AreEqual((5, true), (scope.History.Value, scope.HasSignal));
        });
        app.Advance(s_frame);
        Assert.IsFalse(scope.HasSignal);
    }

    [TestMethod]
    public void AnotherHistory_HasASignalOfItsOwn()
    {
        using var app = Show(static () => Create(s_interval, 10, [1, 5]), out var scope);
        app.Advance(TimeSpan.FromSeconds(2));
        Assert.IsFalse(scope.HasSignal);

        // It has got as many values as the other one.
        app.Run(() => scope.History = Create(s_interval, 10, [1, 5]).History);
        app.Advance(s_frame);
        Assert.IsTrue(scope.HasSignal);

        // A slow one would wait for 40 seconds.
        app.Run(() => scope.History = Create(TimeSpan.FromSeconds(10), 10, [1, 5]).History);
        app.Advance(s_frame);
        app.Run(() => scope.History = Create(s_interval, 10, [1, 5, 6]).History);
        app.Advance(TimeSpan.FromMilliseconds(700));
        Assert.IsFalse(scope.HasSignal);
    }

    [TestMethod]
    public void APause_StaysWhileThePlaceIsAway()
    {
        var place = new VStack();
        using var app = Show(static () => Create(s_interval, 10, [1, 5, 2, 7]), out var scope, place);
        app.Run(() => scope.IsPaused = true);
        var picture = app.Capture();
        app.Run(() => place.Remove(scope));
        app.Run(() => scope.History!.Fill([9, 9, 9, 9]));
        app.Advance(TimeSpan.FromSeconds(1));
        app.Run(() => place.Add(scope));
        app.FinishMotion();
        Assert.IsTrue(BitmapComparison.Compare(picture, app.Capture()).IsEqual);
    }

    /// <summary>The curve is seen a sixteenth of a second later, which is longer than this whole history.</summary>
    [TestMethod]
    public void AVeryFastHistory_FillsTheWholeWidth()
    {
        using var app = Show(static () => Create(TimeSpan.FromMilliseconds(1), 20, []), out var scope);
        for (var i = 0; i < 300; i++)
        {
            scope.History!.Add(5);
            app.Advance(TimeSpan.FromMilliseconds(1));
        }

        Assert.IsTrue(IsLineSeen(app, scope, 20) && IsLineSeen(app, scope, 170) && IsLineSeen(app, scope, 330));
    }

    [TestMethod]
    public void WithReducedMotion_APauseMovesNothing()
    {
        using var app = Show(static () => Create(s_interval, 10, [1, 5, 2, 7]), out var scope, isReduced: true);
        app.Advance(2 * s_interval);
        var before = GetTiles(scope);
        app.Run(() => scope.IsPaused = true);
        Assert.AreEqual(before, GetTiles(scope));
        Assert.AreEqual(346, before.Right, .001);

        (int, int, double Right) GetTiles(Scope control)
        {
            var result = default((int, int, double));
            app.Run(() =>
            {
                using var shape = new ScopeShape(control, RectF64.FromSize(0, 0, 346, 84));
                var (first, last) = shape.GetTiles();
                result = (first, last, shape.Edge);
            });
            return result;
        }
    }

    /// <summary>The clock of an app begins at 0, and what it knows from before is older.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AValueFromBeforeTheClockBegan_CanBeDrawn(bool isReduced)
    {
        using var app = Show(static () => Create(s_interval, 10, []), out var scope, isReduced: isReduced);
        foreach (var gone in new[] { 1, 5, 9, 15, 19 })
        {
            app.Run(() => scope.History!.Fill([5, .. Enumerable.Repeat(double.NaN, gone)]));
            app.Advance(s_frame);
            app.Run(() => scope.IsPaused = true);
            app.Capture();
            app.Run(() => scope.IsPaused = false);
            app.Capture();
        }
    }

    [TestMethod]
    [DataRow(15)]
    [DataRow(16)]
    [DataRow(30)]
    public void AVeryNarrowScope_HasFewPieces_AndRestsSoon(int width)
    {
        using var app = Show(static () => Create(s_interval, 60, [.. Enumerable.Repeat(5d, 60)]), out var scope);
        app.Run(() => scope.Width = width);
        app.FinishMotion();
        app.Run(() =>
        {
            using var shape = new ScopeShape(scope, RectF64.FromSize(0, 6, width - 14, 84));
            var (first, last) = shape.GetTiles();
            Assert.IsLessThan(32, last - first);
        });

        // Its curve is 6 seconds long.
        app.Advance(TimeSpan.FromSeconds(11));
        Assert.AreEqual(0, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(5))).Frames);
    }

    [TestMethod]
    public void ALineAtTheBottom_GlowsBelowItToo()
    {
        using var app = Show(static () => Create(s_interval, 10, [.. Enumerable.Repeat(0d, 10)]), out var scope);
        app.Run(() =>
        {
            using var shape = new ScopeShape(scope, RectF64.FromSize(0, 6, 346, 84));
            var tile = shape.GetTile(shape.GetTiles().First);
            Assert.AreEqual((6 - 12d, 90 + 12d), (tile.Top, tile.Bottom));
        });
    }

    [TestMethod]
    public void ASparkline_StaysInItsPlace_WhenAValueIsLate()
    {
        var history = new LiveHistory(s_interval, 2, _time);
        history.Add(0);
        _time.Advance(1.2 * s_interval);
        history.Add(1.2);
        var line = new Sparkline { Name = "Late", History = history };
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = new VStack(line) });
        app.Run(() =>
        {
            var path = new PathBuilder();
            Assert.IsTrue(SparklineShape.TryCreate(line, RectF64.FromSize(10, 0, 120, 12), 1, path));
            var bounds = path.Build().Bounds;

            // The line from 0 to 1.2 is at 0.2 where the place begins.
            Assert.AreEqual((10d, 130d, 10d), (Math.Round(bounds.Left, 6), Math.Round(bounds.Right, 6), Math.Round(bounds.Bottom, 6)));
        });
    }

    private static HistoryPoint[] GetPoints(LiveHistory history)
    {
        var points = new HistoryPoint[history.Capacity];
        return points[..history.CopyTo(points)];
    }

    private static bool IsLineSeen(TestApplication app, Scope scope, int x)
    {
        var (bitmap, bounds) = (app.Capture(), scope.GetSeenBounds());
        var (left, y) = ((int)bounds.Left + x, (int)(bounds.Top + 48));
        return Enumerable.Range(y - 2, 4).Max(row => bitmap.Pixels[(row * bitmap.Stride) + (left * 4)]) > 170;
    }

    private static Scope Create(TimeSpan interval, int count, double[] values)
    {
        var history = new LiveHistory(interval, count);
        history.Fill(values);
        return new Scope { Name = "Test", Maximum = 10, History = history, Width = 360, Height = 96 };
    }

    private static TestApplication Show(Func<Scope> create, out Scope scope, VStack? place = null, bool isReduced = false)
    {
        Scope? created = null;
        place ??= new VStack();
        var app = new TestApplication(
            () =>
            {
                place.Add(created = create());
                return new Window("Test") { Width = 400, Height = 120, Content = place };
            },
            new TestOptions { SystemSettings = new() { HasReducedMotion = isReduced } });
        scope = created!;
        return app;
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class LiveHistoryTests
{
    private static readonly TimeSpan s_interval = TimeSpan.FromMilliseconds(100);

    private readonly ManualTime _time = new();

    [TestMethod]
    [DataRow(1, 100)]
    [DataRow(16, 96)]
    [DataRow(40, 120)]
    [DataRow(93, 93)]
    [DataRow(100, 100)]
    [DataRow(104, 104)]
    public void ASource_GivesOneValueForEachInterval(int milliseconds, int expected)
    {
        var history = new LiveHistory(s_interval, 50, _time);
        for (var time = 0; time < 10_000; time += milliseconds)
        {
            history.Add(time);
            _time.Advance(TimeSpan.FromMilliseconds(milliseconds));
        }

        var points = Get(history);
        Assert.HasCount(history.Capacity, points);
        var ways = points.Zip(points.Skip(1), static (a, b) => (b.Time - a.Time).TotalMilliseconds).ToArray();

        // It is always the same number of values of the source, the one that is the nearest to the interval.
        Assert.IsTrue(ways.All(way => way == expected), string.Join(" ", ways));
    }

    /// <summary>Live values change with a frame. Until then the number, the curve and its side are those that the readers know, so nothing shows a half of the next frame.</summary>
    [TestMethod]
    public void AValueBeforeTheNextFrame_IsNotThereForAnybody()
    {
        LiveHistory history = null!;
        var other = new LiveState<int>(0);
        using var app = new TestApplication(() =>
        {
            history = new LiveHistory(s_interval, 10);
            history.Fill([1, 1, 5, 5]);
            return new Window("Test") { Content = new VStack(new TextBlock(() => $"{other.Value}"), new Sparkline { Name = "Load", History = history }) };
        });
        app.Advance(TimeSpan.FromSeconds(1));
        app.Run(() => other.Set(1));
        app.Run(() => history.Add(-20));
        app.Run(() =>
        {
            Assert.AreEqual(5, history.Value);
            Assert.AreSequenceEqual([1d, 1, 5, 5], Get(history).Select(static point => point.Value));
            Assert.AreEqual(ValueTrend.Rising, history.GetTrend(.1));
        });
        app.Advance(TimeSpan.FromMilliseconds(20));
        app.Run(() =>
        {
            Assert.AreEqual(-20, history.Value);
            Assert.AreSequenceEqual([1d, 1, 5, 5, -20], Get(history).Select(static point => point.Value));
            Assert.AreEqual(ValueTrend.Falling, history.GetTrend(.1));
        });
    }

    [TestMethod]
    public void ValuesThatComeOften_AreAMean()
    {
        var history = new LiveHistory(s_interval, 10, _time);
        history.Add(5);
        for (var i = 1; i <= 100; i++)
        {
            _time.Advance(TimeSpan.FromMilliseconds(1));
            history.Add(i);
        }

        var points = Get(history);
        Assert.HasCount(2, points);
        Assert.AreEqual(5, points[0].Value);

        // The value for a text is the last one, and not the mean.
        Assert.AreEqual(50.5, points[1].Value);
        Assert.AreEqual(100, history.Value);
    }

    [TestMethod]
    public void NoNumber_IsAGap()
    {
        var history = new LiveHistory(s_interval, 10, _time);
        foreach (var value in new[] { 1, double.NaN, double.PositiveInfinity, 4 })
        {
            history.Add(value);
            _time.Advance(s_interval);
        }

        CollectionAssert.AreEqual(new[] { 1, double.NaN, double.NaN, 4 }, Get(history).Select(static point => point.Value).ToArray());
        CollectionAssert.AreEqual(new (double, double, bool)[] { (-.4, 1, true), (-.3, 1, false), (-.1, 4, true) }, GetCurve(history));
    }

    [TestMethod]
    public void ALateValue_LeavesTheCurveAsItWas()
    {
        var history = new LiveHistory(s_interval, 10, _time);
        history.Add(1);
        _time.Advance(TimeSpan.FromMilliseconds(125));
        history.Add(2);
        _time.Advance(TimeSpan.FromMilliseconds(300));
        history.Add(3);
        _time.Advance(TimeSpan.FromMilliseconds(600));
        history.Add(4);

        // It stays at the value, and only the last 125 ms go to the next one. A longer pause is a gap.
        CollectionAssert.AreEqual(
            new (double, double, bool)[] { (-1.025, 1, true), (-.9, 2, false), (-.725, 2, false), (-.6, 3, false), (-.2, 3, false), (0, 4, true) },
            GetCurve(history));
    }

    [TestMethod]
    public void Fill_TakesTheLastOnes()
    {
        var history = new LiveHistory(s_interval, 10, _time);
        history.Add(-1);
        history.Fill([.. Enumerable.Range(0, 100).Select(static i => (double)i)]);
        var points = Get(history);
        Assert.HasCount(history.Capacity, points);
        Assert.AreEqual((99d, 100 - history.Capacity), (points[^1].Value, points[0].Value));
        Assert.AreEqual(-(history.Capacity - 1) * s_interval, points[0].Time - points[^1].Time);
        Assert.AreEqual(99, history.Value);
        Assert.HasCount(4, GetLast(history, 4));
        history.Fill([]);
        Assert.IsEmpty(Get(history));
        Assert.IsTrue(double.IsNaN(history.Value));
        history.Add(3);
        _time.Advance(s_interval);
        history.Add(4);
        CollectionAssert.AreEqual(new[] { 3d, 4 }, Get(history).Select(static point => point.Value).ToArray());
    }

    [TestMethod]
    public void TheTrend_ComparesTheLastValuesWithThoseBefore()
    {
        var history = new LiveHistory(s_interval, 40, _time);
        Assert.AreEqual(ValueTrend.None, history.GetTrend(1));
        history.Fill([1, 1, 1, 1, 1, 1, 1]);
        Assert.AreEqual(ValueTrend.None, history.GetTrend(1));
        history.Fill([9, 9, 1, 1, 1, 1, 3, 3, 3, 3]);
        Assert.AreEqual(ValueTrend.Rising, history.GetTrend(1));
        Assert.AreEqual(ValueTrend.Steady, history.GetTrend(2));
        history.Fill([3, 3, 3, 3, 1, 1, 1, 1]);
        Assert.AreEqual(ValueTrend.Falling, history.GetTrend(1));
        history.Fill([3, 3, 3, 3, 1, double.NaN, 1, 1]);
        Assert.AreEqual(ValueTrend.None, history.GetTrend(1));
    }

    [TestMethod]
    public void ManyThreads_LoseNothing()
    {
        // The clock stands still between the rounds, so each round is one point: the mean of what all threads have written.
        var history = new LiveHistory(s_interval, 100, _time);
        for (var round = 0; round < 50; round++)
        {
            Parallel.For(0, 1000, _ => history.Add(round));
            _time.Advance(s_interval);
        }

        var points = Get(history);
        Assert.HasCount(50, points);
        for (var i = 1; i < points.Length; i++)
        {
            Assert.IsTrue(points[i].Value >= i - 1 && points[i].Value <= i, $"{i}: {points[i]}");
        }
    }

    [TestMethod]
    public void OneFromBeforeTheApp_TakesItsClock()
    {
        var history = new LiveHistory(s_interval, 10);
        history.Fill([1, 2, 3]);
        Thread.Sleep(5);
        using var app = new TestApplication(() => new Window("Test") { Content = new Scope { Name = "Early", History = history } });
        var now = ApplicationInfo.GetTime(app.Application.TimeProvider);
        HistoryPoint[] points = [];
        app.Run(() => points = Get(history));
        Assert.HasCount(3, points);
        Assert.AreEqual(2 * s_interval, points[2].Time - points[0].Time);

        // The time of the system that has gone since then says nothing about the clock of the app.
        Assert.AreEqual(now, points[2].Time);
        app.Advance(TimeSpan.FromSeconds(40));
        history.Add(4);
        app.Advance(TimeSpan.FromMilliseconds(17));
        app.Run(() => points = Get(history));
        Assert.AreEqual((4, now + TimeSpan.FromSeconds(40)), (points[3].Value, points[3].Time));
    }

    [TestMethod]
    public void Numbers_AreChecked()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new LiveHistory(TimeSpan.Zero, 10));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new LiveHistory(s_interval, 1));
        Assert.ThrowsExactly<ArgumentNullException>(static () => new LiveHistory(s_interval, 10, null!));
    }

    [TestMethod]
    [DoNotParallelize]
    public void AddingAndReading_AllocatesNothing()
    {
        var history = new LiveHistory(s_interval, 60, _time);
        var points = new HistoryPoint[history.Capacity];
        var bytes = 0L;
        for (var i = 0; i < 1000; i++)
        {
            // The clock of the test allocates.
            _time.Advance(TimeSpan.FromMilliseconds(30));
            var before = GC.GetAllocatedBytesForCurrentThread();
            history.Add(i);
            _ = history.CopyTo(points) + history.Value + (int)history.GetTrend(1);
            bytes += i < 500 ? 0 : GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Assert.AreEqual(0, bytes);
    }

    private static HistoryPoint[] Get(LiveHistory history) => GetLast(history, history.Capacity);

    private static HistoryPoint[] GetLast(LiveHistory history, int count)
    {
        var points = new HistoryPoint[count];
        return points[..history.CopyTo(points)];
    }

    private (double, double, bool)[] GetCurve(LiveHistory history)
    {
        var points = Get(history);
        var corners = new CurveCorner[HistoryCurve.GetMaxCount(points.Length)];
        var count = HistoryCurve.Create(history, points, ApplicationInfo.GetTime(_time), holdsLast: false, corners);
        return [.. corners[..count].Select(static corner => (Math.Round(corner.Time, 6), corner.Value, corner.IsStart))];
    }
}

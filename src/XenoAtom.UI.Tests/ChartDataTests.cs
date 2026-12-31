// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Helpers;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class ChartDataTests
{
    [TestMethod]
    public void PointsGoToTheRight()
    {
        var data = new ChartData();
        Assert.IsTrue(data.Add(1, 10));
        Assert.IsTrue(data.Add(1, 11));
        Assert.IsFalse(data.Add(.5, 12));
        Assert.IsFalse(data.Add(double.NaN, 12));
        Assert.IsFalse(data.Add(double.PositiveInfinity, 12));
        Assert.IsTrue(data.Add(2, double.PositiveInfinity));
        Assert.AreSequenceEqual([new ChartPoint(1, 10), new(1, 11), new(2, double.NaN)], Get(data));

        Assert.ThrowsExactly<ArgumentException>(() => data.Fill([new(2, 0), new(1, 0)]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => data.Fill(0, 0, [1]));
        Assert.HasCount(3, Get(data));
        data.Fill(5, .5, [1, 2]);
        Assert.AreSequenceEqual([new ChartPoint(5, 1), new(5.5, 2)], Get(data));
        data.Clear();
        Assert.AreEqual(0, data.Count);

        // Nothing is before a point now.
        Assert.IsTrue(data.Add(0, 1));
        Assert.AreEqual(1, data.Count);
    }

    [TestMethod]
    public void AMoment_ComesBack()
    {
        var time = new DateTimeOffset(2026, 12, 30, 21, 15, 42, 125, TimeSpan.FromHours(2));
        Assert.IsLessThan(1e-6, Math.Abs((ChartPoint.GetTime(ChartPoint.GetX(time)) - time).TotalSeconds));
        Assert.AreEqual(DateTimeOffset.MaxValue, ChartPoint.GetTime(1e300));
        Assert.AreEqual(DateTimeOffset.MinValue, ChartPoint.GetTime(double.NaN));
    }

    /// <summary>The levels, the ring and the search give the same as a look at each point.</summary>
    [TestMethod]
    [DataRow(null, 3)]
    [DataRow(2, 5)]
    [DataRow(100, 7)]
    [DataRow(5000, 11)]
    public void ManyPoints_AgreeWithASimpleList(int? capacity, int seed)
    {
        var random = new Random(seed);
        var data = capacity is { } most ? new ChartData(most) : new ChartData();
        var (model, x) = (new List<ChartPoint>(), 0d);
        var corners = new PooledBuffer<ChartPoint>();
        for (var turn = 0; turn < 60; turn++)
        {
            if (random.Next(15) == 0)
            {
                data.Clear();
                model.Clear();
            }

            for (var i = random.Next(2000); i > 0; i--)
            {
                x += random.Next(4) == 0 ? 0 : random.NextDouble();
                var point = new ChartPoint(x, random.Next(20) == 0 ? double.NaN : random.NextDouble() * 1000);
                Assert.IsTrue(data.Add(point.X, point.Y));
                model.Add(point);
            }

            model.RemoveRange(0, Math.Max(0, model.Count - (capacity ?? int.MaxValue)));
            Assert.AreSequenceEqual(model, Get(data));
            var known = data.GetKnown();
            for (var i = 0; i < 20 && model.Count > 0; i++)
            {
                var first = random.Next(model.Count);
                var end = random.Next(first, model.Count) + 1;
                var span = new ChartSpan(known.First + first, known.First + end);
                var part = model[first..end];
                var values = part.Where(static point => !double.IsNaN(point.Y)).Select(static point => point.Y).ToArray();
                Assert.AreEqual(values.Length == 0 ? ValueRange.None : new ValueRange(values.Min(), values.Max()), data.GetValues(span));

                var place = random.NextDouble() * x;
                var expected = part.FindIndex(point => point.X >= place);
                Assert.AreEqual(expected < 0 ? span.End : span.First + expected, data.Find(span, place));

                var column = random.Next(3) switch { 0 => .01, 1 => 5, _ => 60 };
                var count = data.Reduce(span, column, ref corners);
                VerifyCorners(part, column, corners.Span[..count]);
            }
        }

        corners.Dispose();
    }

    [TestMethod]
    [DoNotParallelize]
    public void ARing_AllocatesNothing()
    {
        var data = new ChartData(1000);
        data.Add(0, 0);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 1; i < 10_000; i++)
        {
            data.Add(i, i);
        }

        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    /// <summary>All that one frame shows belongs together: a point that comes between two frames is there for nobody, or for all.</summary>
    [TestMethod]
    public void APointBeforeTheNextFrame_IsNotThereForAnybody()
    {
        var data = new ChartData(4);
        data.Fill(0, 1, [1, 2, 3, 4]);
        var other = new LiveState<int>(0);
        using var app = new TestApplication(() => new Window("Test") { Content = new Controls.VStack(new Controls.TextBlock(() => $"{other.Value}"), new Controls.TextBlock(() => $"{data.Count}")) });
        app.Advance(TimeSpan.FromSeconds(1));
        app.Run(() => other.Set(1));
        app.Run(() => data.Add(4, 5));
        app.Run(() => Assert.AreSequenceEqual([1d, 2, 3, 4], Get(data).Select(static point => point.Y)));
        app.Advance(TimeSpan.FromMilliseconds(20));
        app.Run(() => Assert.AreSequenceEqual([2d, 3, 4, 5], Get(data).Select(static point => point.Y)));
    }

    /// <summary>The same when there was no point before.</summary>
    [TestMethod]
    public void TheFirstPoint_WaitsForTheNextFrame()
    {
        var (data, other) = (new ChartData(4), new LiveState<int>(0));
        using var app = new TestApplication(() => new Window("Test") { Content = new Controls.VStack(new Controls.TextBlock(() => $"{other.Value}"), new Controls.TextBlock(() => $"{data.Count}")) });
        app.Advance(TimeSpan.FromSeconds(1));
        app.Run(() => other.Set(1));
        app.Run(() => data.Add(4, 5));
        app.Run(() => Assert.AreEqual(0, data.Count));
        app.Advance(TimeSpan.FromMilliseconds(20));
        app.Run(() => Assert.AreEqual(1, data.Count));
    }

    /// <summary>Beside large numbers, such as those of moments, a column can be so narrow that both of its sides are the same number.</summary>
    [TestMethod]
    public void VeryNarrowColumns_LoseNoPeak()
    {
        const double Start = 1_800_000_000;
        var end = Math.BitIncrement(Start);
        var data = new ChartData([.. Enumerable.Repeat(new ChartPoint(Start, 0), 9_999), new ChartPoint(end, 100)]);
        var corners = new PooledBuffer<ChartPoint>();
        var count = data.Reduce(data.GetKnown(), (end - Start) / 300, ref corners);
        Assert.AreEqual(new ChartPoint(end, 100), corners.Span[count - 1]);
        Assert.IsLessThan(10, count);

        // Neighbors that are the same number, with a peak in the middle.
        data.Fill([.. Enumerable.Range(0, 1_000).Select(static i => new ChartPoint(Start + (i * 1e-8), i == 777 ? 50 : 1))]);
        count = data.Reduce(data.GetKnown(), 1e-8, ref corners);
        Assert.IsLessThan(250, count);
        Assert.AreEqual(50, corners.Span[..count].ToArray().Max(static corner => corner.Y));
        corners.Dispose();
    }

    /// <summary>The side of a column is calculated and rounded, so a point on it can seem to be before it.</summary>
    [TestMethod]
    [DataRow(.1)]
    [DataRow(.3)]
    [DataRow(1e-3)]
    [DataRow(7e5)]
    public void PointsOnTheSideOfAColumn_LoseNoPeak(double column)
    {
        var points = new List<ChartPoint>();
        for (var i = 0; i < 2_000; i++)
        {
            foreach (var x in new[] { Math.BitDecrement(i * column), i * column, Math.BitIncrement(i * column) })
            {
                points.AddRange([new(x, 0), new(x, i + 1), new(x, 0)]);
            }
        }

        var data = new ChartData([.. points]);
        var corners = new PooledBuffer<ChartPoint>();
        var count = data.Reduce(data.GetKnown(), column, ref corners);
        VerifyCorners(points, column, corners.Span[..count]);
        corners.Dispose();
    }

    private static void VerifyCorners(List<ChartPoint> points, double column, ReadOnlySpan<ChartPoint> corners)
    {
        // The same columns, each with its own first, smallest, largest and last value, and no more than four corners.
        var index = 0;
        foreach (var group in points.GroupBy(point => Math.Floor(point.X / column)))
        {
            var (all, own) = (group.ToArray(), new List<ChartPoint>());
            while (index < corners.Length && Math.Floor(corners[index].X / column) == group.Key)
            {
                own.Add(corners[index++]);
            }

            Assert.IsLessThanOrEqualTo(4, own.Count);
            Assert.AreEqual(all[0], own[0]);
            Assert.AreEqual(all[^1], own[^1]);
            var (values, seen) = (all.Select(static point => point.Y).Where(double.IsFinite), own.Select(static point => point.Y).Where(double.IsFinite));
            Assert.AreEqual(values.DefaultIfEmpty(-1).Min(), seen.DefaultIfEmpty(-1).Min());
            Assert.AreEqual(values.DefaultIfEmpty(-1).Max(), seen.DefaultIfEmpty(-1).Max());
        }

        Assert.AreEqual(corners.Length, index);
    }

    private static ChartPoint[] Get(ChartData data)
    {
        var points = new ChartPoint[data.Count];
        Assert.AreEqual(points.Length, data.CopyTo(points));
        return points;
    }
}

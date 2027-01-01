// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Tests;

/// <summary>The rows and columns of a grid of cells, and the merged cells that follow them.</summary>
[TestClass]
public sealed class CellAxisTests
{
    [TestMethod]
    public void Lines_HaveSizesAndPlaces()
    {
        var axis = new CellAxis(1_000_000, 20);
        axis.SetSize(2, 1, 50);
        axis.Hide(4, 2);
        Assert.AreEqual((40d, 90d, 110d, 110d, 110d), (axis.GetStart(2), axis.GetStart(3), axis.GetStart(4), axis.GetStart(5), axis.GetStart(6)));
        Assert.AreEqual((0, 1, 2, 2, 3, 6), (axis.Find(-5), axis.Find(20), axis.Find(40), axis.Find(89.9), axis.Find(90), axis.Find(110)));
        Assert.AreEqual(999_999, axis.Find(1e12));
        Assert.AreEqual((1_000_000 * 20d) + 30 - 40, axis.GetStart(1_000_000));
        Assert.AreEqual((true, 20d), (axis.IsHidden(5), axis.GetSize(5)));
        axis.Show(0, axis.Count);
        Assert.AreEqual(130, axis.GetStart(5));

        // Who has an own size keeps it, also when it is the same as the one of the others.
        axis.SetSize(7, 1, 20);
        axis.DefaultSize = 30;
        Assert.AreEqual((30d, 20d, true), (axis.GetSize(6), axis.GetSize(7), axis.HasOwnSize(7)));
        axis.ResetSize(0, 10);
        Assert.AreEqual(1, axis.RunCount);
    }

    [TestMethod]
    public void WithoutALineToSee_NothingIsFound()
    {
        var axis = new CellAxis(0, 20);
        Assert.AreEqual((-1, 0d, 0), (axis.Find(0), axis.GetStart(0), axis.Count));
        axis.Insert(0, 3);
        axis.Hide(0, 3);
        Assert.AreEqual((-1, 0d, -1), (axis.Find(5), axis.GetStart(3), axis.GetVisible(0)));
        axis.Show(1, 1);
        Assert.AreEqual((1, 1, 1), (axis.Find(-1), axis.Find(100), axis.GetVisible(0)));
    }

    [TestMethod]
    public void WrongArguments_ChangeNothing()
    {
        var axis = new CellAxis(10, 20);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => axis.SetSize(8, 3, 5));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => axis.SetSize(0, 1, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => axis.SetSize(0, 1, double.NaN));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => axis.Remove(-1, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => axis.Remove(10, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => axis.Move(2, 3, 8));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => axis.Insert(0, int.MaxValue - 10));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => axis.GetStart(11));
        Assert.ThrowsExactly<ArgumentException>(() => axis.Find(double.NaN));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new CellAxis(1, double.PositiveInfinity));
        Assert.AreEqual((10, 200d, 1), (axis.Count, axis.GetStart(10), axis.RunCount));
    }

    [TestMethod]
    public void ARun_RunsAgainOnlyWhenSomethingHasChanged()
    {
        var axis = new CellAxis(10, 20);
        var place = new Computed<double>(() => axis.GetStart(5));
        Assert.AreEqual(100, place.Value);
        axis.SetSize(1, 1, 30);
        Assert.AreEqual(110, place.Value);
        long position = -1;
        Assert.IsFalse(axis.TryGetChanges(ref position, out _));
        axis.SetSize(1, 1, 30);
        axis.Show(0, 10);
        axis.DefaultSize = 20;
        axis.Move(3, 2, 3);
        Assert.IsTrue(axis.TryGetChanges(ref position, out var changes));
        Assert.AreEqual(0, changes.Length);
        axis.Insert(2, 3);
        Assert.IsTrue(axis.TryGetChanges(ref position, out changes));
        Assert.AreEqual(new CellAxisChange(CellAxisChangeKind.Insert, 2, 3), changes[0]);
    }

    [TestMethod]
    public void RandomChanges_AgreeWithAList()
    {
        for (var seed = 1; seed <= 200; seed++)
        {
            var random = new Random(seed);
            var defaultSize = 20d;
            var axis = new CellAxis(50, defaultSize);
            var lines = Enumerable.Range(0, 50).Select(static _ => new Line()).ToList();
            var taken = new List<(CellAxisPart Part, List<Line> Lines)>();
            for (var step = 0; step < 60; step++)
            {
                var first = random.Next(lines.Count + 1);
                var count = random.Next(Math.Min(lines.Count - first, 12) + 1);
                var range = lines.GetRange(first, count);
                switch (random.Next(9))
                {
                    case 0:
                        var size = random.Next(1, 5) * 10;
                        axis.SetSize(first, count, size);
                        range.ForEach(line => line.Size = size);
                        break;
                    case 1:
                        axis.ResetSize(first, count);
                        range.ForEach(static line => line.Size = 0);
                        break;
                    case 2:
                        axis.Hide(first, count);
                        range.ForEach(static line => line.IsHidden = true);
                        break;
                    case 3:
                        axis.Show(first, count);
                        range.ForEach(static line => line.IsHidden = false);
                        break;
                    case 4:
                        // Groups have tests of their own. Here only what they hide counts.
                        var closes = random.Next(2) == 0;
                        axis.SetGroups(first, count, run => run with { Closed = (byte)(closes ? 1 : 0) });
                        range.ForEach(line => line.IsClosed = closes);
                        break;
                    case 5:
                        axis.Insert(first, count);
                        lines.InsertRange(first, Enumerable.Range(0, count).Select(static _ => new Line()));
                        break;
                    case 6:
                        taken.Add((axis.Remove(first, count), range));
                        lines.RemoveRange(first, count);
                        break;
                    case 7 when taken.Count > 0:
                        axis.Insert(first, taken[^1].Part);
                        lines.InsertRange(first, taken[^1].Lines);
                        taken.RemoveAt(taken.Count - 1);
                        break;
                    case 8:
                        var to = random.Next(lines.Count - count + 1);
                        axis.Move(first, count, to);
                        lines.RemoveRange(first, count);
                        lines.InsertRange(to, range);
                        break;
                    default:
                        axis.DefaultSize = defaultSize = random.Next(1, 4) * 10;
                        break;
                }

                Verify(axis, lines, defaultSize, $"seed {seed}, step {step}");
            }
        }

        static void Verify(CellAxis axis, List<Line> lines, double defaultSize, string where)
        {
            Assert.AreEqual(lines.Count, axis.Count, where);
            var (start, visible, runs) = (0d, 0, 0);
            for (var i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                var size = line.Size == 0 ? defaultSize : line.Size;
                Assert.AreEqual((start, size, !line.IsVisible, visible), (axis.GetStart(i), axis.GetSize(i), axis.IsHidden(i), axis.CountVisibleBefore(i)), where);
                runs += i == 0 || !line.IsLike(lines[i - 1]) ? 1 : 0;
                if (line.IsVisible)
                {
                    Assert.AreEqual((i, i, i), (axis.Find(start), axis.Find(start + size - 1), axis.GetVisible(visible)), where);
                    start += size;
                    visible++;
                }
            }

            Assert.AreEqual((start, visible, runs), (axis.GetStart(lines.Count), axis.VisibleCount, axis.RunCount), where);
            Assert.AreEqual((lines.FindIndex(static line => line.IsVisible), lines.FindLastIndex(static line => line.IsVisible)), (axis.Find(-1), axis.Find(start)), where);
        }
    }

    [TestMethod]
    public void VisibleLines_AreCounted()
    {
        var rows = new CellAxis(100, 20);
        rows.Hide(10, 5);
        rows.Outlines.Group(20, 10);
        rows.Outlines.Close(20, 1);
        Assert.AreEqual((85, 2, 0, 0), (rows.CountVisible(0, 100), rows.CountVisible(8, 5), rows.CountVisible(22, 3), rows.CountVisible(100, 0)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => rows.CountVisible(90, 11));
    }

    [TestMethod]
    public void MergedCells_FollowTheirLines()
    {
        var (rows, columns) = (new CellAxis(100, 20), new CellAxis(26, 80));
        var merges = new CellMerges(rows, columns);
        merges.Add(new CellRange(4, 2, 3, 2));
        rows.Insert(5, 2);
        Assert.AreEqual(new CellRange(4, 2, 5, 2), merges.Single());
        rows.Insert(4, 1);
        Assert.AreEqual(new CellRange(5, 2, 5, 2), merges.Single());
        columns.Move(2, 2, 0);
        Assert.AreEqual(new CellRange(5, 0, 5, 2), merges.Single());
        Assert.AreEqual((true, false), (merges.IsTornBy(columns, 1, 1, 5), merges.IsTornBy(rows, 6, 1, 8)));
        Assert.AreEqual(merges.Single(), merges.Find(new CellPosition(9, 1)));
        Assert.IsNull(merges.Find(new CellPosition(10, 1)));
        rows.Remove(6, 20);
        Assert.AreEqual(new CellRange(5, 0, 1, 2), merges.Single());
        columns.Remove(1, 1);
        Assert.AreEqual(0, merges.Count);

        // However long nobody asks.
        merges.Add(new CellRange(0, 0, 2, 2));
        for (var i = 0; i < 2_000; i++)
        {
            rows.Insert(0, 1);
        }

        Assert.AreEqual(new CellRange(2_000, 0, 2, 2), merges.Single());
        Assert.ThrowsExactly<ArgumentException>(() => merges.Add(new CellRange(2_001, 1, 2, 2)));
        Assert.ThrowsExactly<ArgumentException>(() => merges.Add(new CellRange(0, 0, 1, 1)));
        Assert.ThrowsExactly<ArgumentException>(() => merges.Add(CellRange.Columns(0, 1)));
        Assert.IsFalse(merges.Remove(new CellRange(2_000, 0, 1, 1)));
        Assert.IsTrue(merges.Remove(new CellRange(2_000, 0, 2, 2)));
    }

    [TestMethod]
    public void RandomMerges_AgreeWithAList()
    {
        for (var seed = 1; seed <= 150; seed++)
        {
            var random = new Random(seed);
            var (rows, columns) = (new CellAxis(40, 20), new CellAxis(30, 80));
            var merges = new CellMerges(rows, columns);

            // Each line has a name, so each merged range is known by the names of its rows and columns.
            var (rowNames, columnNames, next) = (Enumerable.Range(0, 40).ToList(), Enumerable.Range(0, 30).ToList(), 1_000);
            var all = new List<CellRange>();
            for (var step = 0; step < 50; step++)
            {
                var range = Next(random, rows.Count, columns.Count);
                switch (random.Next(5))
                {
                    case 0 or 1:
                        if (!range.IsEmpty && !range.IsOneCell && !all.Exists(other => other.Intersect(range) is not null))
                        {
                            merges.Add(range);
                            all.Add(range);
                        }

                        break;
                    case 2 when all.Count > 0:
                        var index = random.Next(all.Count);
                        Assert.IsTrue(merges.Remove(all[index]));
                        all.RemoveAt(index);
                        break;
                    default:
                        var isRows = random.Next(2) == 0;
                        var (axis, names) = isRows ? (rows, rowNames) : (columns, columnNames);
                        var first = random.Next(names.Count + 1);
                        var count = random.Next(Math.Min(6, names.Count - first) + 1);
                        var old = names.ToList();
                        switch (random.Next(3))
                        {
                            case 0:
                                axis.Insert(first, count);
                                names.InsertRange(first, Enumerable.Range(next, count));
                                next += count;
                                break;
                            case 1:
                                axis.Remove(first, count);
                                names.RemoveRange(first, count);
                                break;
                            default:
                                var to = random.Next(names.Count - count + 1);
                                axis.Move(first, count, to);
                                var moved = names.GetRange(first, count);
                                names.RemoveRange(first, count);
                                names.InsertRange(to, moved);
                                break;
                        }

                        all = [.. all.Select(other => Map(other, old, names, isRows)).OfType<CellRange>()];
                        break;
                }

                var where = $"seed {seed}, step {step}";
                CollectionAssert.AreEqual(all.OrderBy(static x => x.Row).ThenBy(static x => x.Column).ToArray(), merges.ToArray(), where);
                var window = Next(random, rows.Count, columns.Count);
                var found = new List<CellRange>();
                merges.FindIn(window, found);
                CollectionAssert.AreEquivalent(all.Where(other => other.Intersect(window) is not null).ToArray(), found, where);
                Assert.AreEqual(found.Count > 0, merges.Touches(window), where);
                Assert.AreEqual(all.Exists(other => other.Intersect(window) is { } part && part != other), merges.IsCutBy(window), where);
                var closed = merges.Close(window);
                Assert.IsTrue(closed.Contains(window) && !merges.IsCutBy(closed), where);
            }
        }

        static CellRange Next(Random random, int rows, int columns)
        {
            if (rows == 0 || columns == 0)
            {
                return default;
            }

            var (row, column) = (random.Next(rows), random.Next(columns));
            return new CellRange(row, column, random.Next(1, Math.Min(7, rows - row + 1)), random.Next(1, Math.Min(7, columns - column + 1)));
        }

        // The lines of the range that are still there, with those between them.
        static CellRange? Map(CellRange range, List<int> old, List<int> names, bool isRows)
        {
            var (first, count) = isRows ? (range.Row, range.RowCount) : (range.Column, range.ColumnCount);
            var places = old.GetRange(first, count).Select(name => names.IndexOf(name)).Where(static place => place >= 0).ToArray();
            if (places.Length == 0)
            {
                return null;
            }

            // What is in merged cells is in their first line, so that one stays the first.
            var (start, length) = (places.Min(), places.Max() - places.Min() + 1);
            if (names.Count == old.Count && places[0] != start)
            {
                return null;
            }

            // Between them may only be new lines, and not those that were outside.
            if (names.GetRange(start, length).Exists(name => old.IndexOf(name) is >= 0 and var at && (at < first || at >= first + count)))
            {
                return null;
            }

            var next = isRows ? new CellRange(start, range.Column, length, range.ColumnCount) : new CellRange(range.Row, start, range.RowCount, length);
            return next.IsOneCell ? null : next;
        }
    }

    [TestMethod]
    public void Ranges_AreWhatTheySay()
    {
        var column = CellRange.Columns(2, 1);
        Assert.AreEqual((true, false, false), (column.IsWholeColumns, column.IsWholeRows, column.IsOneCell));
        Assert.IsTrue(column.Contains(new CellPosition(int.MaxValue - 1, 2)));
        Assert.AreEqual(new CellRange(3, 2, 1, 1), column.Intersect(CellRange.Rows(3, 1)));
        Assert.AreEqual(column, column.Intersect(CellRange.All));
        Assert.IsNull(column.Intersect(CellRange.Columns(3, 5)));
        Assert.AreEqual(new CellRange(0, 2, 10, 1), column.Clamp(new CellAxis(10, 1), new CellAxis(10, 1)));
        Assert.IsTrue(column.Clamp(new CellAxis(10, 1), new CellAxis(2, 1)).IsEmpty);
        Assert.AreEqual(new CellRange(1, 2, 4, 2), CellRange.Between(new CellPosition(4, 2), new CellPosition(1, 3)));
        Assert.AreEqual("rows 0.., columns 2..2", column.ToString());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new CellRange(0, 0, -1, 1));
    }

    private sealed class Line
    {
        public double Size { get; set; }

        public bool IsHidden { get; set; }

        public bool IsClosed { get; set; }

        public bool IsVisible => !IsHidden && !IsClosed;

        public bool IsLike(Line other) => (Size, IsHidden, IsClosed) == (other.Size, other.IsHidden, other.IsClosed);
    }
}

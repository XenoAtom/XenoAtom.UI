// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Tests;

/// <summary>The heights of very many items against a plain list of all of them.</summary>
[TestClass]
public sealed class ItemHeightsTests
{
    [TestMethod]
    public void AMillionItems_AreOneRun()
    {
        var heights = new ItemHeights();
        heights.Reset(1_000_000, 32);
        for (var i = 499_000; i < 501_000; i++)
        {
            Assert.IsFalse(heights.Set(i, 32));
        }

        Assert.AreEqual(3, heights.PartCount);
        Assert.AreEqual(32_000_000, heights.Total);
        Assert.AreEqual(16_000_000, heights.GetTop(500_000));
        Assert.AreEqual(500_000, heights.Find(16_000_031));
        Assert.AreEqual(500_001, heights.Find(16_000_032));
    }

    [TestMethod]
    public void Find_StaysInTheList()
    {
        var heights = new ItemHeights();
        Assert.AreEqual(-1, heights.Find(0));
        Assert.AreEqual(0, heights.GetTop(0));
        heights.Reset(3, 10);
        Assert.AreEqual(0, heights.Find(-5));
        Assert.AreEqual(2, heights.Find(30));
        Assert.AreEqual(2, heights.Find(long.MaxValue));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => heights.GetHeight(3));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => heights.Remove(2, 2));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => heights.Insert(4, 1));
    }

    [TestMethod]
    public void Improve_WaitsUntilTwiceAsManyAreKnown()
    {
        var heights = new ItemHeights();
        heights.Reset(100, 10);
        heights.Set(0, 20);
        heights.Improve();
        Assert.AreEqual(20, heights.Estimate);
        Assert.AreEqual(2000, heights.Total);
        heights.Set(1, 40);
        heights.Set(2, 42);
        heights.Improve();
        Assert.AreEqual(34, heights.Estimate);
        heights.Set(3, 1000);
        heights.Improve();
        Assert.AreEqual(34, heights.Estimate, "One more is no reason to move all others.");
    }

    [TestMethod]
    [DataRow(1, 3)]
    [DataRow(2, 3)]
    [DataRow(3, 60)]
    [DataRow(4, 60)]
    [DataRow(5, 1)]
    public void RandomChanges_AreAsInAPlainList(int seed, int kinds)
    {
        var random = new Random(seed);
        var heights = new ItemHeights();
        var plain = new List<int?>();
        heights.Reset(700, 20);
        plain.AddRange(Enumerable.Repeat((int?)null, 700));
        for (var step = 0; step < 4000; step++)
        {
            var index = random.Next(plain.Count + 1);
            switch (random.Next(8))
            {
                case 0:
                    var added = random.Next(4) == 0 ? random.Next(300) : random.Next(4);
                    heights.Insert(index, added);
                    plain.InsertRange(index, Enumerable.Repeat((int?)null, added));
                    break;
                case 1:
                    var removed = Math.Min(plain.Count - index, random.Next(4) == 0 ? random.Next(300) : random.Next(4));
                    heights.Remove(index, removed);
                    plain.RemoveRange(index, removed);
                    break;
                case 2 when step % 97 == 0:
                    heights.Reset(plain.Count);
                    plain = [.. Enumerable.Repeat((int?)null, plain.Count)];
                    break;
                case 3:
                    heights.Improve();
                    break;
                default:
                    // As a list does that scrolls.
                    for (var i = index; i < Math.Min(plain.Count, index + 30); i++)
                    {
                        var height = random.Next(kinds) * 7;
                        Assert.AreEqual((plain[i] ?? heights.Estimate) != height, heights.Set(i, height));
                        plain[i] = height;
                    }

                    break;
            }

            Check(random, heights, plain);
        }

        Assert.IsTrue(heights.PartCount < 200, $"{heights.PartCount} parts for {plain.Count} items");
    }

    private static void Check(Random random, ItemHeights heights, List<int?> plain)
    {
        Assert.AreEqual(plain.Count, heights.Count);
        var total = plain.Sum(height => (long)(height ?? heights.Estimate));
        Assert.AreEqual(total, heights.Total);
        Assert.AreEqual(total, heights.GetTop(plain.Count));
        for (var i = 0; i < 4 && plain.Count > 0; i++)
        {
            var index = random.Next(plain.Count);
            var top = plain.Take(index).Sum(height => (long)(height ?? heights.Estimate));
            Assert.AreEqual(top, heights.GetTop(index));
            Assert.AreEqual(plain[index] ?? heights.Estimate, heights.GetHeight(index));
            Assert.AreEqual(plain[index] is not null, heights.IsKnown(index));
            if (heights.GetHeight(index) > 0)
            {
                Assert.AreEqual(index, heights.Find(top));
                Assert.AreEqual(index, heights.Find(top + heights.GetHeight(index) - 1));
            }
        }
    }
}

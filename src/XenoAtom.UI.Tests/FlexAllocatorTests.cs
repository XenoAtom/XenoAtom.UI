// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Layout;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class FlexAllocatorTests
{
    private const double Infinite = double.PositiveInfinity;

    [TestMethod]
    public void Enough_EachGetsItsNaturalLength()
        => AssertLengths([10, 20], 30, new FlexItem(0, 10, Infinite, 1, 1), new FlexItem(0, 20, Infinite, 1, 1));

    [TestMethod]
    public void Growing_FollowsTheShares()
    {
        AssertLengths([20, 50], 70, new FlexItem(0, 10, Infinite, 1, 1), new FlexItem(0, 20, Infinite, 3, 1));
        AssertLengths([10, 60], 70, new FlexItem(0, 10, Infinite, 0, 1), new FlexItem(0, 20, Infinite, 3, 1));
        AssertLengths([10, 20], 70, new FlexItem(0, 10, Infinite, 0, 1), new FlexItem(0, 20, Infinite, 0, 1));
    }

    [TestMethod]
    public void Growing_StopsAtTheMaximum()
    {
        AssertLengths([12, 58], 70, new FlexItem(0, 10, 12, 1, 1), new FlexItem(0, 20, Infinite, 1, 1));
        AssertLengths([12, 25], 70, new FlexItem(0, 10, 12, 1, 1), new FlexItem(0, 20, 25, 1, 1));

        // The first one leaves something, and only then the second one is at its limit too.
        AssertLengths([5, 16, 39], 60, new FlexItem(0, 0, 5, 1, 1), new FlexItem(0, 0, 16, 1, 1), new FlexItem(0, 0, Infinite, 1, 1));
    }

    [TestMethod]
    public void Shrinking_TakesMoreFromTheLargerOnes()
    {
        AssertLengths([90, 9], 99, new FlexItem(0, 100, Infinite, 0, 1), new FlexItem(0, 10, Infinite, 0, 1));
        AssertLengths([50, 10], 60, new FlexItem(0, 100, Infinite, 0, 1), new FlexItem(0, 10, Infinite, 0, 0));
        AssertLengths([80, 70], 150, new FlexItem(0, 100, Infinite, 0, 2), new FlexItem(0, 100, Infinite, 0, 3));
    }

    [TestMethod]
    public void Shrinking_StopsAtTheMinimum()
    {
        AssertLengths([95, 5], 100, new FlexItem(95, 100, Infinite, 0, 1), new FlexItem(0, 100, Infinite, 0, 1));
        AssertLengths([60, 30], 10, new FlexItem(60, 100, Infinite, 0, 1), new FlexItem(30, 100, Infinite, 0, 1));
        AssertLengths([0, 0], -5, new FlexItem(0, 100, Infinite, 0, 1), new FlexItem(0, 100, Infinite, 0, 1));
    }

    [TestMethod]
    public void InfiniteRoom_GivesNaturalLengths()
        => AssertLengths([10, 0], Infinite, new FlexItem(0, 10, Infinite, 1, 1), new FlexItem(0, 0, 50, 1, 1));

    [TestMethod]
    public void NoItems_DoNothing() => AssertLengths([], 10);

    [TestMethod]
    [DataRow(1, 100)]
    [DataRow(1.25, 100)]
    [DataRow(1.5, 101)]
    [DataRow(1.75, 44)]
    [DataRow(3, 7)]
    public void PartsOfAUnit_EndOnPixelsAndFillTheRoom(double scale, int pixels)
    {
        var random = new Random(pixels);
        for (var round = 0; round < 200; round++)
        {
            var items = Enumerable.Range(0, random.Next(1, 12)).Select(_ =>
            {
                var min = random.Next(4) / scale;
                var natural = min + (random.Next(20) / scale);
                return new FlexItem(min, natural, natural + (random.Next(30) / scale), random.Next(3), random.Next(3) * .7);
            }).ToArray();
            var result = new double[items.Length];
            FlexAllocator.Allocate(pixels / scale, scale, items, result);

            var sum = result.Sum();
            var isFull = Math.Abs(sum - (pixels / scale)) < 1e-6;
            for (var i = 0; i < items.Length; i++)
            {
                var (item, length) = (items[i], result[i]);
                Assert.AreEqual(Math.Round(length * scale), length * scale, 1e-6, "It is not on a pixel.");
                Assert.IsTrue(length >= item.Min - 1e-6 && length <= item.Max + 1e-6, $"{length} is out of the limits of {item}.");
                if (!isFull)
                {
                    var isStuck = sum < pixels / scale ? item.Grow == 0 || length >= item.Max - 1e-6 : item.Shrink == 0 || length <= item.Min + 1e-6;
                    Assert.IsTrue(isStuck, $"{item} has {length} and could change, but {sum * scale} of {pixels} pixels are used.");
                }
            }
        }
    }

    [TestMethod]
    public void EqualShares_DifferByOnePixelAtMost()
    {
        var items = Enumerable.Repeat(new FlexItem(0, 0, Infinite, 1, 1), 7).ToArray();
        var result = new double[7];
        FlexAllocator.Allocate(100, 1, items, result);
        Assert.AreEqual(100, result.Sum());
        Assert.IsTrue(result.All(static length => length is 14 or 15), string.Join(' ', result));
    }

    private static void AssertLengths(double[] expected, double available, params FlexItem[] items)
    {
        var result = new double[items.Length];
        FlexAllocator.Allocate(available, 1, items, result);
        Assert.AreEqual(expected.Length, result.Length);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.AreEqual(expected[i], result[i], 1e-9, $"{i} of {string.Join(' ', result)}");
        }
    }
}

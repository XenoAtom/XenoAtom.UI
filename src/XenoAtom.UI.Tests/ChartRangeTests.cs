// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class ChartRangeTests
{
    [TestMethod]
    public void ARangeThatCannotBe_IsRefused()
    {
        Assert.Throws<ArgumentException>(() => ChartRange.Between(7, 2));
        Assert.Throws<ArgumentException>(() => ChartRange.Between(2, 2));
        Assert.Throws<ArgumentException>(() => ChartRange.Between(double.NaN, 2));
        Assert.Throws<ArgumentException>(() => ChartRange.Between(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChartRange.Last(TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChartRange(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChartRange(double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChartRange(1, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChartRange(1, double.NegativeInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChartRange(1) with { Length = 0 });

        Assert.AreEqual(new ChartRange(5, 7), ChartRange.Between(2, 7));
        Assert.AreEqual((60d, true), (ChartRange.Last(TimeSpan.FromMinutes(1)).Length, new ChartRange(60).IsFollowing));
    }
}

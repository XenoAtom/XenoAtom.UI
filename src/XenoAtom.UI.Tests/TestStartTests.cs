// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The time at which the clock of a test starts.</summary>
[TestClass]
public sealed class TestStartTests
{
    [TestMethod]
    public void Clock_StartsAtTheChosenTime()
    {
        var start = new DateTimeOffset(2026, 6, 19, 13, 46, 0, TimeSpan.Zero);
        using var app = new TestApplication(static () => new Window("Test") { Content = new TextBlock("Now") }, new TestOptions { Start = start });
        Assert.AreEqual(start, app.Application.TimeProvider.GetUtcNow());
        app.Advance(TimeSpan.FromMinutes(1));
        Assert.AreEqual(start.AddMinutes(1), app.Application.TimeProvider.GetUtcNow());
    }

    [TestMethod]
    public void Clock_StartsAtTheSameTimeInEachTest()
    {
        using var app = new TestApplication(static () => new Window("Test") { Content = new TextBlock("Now") });
        Assert.AreEqual(new TestOptions().Start, app.Application.TimeProvider.GetUtcNow());
    }
}

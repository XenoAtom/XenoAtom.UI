// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What <see cref="TestApplication.Explore(Func{Window}, int, int, TestOptions)"/> says with two threads. The same actions can go another way there in each run.</summary>
[TestClass]
public sealed class ExploreThreadsTests
{
    [TestMethod]
    public void AFailureThatComesOnlySometimes_HasAShortList()
    {
        var text = Explore(TestThreads.Two, static run => run % 3 == 1);
        Assert.DoesNotContain("something from the run before", text);
        Assert.Contains("does not fail each time", text);
        Assert.Contains("\n  1. ", text);
        Assert.DoesNotContain("\n  2. ", text);
    }

    [TestMethod]
    public void AFailureThatComesEachTime_IsNotSaidToBeRare() => Assert.DoesNotContain("does not fail each time", Explore(TestThreads.Two, static _ => true));

    [TestMethod]
    public void AFailureThatNeverComesAgain_NamesTheThreads()
    {
        Assert.Contains("With two threads", Explore(TestThreads.Two, static run => run == 1));
        Assert.DoesNotContain("With two threads", Explore(TestThreads.One, static run => run == 1));
    }

    /// <param name="threads">The threads.</param>
    /// <param name="fails">Whether the button fails in the application with this number, from 1 on.</param>
    private static string Explore(TestThreads threads, Func<int, bool> fails)
    {
        var runs = 0;
        return Assert.ThrowsExactly<TestFailedException>(() => TestApplication.Explore(() =>
        {
            var run = ++runs;
            return new Window("Test") { Content = new Button("Go").Click(() => _ = fails(run) ? throw new NotSupportedException("Sometimes") : 0) };
        }, seed: 1, actions: 100, new TestOptions { RecordFolder = null, Threads = threads })).Message;
    }
}

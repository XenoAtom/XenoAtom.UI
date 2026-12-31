// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary><c>Watch</c> gives a function each new value while the visual is in a window.</summary>
[TestClass]
public sealed class WatchTests
{
    [TestMethod]
    public void Function_GetsTheFirstValueAndEachOtherOne()
    {
        var (count, told) = (new State<int>(3), new List<int>());
        using var app = new TestApplication(() => new Window("Watch") { Content = new TextBlock("x").Watch(() => count.Value / 2, told.Add) });
        CollectionAssert.AreEqual(new[] { 1 }, told);

        // Another number, and the same half.
        app.Run(() => count.Value = 2);
        CollectionAssert.AreEqual(new[] { 1 }, told);

        // Two changes in one handler are one.
        app.Run(() =>
        {
            count.Value = 8;
            count.Value = 10;
        });
        CollectionAssert.AreEqual(new[] { 1, 5 }, told);
    }

    [TestMethod]
    public void VisualWithoutAWindow_WatchesNothing()
    {
        var (count, told, isShown) = (new State<int>(1), new List<int>(), new State<bool>(false));
        var text = new TextBlock("x").Watch(() => count.Value, told.Add);
        using var app = new TestApplication(() => new Window("Watch") { Content = new If(isShown, () => text) });
        Assert.IsEmpty(told);

        app.Run(() => isShown.Value = true);
        CollectionAssert.AreEqual(new[] { 1 }, told);

        app.Run(() => isShown.Value = false);
        app.Run(() => count.Value = 2);
        CollectionAssert.AreEqual(new[] { 1 }, told);

        app.Run(() => isShown.Value = true);
        CollectionAssert.AreEqual(new[] { 1, 2 }, told);

        // It comes back with the value that it has told.
        app.Run(() => isShown.Value = false);
        app.Run(() => isShown.Value = true);
        CollectionAssert.AreEqual(new[] { 1, 2 }, told);
    }

    [TestMethod]
    public void VisualInAWindow_BeginsAtOnce()
    {
        var (count, told) = (new State<int>(1), new List<int>());
        using var app = new TestApplication(static () => new Window("Watch") { Content = new TextBlock("x") });
        app.Run(() => app.Window.Watch(() => count.Value, told.Add));
        app.Run(() => count.Value = 2);
        CollectionAssert.AreEqual(new[] { 1, 2 }, told);
    }

    [TestMethod]
    public void Function_ReadsTheSizeOfTheFrame_AndItsChangeIsInIt()
    {
        var told = new List<double>();
        var width = new State<double>(40);
        TextBlock label = null!;
        using var app = new TestApplication(() =>
        {
            var part = new Rule { HorizontalAlignment = HorizontalAlignment.Start }.Width(width);
            label = new TextBlock("");
            return new Window("Watch")
            {
                Content = new VStack(part, label).Watch(() => part.Size.Width, value =>
                {
                    told.Add(value);
                    label.Text = $"{value}";
                }),
            };
        });
        CollectionAssert.AreEqual(new[] { 40d }, told);
        app.Run(() => width.Value = 60);
        CollectionAssert.AreEqual(new[] { 40d, 60d }, told);
        Assert.AreEqual("60", label.Text);
        Assert.IsGreaterThan(0, label.Size.Width);
    }

    [TestMethod]
    public void Function_CanChangeWhatWasRead()
    {
        var (count, told) = (new State<int>(1), new List<int>());
        using var app = new TestApplication(() => new Window("Watch")
        {
            Content = new TextBlock("x").Watch(() => count.Value, value =>
            {
                told.Add(value);
                count.Value = Math.Min(value + 1, 4);
            }),
        });
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, told);
    }

    [TestMethod]
    public void WhatTheFunctionReads_DoesNotCount()
    {
        var (count, other, calls) = (new State<int>(1), new State<int>(1), 0);
        using var app = new TestApplication(() => new Window("Watch")
        {
            Content = new TextBlock("x").Watch(() => count.Value, _ => calls += other.Value),
        });
        app.Run(() => other.Value = 5);
        Assert.AreEqual(1, calls);
    }

    [TestMethod]
    public void Function_CanTakeTheVisualOut()
    {
        var (count, told, isShown) = (new State<int>(1), new List<int>(), new State<bool>(true));
        using var app = new TestApplication(() => new Window("Watch")
        {
            Content = new If(isShown, () => new TextBlock("x").Watch(() => count.Value, value =>
            {
                told.Add(value);
                isShown.Value = value != 2;
            })),
        });
        app.Run(() => count.Value = 2);
        app.Run(() => count.Value = 3);
        CollectionAssert.AreEqual(new[] { 1, 2 }, told);
    }

    [TestMethod]
    public void ClosedWindow_IsNotKeptByWhatItHasWatched()
    {
        var count = new State<int>(1);
        using var app = new TestApplication(static () => new Window("Main"));
        app.ExpectCollected(OpenAndClose(app, count));
        GC.KeepAlive(count);
    }

    [TestMethod]
    public void FollowersThatChangeEachOther_AreReported()
    {
        var (count, notices, followers) = (new State<int>(0), new List<string?>(), new List<IDisposable>());
        using var app = new TestApplication(static () => new Window("Follow"));
        app.Application.Noticed += (message, _) => notices.Add(message);
        app.Run(() => followers.Add(Dispatcher.Current.Follow(() => count.Value, value => count.Value = value + 1)));
        Assert.HasCount(1, notices);
        StringAssert.Contains(notices[0], "values change each other without an end");
        app.Run(() => followers[0].Dispose());
    }

    /// <summary>The first layout of a list in a narrow window took ten rounds until nothing was new. That is no loop.</summary>
    [TestMethod]
    public void PhaseThatSettlesLate_IsNotReported()
    {
        var (count, notices) = (new State<int>(0), new List<string?>());
        using var app = new TestApplication(static () => new Window("Follow"));
        app.Application.Noticed += (message, _) => notices.Add(message);
        IDisposable? follower = null;
        app.Run(() => follower = app.Window.SystemWindow!.Queue.Follow(() => count.Value, value => count.Value = Math.Min(value + 1, 12)));
        app.Turn();
        Assert.AreEqual(12, count.Value);
        Assert.IsEmpty(notices, string.Join('\n', notices));
        app.Run(() => follower!.Dispose());
    }

    [TestMethod]
    [DoNotParallelize] // Its memory comes from a pool that all tests share.
    public void SteadyWatch_AllocatesNothing()
    {
        var (count, sum) = (new State<int>(0), 0L);
        using var app = new TestApplication(() => new Window("Watch") { Content = new TextBlock("x").Watch(() => count.Value, value => sum += value) });
        Assert.AreEqual(0, app.Allocations(() =>
        {
            count.Value++;
            app.Turn();
        }));
        Assert.IsGreaterThan(0, sum);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference OpenAndClose(TestApplication app, State<int> count)
    {
        var second = new Window("Second") { Content = new TextBlock("x").Watch(() => count.Value, static _ => { }) };
        app.Application.Show(second);
        app.FindWindow("Second").RequestClose();
        return new WeakReference(second);
    }
}

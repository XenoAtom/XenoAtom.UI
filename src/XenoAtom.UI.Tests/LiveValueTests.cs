// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Values that another thread changes much more often than the display shows a frame.</summary>
[TestClass]
public sealed class LiveValueTests
{
    private const int Count = 50;

    private readonly LiveState<double>[] _values = [.. Enumerable.Range(0, Count).Select(static _ => new LiveState<double>(0))];
    private readonly TextBlock[] _texts = new TextBlock[Count];
    private int _step;

    [TestMethod]
    [DoNotParallelize]
    public void FiftyValues_AThousandTimesASecond_CostOneUpdateForEachFrame()
    {
        using var app = Show();
        Write(app, 300);
        var work = app.CountWork(() => Write(app, 1000));
        Assert.AreEqual((60, 60), (work.Scenes, work.Frames), $"{work}");
        Assert.AreEqual(60 * Count, work.Measured, $"A fixed width keeps the change in the text: {work}");
        Assert.AreEqual(0, work.Arranged, $"{work}");
        Assert.AreEqual(0, app.Allocations(() => Write(app, 100)));

        // What was written last is seen, and then everything rests.
        app.Advance(TimeSpan.FromMilliseconds(17));
        Assert.AreEqual($"{_values[7].Peek():0.0}", GetText(7));
        Assert.AreEqual(_step * 8 % 1000 / 10.0, _values[7].Peek());
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(0, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(1))).Frames);
    }

    [TestMethod]
    public void AValueAfterARest_IsThereAtOnce_AndTheNextOneWithTheNextFrame()
    {
        using var app = Show();
        app.Advance(TimeSpan.FromSeconds(1));
        _values[0].Set(1);
        app.Turn();
        Assert.AreEqual("1.0", GetText(0));
        _values[0].Set(2);
        app.Turn();
        Assert.AreEqual("1.0", GetText(0));
        app.Advance(TimeSpan.FromMilliseconds(17));
        Assert.AreEqual("2.0", GetText(0));
    }

    [TestMethod]
    public void WhatIsPostedAfterAValue_ReadsIt()
    {
        using var app = Show();
        app.Advance(TimeSpan.FromSeconds(1));
        for (var i = 1; i <= 3; i++)
        {
            var read = 0.0;
            _values[0].Set(i);
            app.Run(() => Dispatcher.Current.Post(() => read = _values[0].Value));
            app.Turn();
            Assert.AreEqual(i, read);
        }
    }

    [TestMethod]
    public void WithoutAFrame_TheValuesStillCome_ButNotSoOften()
    {
        // Such as a window that is behind another one: the system never says that it is time for the next frame.
        var time = new ManualTime();
        using var run = new ScriptedRun(new ScriptedPlatform(), CreateWindow(), time);
        run.Turn();
        var (count, last) = (0, GetText(0));
        for (var i = 1; i <= 1000; i++)
        {
            _values[0].Set(i);
            time.Advance(TimeSpan.FromMilliseconds(1));
            run.Turn();
            count += GetText(0) == last ? 0 : 1;
            last = GetText(0);
        }

        Assert.IsInRange(8, 12, count);
        time.Advance(TimeSpan.FromMilliseconds(100));
        run.Turn();
        Assert.StartsWith("1000", GetText(0), "The culture of the computer writes the rest.");
    }

    [TestMethod]
    public void AHiddenWindow_WakesTheAppOnce()
    {
        using var app = Show();
        app.ChangeState(WindowState.Hidden);
        app.Advance(TimeSpan.FromSeconds(1));
        var log = AppInspector.Get(app.Application).Frames;
        using var measuring = log.Listen();
        Write(app, 1000);
        Assert.IsLessThanOrEqualTo(2, log.GetWakes(TimeSpan.FromSeconds(1)).Wakes);
        app.ChangeState(WindowState.None);
        app.Advance(TimeSpan.FromMilliseconds(34));
        Assert.AreEqual($"{_values[0].Peek():0.0}", GetText(0));
    }

    [TestMethod]
    [DoNotParallelize]
    public void ATextThatWraps_AllocatesNothing()
    {
        var number = new LiveState<int>(0);
        var text = new TextBlock(() => $"Copied {number.Value} of 100000 files, and there are still some more of them to come") { Width = 160 };
        using var app = TestApplication.Show(text);
        void Change()
        {
            for (var i = 0; i < 60; i++)
            {
                number.Set((number.Peek() * 7) + 13 & 0xFFFF);
                app.Advance(TimeSpan.FromMilliseconds(17));
            }
        }

        Change();
        Assert.IsGreaterThan(30, text.Bounds.Height, "It has several lines.");
        Assert.AreEqual(0, app.Allocations(Change));
    }

    private string GetText(int index) => _texts[index].Shown!.Text.ToString();

    /// <summary>The first value has used up the frame, and the clock of a test stands still while it waits. The second one comes all the same.</summary>
    [TestMethod]
    [DataRow(TestThreads.One)]
    [DataRow(TestThreads.Two)]
    public void AValueThatComesLate_IsSeenByATestThatWaits(TestThreads threads)
    {
        var number = new LiveState<int>(0);
        using var app = new TestApplication(() => new Window("Test") { Content = new TextBlock(() => $"{number.Value}") }, new TestOptions { Threads = threads });
        number.Set(1);
        app.WaitUntil(() => app.Exists(Role.Text, "1"));
        var before = app.Application.TimeProvider.GetUtcNow();
        new Thread(() =>
        {
            Thread.Sleep(50);
            number.Set(2);
        }).Start();
        app.WaitUntil(() => app.Exists(Role.Text, "2"), TimeSpan.FromSeconds(2));
        Assert.AreEqual(before, app.Application.TimeProvider.GetUtcNow());

        // Without a wait, the pace is the one of the display again.
        number.Set(3);
        app.Turn();
        Assert.IsTrue(app.Exists(Role.Text, "2"));
        app.Advance(TimeSpan.FromMilliseconds(17));
        Assert.IsTrue(app.Exists(Role.Text, "3"));
    }

    /// <summary>Another thread writes all values, once for each millisecond.</summary>
    private void Write(TestApplication app, int milliseconds)
    {
        for (var i = 0; i < milliseconds; i++)
        {
            _step++;
            for (var j = 0; j < Count; j++)
            {
                _values[j].Set((_step * (j + 1) % 1000) / 10.0);
            }

            app.Advance(TimeSpan.FromMilliseconds(1));
        }
    }

    private TestApplication Show() => new(CreateWindow);

    private Window CreateWindow()
    {
        var rows = new WrapStack();
        for (var i = 0; i < Count; i++)
        {
            var value = _values[i];
            _texts[i] = new TextBlock(() => $"{value.Value:0.0}") { Width = 50, TextAlign = TextAlign.End };
            rows.Add(_texts[i]);
        }

        return new Window("Test") { Width = 600, Height = 400, Content = rows };
    }
}

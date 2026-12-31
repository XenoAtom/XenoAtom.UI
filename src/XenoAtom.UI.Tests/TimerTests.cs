// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Timers, and the press that needs one.</summary>
[TestClass]
public sealed class TimerTests
{
    private static readonly PointF64 s_place = new(20, 20);

    [TestMethod]
    public void Timer_CallsOnce_AndCanStartAgain()
    {
        var count = 0;
        using var app = Show(new VStack());
        var timer = new UITimer(Ms(100), () => count++);
        app.Advance(Ms(200));
        Assert.AreEqual(0, count, "Nobody has started it.");
        app.Run(timer.Start);
        app.Advance(Ms(99));
        Assert.AreEqual(0, count);
        Assert.IsTrue(timer.IsRunning);
        app.Advance(Ms(1));
        Assert.AreEqual(1, count);
        Assert.IsFalse(timer.IsRunning);
        app.Advance(Ms(1000));
        Assert.AreEqual(1, count);

        // Each start begins its time again, as for a search that waits for the last letter.
        for (var i = 0; i < 5; i++)
        {
            app.Run(timer.Start);
            app.Advance(Ms(60));
        }

        Assert.AreEqual(1, count);
        app.Advance(Ms(40));
        Assert.AreEqual(2, count);
        app.Run(timer.Start);
        app.Run(timer.Stop);
        app.Run(timer.Stop);
        app.Advance(Ms(1000));
        Assert.AreEqual(2, count);
    }

    [TestMethod]
    public void Timers_ComeInTheirOrder()
    {
        var log = "";
        using var app = Show(new VStack());
        app.Run(() =>
        {
            var start = GetTime(app);
            foreach (var (name, time) in new[] { ("c", 30), ("a", 10), ("b1", 20), ("b2", 20) })
            {
                new UITimer(Ms(time), () => log += $"{name} {(GetTime(app) - start).TotalMilliseconds}, ").Start();
            }
        });
        app.Advance(Ms(100));
        Assert.AreEqual("a 10, b1 20, b2 20, c 30, ", log);
    }

    [TestMethod]
    public void RepeatingTimer_KeepsItsBeat()
    {
        var times = new List<double>();
        using var app = Show(new VStack());
        UITimer? timer = null;
        app.Run(() =>
        {
            var start = GetTime(app);
            timer = new UITimer(Ms(100), () => times.Add((GetTime(app) - start).TotalMilliseconds)) { IsRepeating = true };
            timer.Start();
        });
        app.Advance(Ms(310));
        CollectionAssert.AreEqual(new double[] { 100, 200, 300 }, times);

        app.Run(timer!.Stop);
        app.Advance(Ms(1000));
        Assert.HasCount(3, times);
    }

    [TestMethod]
    public void RepeatingTimer_OfAnAppThatWasBusy_IsCalledOnce()
    {
        var clock = new TestClock();
        var times = new List<double>();
        using var app = new HotReloadTests.Reloaded(static () => new Window("Test"), clock);
        var start = clock.Now;
        new UITimer(Ms(100), () => times.Add((clock.Now - start).TotalMilliseconds)) { IsRepeating = true }.Start();
        foreach (var time in new[] { 100, 540, 599, 600, 700 })
        {
            clock.MoveTo(start + Ms(time));
            clock.RunDueTimers();
            app.Turn();
        }

        CollectionAssert.AreEqual(new double[] { 100, 540, 600, 700 }, times);
    }

    [TestMethod]
    public void TimerThatFails_DoesNotStopTheOthers()
    {
        var log = "";
        using var app = Show(new VStack());
        app.Application.Failed += error => log += $"{error.Message} ";
        app.Run(() =>
        {
            new UITimer(Ms(10), () => log += "first ").Start();
            new UITimer(Ms(10), static () => throw new InvalidOperationException("failed")).Start();
            new UITimer(Ms(10), () => log += "last ").Start();
        });
        app.Advance(Ms(10));
        Assert.AreEqual("first failed last ", log);
    }

    [TestMethod]
    public void Timer_CanChangeTheOthers()
    {
        var log = "";
        using var app = Show(new VStack());
        app.Run(() =>
        {
            var last = new UITimer(Ms(10), () => log += "last ");
            UITimer? again = null;
            again = new UITimer(Ms(10), () =>
            {
                log += "again ";
                last.Stop();
                if (log.Length < 15)
                {
                    again!.Start();
                }
            });
            again.Start();
            last.Start();
        });
        app.Advance(Ms(10));
        Assert.AreEqual("again ", log);
        app.Advance(Ms(100));
        Assert.AreEqual("again again again ", log);
    }

    [TestMethod]
    public void WhatATimerDoes_IsOfAProgram()
    {
        var log = "";
        var button = new Button("Go");
        button.Clicked += (_, e) => log += $"{e.IsFromProgram} ";
        using var app = Show(new VStack(button, new Button("Later").Click(() => new UITimer(Ms(10), button.Press).Start())));
        var command = new Command("Go", context => log += $"{context.IsFromProgram} ");
        app.Find(Accessibility.Role.Button, "Later").Click();
        app.Run(() => new UITimer(Ms(20), () => command.Execute(button)).Start());
        app.Advance(Ms(20));
        Assert.AreEqual("True True ", log);
    }

    [TestMethod]
    public void WrongTimes_AreRefused()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new UITimer(TimeSpan.Zero, static () => { }));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new UITimer(Ms(1), static () => { }) { Interval = -Ms(1) });
        Assert.ThrowsExactly<ArgumentNullException>(static () => new UITimer(Ms(1), null!));
        Assert.ThrowsExactly<InvalidOperationException>(static () => new UITimer(Ms(1), static () => { }).Start());
        using var app = Show(new VStack());
        var timer = new UITimer(TimeSpan.MaxValue / 4, static () => { });
        app.Run(timer.Start);
        app.Advance(Ms(10));
        Assert.IsTrue(timer.IsRunning);
    }

    [TestMethod]
    public void EndOfTheApplication_EndsItsTimers()
    {
        var count = 0;
        var timer = new UITimer(Ms(10), () => count++) { IsRepeating = true };
        using (var app = Show(new VStack()))
        {
            app.Run(timer.Start);
        }

        Assert.IsFalse(timer.IsRunning);
        using var next = Show(new VStack());
        next.Run(timer.Start);
        next.Advance(Ms(10));
        Assert.AreEqual(1, count);
    }

    [TestMethod]
    [DoNotParallelize] // It counts allocations.
    public void Timers_AllocateNothing()
    {
        var count = 0;
        using var app = Show(new VStack());
        var (once, often) = (new UITimer(Ms(30), () => count++), new UITimer(Ms(10), () => count++) { IsRepeating = true });
        app.Run(often.Start);
        app.Run(once.Start);
        app.Advance(Ms(100));
        Assert.AreEqual(0, app.Allocations(() =>
        {
            once.Start();
            app.Advance(Ms(100));
        }));
        Assert.IsGreaterThan(20, count);
    }

    [TestMethod]
    [DataRow(PointerKind.Mouse)]
    [DataRow(PointerKind.Touch)]
    [DataRow(PointerKind.Pen)]
    public void LongPress_ComesAfterHalfASecond_AndClicksNothing(PointerKind kind)
    {
        var log = "";
        var button = new Button("Go") { Width = 60, Height = 40 }.Click(() => log += "click ");
        var row = new VStack(button);
        row.OnPointerHeld((_, ref e) => (log, e.IsHandled) = ($"{log}held {e.IsFromProgram} ", true)).OnContextRequested(_ => log += "menu ");
        using var app = Show(row);
        Send(app, InputEventKind.PointerPressed, kind);
        app.Advance(Ms(499));
        Assert.IsTrue(button.IsPressed);
        Assert.AreEqual("", log);
        app.Advance(Ms(1));
        Assert.AreEqual("held False ", log);
        Assert.IsFalse(button.IsPressed, "The press has become something else.");
        Send(app, InputEventKind.PointerReleased, kind);
        app.Advance(Ms(2000));
        Assert.AreEqual("held False ", log);
    }

    [TestMethod]
    [DataRow(PointerKind.Mouse, "click ")]
    [DataRow(PointerKind.Touch, "menu 20 False ")]
    [DataRow(PointerKind.Pen, "menu 20 False ")]
    public void LongPress_OfAFingerAsksForTheMenu(PointerKind kind, string expected)
    {
        var log = "";
        var row = new VStack(new Button("Go") { Width = 60, Height = 40 }.Click(() => log += "click "));
        row.OnContextRequested(e =>
        {
            log += $"menu {e.PositionInWindow?.X} {e.IsFromProgram} ";
            e.IsHandled = true;
        });
        using var app = Show(row);
        Send(app, InputEventKind.PointerPressed, kind);
        app.Advance(Ms(600));
        Send(app, InputEventKind.PointerReleased, kind);
        Assert.AreEqual(expected, log);
    }

    [TestMethod]
    public void LongPress_ThatNobodyWants_IsAClick()
    {
        var log = "";
        using var app = Show(new Button("Go") { Width = 60, Height = 40 }.Click(() => log += "click "));
        Send(app, InputEventKind.PointerPressed, PointerKind.Touch);
        app.Advance(Ms(5000));
        Send(app, InputEventKind.PointerReleased, PointerKind.Touch);
        Assert.AreEqual("click ", log);
    }

    [TestMethod]
    [DataRow("up")]
    [DataRow("moves")]
    [DataRow("canceled")]
    [DataRow("captured")]
    [DataRow("removed")]
    [DataRow("dialog")]
    public void LongPress_EndsWithThePress(string end)
    {
        var count = 0;
        var pad = new Button("Go") { Width = 60, Height = 40 };
        var other = new Button("Other");
        var stack = new VStack(pad, other).OnPointerHeld((_, ref _) => count++);
        using var app = Show(stack);
        Send(app, InputEventKind.PointerPressed, PointerKind.Touch);
        app.Advance(Ms(300));
        switch (end)
        {
            case "up":
                Send(app, InputEventKind.PointerReleased, PointerKind.Touch);
                break;
            case "moves":
                Send(app, InputEventKind.PointerMoved, PointerKind.Touch, 30);
                Send(app, InputEventKind.PointerMoved, PointerKind.Touch);
                break;
            case "canceled":
                Send(app, InputEventKind.PointerCanceled, PointerKind.Touch);
                break;
            case "captured":
                app.Run(() => app.Window.Capture(other));
                break;
            case "removed":
                app.Run(() => stack.Remove(pad));
                break;
            default:
                app.Run(() => new Layer { IsModal = true, Content = new Probe(10, 10) }.Open(other));
                break;
        }

        app.Advance(Ms(1000));
        Assert.AreEqual(0, count);
    }

    [TestMethod]
    public void LongPress_ComesFromWhoHasPressed()
    {
        var log = "";
        using var app = Show(new Button("Go") { Width = 60, Height = 40 }.OnPointerHeld((_, ref e) => log += $"{e.IsFromProgram} "));
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = s_place, Button = PointerButton.Left, IsFromProgram = true });
        app.Advance(Ms(600));
        Assert.AreEqual("True ", log);
    }

    private static TimeSpan Ms(double time) => TimeSpan.FromMilliseconds(time);

    private static TimeSpan GetTime(TestApplication app) => ApplicationInfo.GetTime(app.Application.TimeProvider);

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 200, Height = 100, Content = content });

    private static void Send(TestApplication app, InputEventKind kind, PointerKind pointer, double x = 20) => app.Send(new InputEvent
    {
        Kind = kind,
        Position = new PointF64(x + (kind == InputEventKind.PointerMoved && x == 30 ? 20 : 0), 20),
        PointerKind = pointer,
        Button = kind is InputEventKind.PointerPressed or InputEventKind.PointerReleased ? PointerButton.Left : PointerButton.None,
    });
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>An app in a test with a real window thread.</summary>
[TestClass]
public sealed class TestingThreadTests
{
    private static object? s_kept;

    [TestMethod]
    public void TheTest_IsTheUIThread()
    {
        var threads = new List<(string What, int Thread)>();
        using var app = Show(new Button("Go").Click(() => Add("Click")), () => Add("Frame"));
        app.Find(Role.Button).Click();
        Assert.IsTrue(threads.Where(static item => item.What == "Click").All(static item => item.Thread == Environment.CurrentManagedThreadId));
        var frames = threads.Where(static item => item.What == "Frame").Select(static item => item.Thread).Distinct().ToArray();
        Assert.HasCount(1, frames);
        Assert.AreNotEqual(Environment.CurrentManagedThreadId, frames[0]);

        void Add(string what)
        {
            lock (threads)
            {
                threads.Add((what, Environment.CurrentManagedThreadId));
            }
        }
    }

    [TestMethod]
    public void ATurn_EndsWhenBothThreadsRest()
    {
        var isSlow = false;
        using var app = Show(new Button("Go"), () => Thread.Sleep(isSlow ? 30 : 0));
        var before = app.Capture();
        isSlow = true;
        app.Find(Role.Button).Hover();
        var frames = app.FrameCount;
        Assert.IsFalse(Inspection.BitmapComparison.Compare(before, app.Capture()).IsEqual);
        app.Turn();
        Assert.AreEqual(frames, app.FrameCount);
    }

    [TestMethod]
    public void AnException_OfTheWindowThread_FailsTheTest()
    {
        var fails = false;
        using var app = Show(new Button("Go"), static () => { });
        app.Platform.Do(() =>
        {
            fails = true;
            throw new NotSupportedException("The display is gone");
        });
        Assert.AreEqual("The display is gone", Assert.ThrowsExactly<NotSupportedException>(app.Turn).Message);
        Assert.IsTrue(fails);
    }

    [TestMethod]
    public void AnException_AtTheEnd_FailsTheTest()
    {
        var app = Show(new Button("Go"), static () => { });
        app.Platform.Do(static () => throw new NotSupportedException("The display is gone"));
        Assert.ThrowsExactly<NotSupportedException>(app.Dispose);
        app.Dispose();

        // Nothing is left on this thread.
        using var next = Show("Next", static () => { });
    }

    [TestMethod]
    public void AnException_AtTheStart_ComesOutOfTheConstructor()
    {
        Assert.ThrowsExactly<NotSupportedException>(static () => new TestApplication(static () => throw new NotSupportedException(), new TestOptions { Threads = TestThreads.Two }));
        using var next = Show("Next", static () => { });
    }

    [TestMethod]
    public void Allocations_AreThoseOfEachThread()
    {
        using (var one = new TestApplication(static () => new Window("Test"), new TestOptions { Threads = TestThreads.One }))
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => one.AllocationsByThread(one.Turn));
        }

        var (inHandler, inFrame) = (0, 0);
        using var app = Show(new Button("Go").Click(() => Allocate(inHandler)), () => Allocate(inFrame));
        var center = app.Find(Role.Button).Bounds.Center;
        Assert.AreEqual(default, app.AllocationsByThread(() =>
        {
            app.MovePointer(center);
            app.LeavePointer();
        }));

        // The handler gets an object with what the event says.
        inHandler = 1000;
        var bytes = app.AllocationsByThread(Click);
        Assert.IsTrue(bytes is { UIThread: >= 1000 and < 1100, WindowThread: 0 }, $"{bytes}");
        (inHandler, inFrame) = (0, 1000);
        bytes = app.AllocationsByThread(Click);
        Assert.IsTrue(bytes is { UIThread: < 100, WindowThread: >= 1000 }, $"{bytes}");
        Assert.AreEqual(bytes.Total, app.Allocations(Click));

        void Click()
        {
            app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = center, Button = PointerButton.Left });
            app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = center, Button = PointerButton.Left });
        }
    }

    [TestMethod]
    public void WaitUntil_WaitsForAThirdThread()
    {
        var count = new State<int>(0);
        using var app = Show(new TextBlock(() => $"{count.Value}"), static () => { });
        var dispatcher = app.Application.Dispatcher;
        var thread = new Thread(() =>
        {
            for (var i = 0; i < 3; i++)
            {
                dispatcher.Post(() => count.Value++);
            }
        });
        thread.Start();
        app.WaitUntil(() => app.Exists(Role.Text, "3"));
        thread.Join();
        Assert.ThrowsExactly<TestFailedException>(() => app.WaitUntil(() => count.Value == 4, TimeSpan.FromMilliseconds(20)));
    }

    [TestMethod]
    [DataRow(TestThreads.One)]
    [DataRow(TestThreads.Two)]
    public void WhatWasPostedLast_StillRuns(TestThreads threads)
    {
        var app = new TestApplication(static () => new Window("Test"), new TestOptions { Threads = threads });
        app.Application.Dispatcher.Post(static () => throw new NotSupportedException("Last"));
        app.Window.Close();
        Assert.AreEqual("Last", Assert.ThrowsExactly<NotSupportedException>(app.Dispose).Message);
        using var next = Show("Next", static () => { });
    }

    [TestMethod]
    public void TheLastTurn_EndsWhenTheWindowThreadRests()
    {
        var isDone = false;
        using var app = Show(new Button("Go"), static () => { });
        app.Platform.Do(() =>
        {
            Thread.Sleep(60);
            Volatile.Write(ref isDone, true);
        });
        app.Application.Dispatcher.Post(() => app.Application.Dispatcher.Post(static () => { }));
        app.Window.Close();
        app.Turn();
        Assert.IsFalse(app.IsRunning);
        Assert.IsTrue(Volatile.Read(ref isDone));
    }

    [TestMethod]
    public void WaitUntil_SleepsWhileNothingHappens()
    {
        var asked = 0;
        using var app = Show("Text", static () => { });
        Assert.ThrowsExactly<TestFailedException>(() => app.WaitUntil(() => ++asked == 1000, TimeSpan.FromMilliseconds(50)));
        Assert.IsLessThan(6, asked);
    }

    [TestMethod]
    public void WaitUntil_SleepsAlsoForAPartOfAMillisecond()
    {
        var asked = 0;
        using var app = Show("Text", static () => { });
        Assert.ThrowsExactly<TestFailedException>(() => app.WaitUntil(() => ++asked < 0, TimeSpan.FromMicroseconds(900)));
        Assert.IsLessThan(6, asked);
    }

    [TestMethod]
    public void AfterAnException_OfTheWindowThread_TheAppHasEnded()
    {
        using var app = Show(new Button("Go"), static () => { });
        app.Platform.Do(static () => throw new NotSupportedException());
        Assert.ThrowsExactly<NotSupportedException>(app.Turn);
        Assert.IsFalse(app.IsRunning, "A test that goes on would only see that nothing happens any more.");
    }

    [TestMethod]
    public void AMotion_NeedsNoUIThread()
    {
        // The frames of the way come while the test, which is the UI thread, only moves the clock.
        var isOpen = new State<bool>(false);
        using var app = Show(new If(() => isOpen.Value, static () => new Probe(20, 20)).Transition(Transition.Fade, Motion.Quarter), static () => { });
        var (frames, scene) = (app.FrameCount, app.Window.SceneNumber);
        isOpen.Value = true;
        app.Turn();
        app.FinishMotion();
        Assert.IsGreaterThan(5, app.FrameCount - frames);
        Assert.IsLessThan(3, app.Window.SceneNumber - scene);
    }

    private static TestApplication Show(Visual content, Action presenting)
        => new(() => new Window("Test") { Content = content }, new TestOptions { HasMotion = true, Threads = TestThreads.Two, Presenting = presenting });

    private static void Allocate(int bytes) => s_kept = bytes == 0 ? s_kept : new byte[bytes];

    /// <summary>A test calls a method of the app itself, without <see cref="TestApplication.Run"/>. What the app awaits comes back to its thread.</summary>
    [TestMethod]
    [DataRow("window")]
    [DataRow("tab")]
    [DataRow("command")]
    public void WhatATestCallsBetweenTurns_ComesBackToTheUIThread(string kind)
    {
        var text = new TextBlock("Before");
        var tab = new Tab("One", text);
        Window window = null!;
        using var app = new TestApplication(() => window = new Window("Test") { Content = new TabView(tab) });
        var outer = SynchronizationContext.Current;
        var goesOn = new TaskCompletionSource();
        async Task ChangeAsync()
        {
            await goesOn.Task;
            text.Text = "After";
        }

        if (kind == "window")
        {
            window.Closing += async e =>
            {
                e.IsCanceled = true;
                await ChangeAsync();
            };
            window.RequestClose();
        }
        else if (kind == "tab")
        {
            tab.Closing += async e =>
            {
                e.IsCanceled = true;
                await ChangeAsync();
            };
            tab.RequestClose();
        }
        else
        {
            Assert.IsTrue(new Command("Change", ChangeAsync).Execute());
        }

        Assert.AreSame(outer, SynchronizationContext.Current, "An await of the test does not wait for the application.");
        new Thread(goesOn.SetResult).Start();
        app.WaitUntil(() => text.Text == "After");
    }

    /// <summary>An exception of a command is one of the app, also when a test has started it.</summary>
    [TestMethod]
    public void ACommandThatFailsAfterAnAwait_FailsTheTest()
    {
        using var app = TestApplication.Show("Text");
        Assert.IsTrue(new Command("Fail", async () =>
        {
            await Task.Yield();
            throw new InvalidOperationException("The disk is full.");
        }).Execute());
        Assert.AreEqual("The disk is full.", Assert.ThrowsExactly<InvalidOperationException>(() => app.Turn()).Message);
    }
}

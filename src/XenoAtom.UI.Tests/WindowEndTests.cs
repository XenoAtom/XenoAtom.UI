// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Windows that close while others open, move or fail: each one closes once, after those that belong to it, and nothing of it stays.</summary>
[TestClass]
public sealed class WindowEndTests
{
    private readonly WindowArea _area = new();
    private readonly List<string> _log = [];

    [TestMethod]
    public void WhatALeavingWindowOpens_ClosesWithIt_AlsoAfterAnError()
    {
        using var app = Start();
        var owner = Create("A");
        var late = Create("Late", owner);
        owner.Content = new Hook { Detached = () => { _area.Show(late); throw new InvalidOperationException("On the way."); } };
        app.Run(() => _area.Show(owner));
        app.Run(() => Assert.ThrowsExactly<InvalidOperationException>(owner.Close));
        Assert.IsFalse(late.IsOpen);
        Assert.AreEqual("Late A", string.Join(" ", _log));
        Assert.HasCount(1, app.Application.OpenWindows);
    }

    [TestMethod]
    public void AnAreaWithoutWindow_ClosesAllThatBelongsToAWindow_AlsoAfterAnError()
    {
        using var app = Start();
        var (inside, detached) = (new WindowArea(), new WindowArea());
        var owner = Create("A", content: inside);
        var (deep, first, second, late) = (Create("Deep"), Create("First", owner), Create("Second", owner), Create("Late", owner));
        first.Closed += static (_, _) => throw new InvalidOperationException("Closed.");
        second.Closed += (_, _) => detached.Show(late);
        detached.Show(owner);
        inside.Show(deep);
        detached.Show(first);
        app.Run(() => _area.Show(second));
        app.Run(() => Assert.ThrowsExactly<InvalidOperationException>(owner.Close));
        Assert.AreEqual("First Second Late Deep A", string.Join(" ", _log));
        Assert.IsEmpty(detached.Windows);
        Assert.IsEmpty(_area.Windows);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AWindowThatClosesWhenItArrives_ClosesOnce_AfterItsOwn(bool fails)
    {
        using var app = Start();
        var owner = Create("A");
        owner.Content = new Hook { Attached = () => CloseOnTheScreen(owner) };
        var tool = Create("B", owner);
        app.Run(() => { _area.Show(owner); _area.Show(tool); });
        var opensAgain = !fails;
        owner.Closed += (_, _) =>
        {
            if (opensAgain)
            {
                opensAgain = false;
                _area.Show(owner);
            }

            if (fails)
            {
                throw new InvalidOperationException("Closed.");
            }
        };
        app.Run(() =>
        {
            if (fails)
            {
                Assert.ThrowsExactly<InvalidOperationException>(() => app.Application.Show(owner));
            }
            else
            {
                app.Application.Show(owner);
            }
        });
        Assert.AreEqual("B A", string.Join(" ", _log));
        Assert.IsFalse(tool.IsOpen);
        Assert.AreEqual(!fails, owner.IsOpen, "A handler has opened it again, without the tool of before.");
    }

    [TestMethod]
    public void AWindowThatClosesOnTheWay_TakesAllThatBelongsToItAlong()
    {
        using var app = Start();
        var inside = new WindowArea();
        var owner = Create("A");
        var tool = Create("B", owner);
        var (deep, late, lateOfTool) = (Create("Deep"), Create("Late", owner), Create("LateOfTool", tool));
        owner.Content = new VStack(inside, new Hook { Detached = () => { _area.Show(lateOfTool); owner.Close(); } });
        tool.Closed += (_, _) => app.Application.Show(late);
        app.Run(() => { _area.Show(owner); inside.Show(deep); _area.Show(tool); });
        app.Run(() => app.Application.Show(owner));
        Assert.AreEqual("LateOfTool B Late Deep A", string.Join(" ", _log));
        Assert.HasCount(1, app.Application.OpenWindows);
    }

    [TestMethod]
    public void AWindowThatClosesOnTheWay_BeginsAnew()
    {
        var platform = new ScriptedPlatform();
        using var run = new ScriptedRun(platform, new Window("Main") { Content = _area }, new TestClock());
        run.Turn();
        var window = Create("A");
        var answer = new TaskCompletionSource();
        var asks = 0;
        window.Closing += async _ => { asks++; await answer.Task; };
        window.Content = new Hook { Detached = window.Close };
        _area.Show(window);
        _area.SetPlace(window, RectF64.FromSize(40, 20, 150, 100));
        window.RequestClose();
        Application.Current.Show(window);
        Assert.IsFalse(window.IsOpen);
        Application.Current.Show(window);
        run.Turn();
        Assert.IsNull(platform.Windows[1].Request.PlacedIn, "It is no window that comes from an area.");
        Assert.AreEqual(new SizeF64(200, 120), platform.Windows[1].Request.Size);
        window.RequestClose();
        Assert.AreEqual(2, asks);
        answer.SetResult();
    }

    [TestMethod]
    public void AWindowThatFailsToOpen_LeavesNothingInItsOwnArea()
    {
        using var app = Start();
        var inside = new WindowArea();
        var deep = Create("Deep");
        var window = Create("A");
        window.Content = new VStack(inside, new Hook { Attached = () => { inside.Show(deep); throw new InvalidOperationException("On the way."); } });
        app.Run(() => Assert.ThrowsExactly<InvalidOperationException>(() => app.Application.Show(window)));
        Assert.IsFalse(deep.IsOpen);
        app.Run(() => Assert.ThrowsExactly<InvalidOperationException>(() => _area.Show(window)));
        Assert.IsFalse(deep.IsOpen);
        Assert.AreEqual("Deep Deep", string.Join(" ", _log));
    }

    [TestMethod]
    public void ManyNewWindowsOnTheWay_LeaveNoneOfTheOthersBehind()
    {
        using var app = Start();
        var owner = Create("A");
        var tool = Create("B", owner);
        var count = 0;
        app.Run(() => { _area.Show(owner); _area.Show(tool); OpenNext(); });
        app.Run(() => app.Application.Show(owner));
        Assert.IsFalse(tool.IsInner);

        void OpenNext()
        {
            if (++count < 40)
            {
                _area.Show(new Window("Next") { Owner = owner, Content = new Hook { Detached = OpenNext } });
            }
        }
    }

    [TestMethod]
    public void AnOwnerInAnAreaWithoutWindow_BringsItsToolFromTheScreen()
    {
        using var app = Start();
        var (owner, other) = (Create("A"), new WindowArea());
        var tool = Create("B", owner);
        app.Run(() => { _area.Show(owner); _area.Show(tool); app.Application.Show(tool); });
        app.Run(() => app.Window.Content = null);
        app.Run(() => other.Show(owner));
        CollectionAssert.AreEqual(new[] { owner, tool }, other.Windows.ToArray());
        Assert.HasCount(1, app.Application.SystemWindows);
    }

    [TestMethod]
    public void AnAreaThatComesIntoAWindowOnTheWay_ActivatesItsWindow()
    {
        using var app = Start();
        var next = new WindowArea();
        var window = Create("A", content: new Hook { Detached = () => app.Window.Content = next });
        app.Run(() => _area.Show(window));
        app.Run(() => next.Show(window));
        Assert.AreSame(app.Application, window.Application);
        Assert.IsTrue(window.IsActive);
    }

    [TestMethod]
    public void CloseAll_AsksAWindowOnTheScreen_AlsoWithoutAWindowAroundTheArea()
    {
        using var app = Start();
        var owner = Create("A");
        var tool = Create("B", owner);
        tool.Closing += static e => { e.IsCanceled = true; return default; };
        app.Run(() => { _area.Show(owner); _area.Show(tool); app.Application.Show(tool); });
        app.Run(() => app.Window.Content = null);
        Task<bool> closed = null!;
        app.Run(() => closed = _area.CloseAllAsync());
        Assert.IsFalse(closed.Result);
        Assert.IsTrue(owner.IsOpen);
        Assert.IsTrue(tool.IsOpen);
    }

    [TestMethod]
    public void CloseAll_GoesOnAfterAnError()
    {
        using var app = Start();
        var (a, b) = (Create("A"), Create("B"));
        b.Closed += static (_, _) => throw new InvalidOperationException("Closed.");
        app.Run(() => { _area.Show(a); _area.Show(b); });
        Task<bool> closed = null!;
        app.Run(() => closed = _area.CloseAllAsync());
        Assert.IsTrue(closed.IsFaulted);
        Assert.IsEmpty(_area.Windows);
        Assert.AreEqual("B A", string.Join(" ", _log));
    }

    [TestMethod]
    public void TheLastWindow_CanStillOpenTheNextOne()
    {
        var next = new Window("Next");
        var first = new Window("First");
        first.Content = new Hook { Detached = () => Application.Current.Show(new Window("Late") { Owner = first }) };
        first.Closed += (_, _) => Application.Current.Show(next);
        using var run = new ScriptedRun(new ScriptedPlatform(), first, new TestClock());
        run.Turn();
        first.Close();
        run.Turn();
        Assert.IsTrue(next.IsOpen);
        Assert.IsTrue(run.Runner.IsRunning);
    }

    [TestMethod]
    public void AWindowThatFailsAfterItHasClosedTheLastOne_EndsTheApplication()
    {
        var first = new Window("First");
        var next = new Window("Next") { Content = new Hook { Attached = () => { first.Close(); throw new InvalidOperationException("On the way."); } } };
        using var run = new ScriptedRun(new ScriptedPlatform(), first, new TestClock());
        run.Turn();
        Assert.ThrowsExactly<InvalidOperationException>(() => Application.Current.Show(next));
        Assert.IsFalse(run.Runner.IsRunning);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFirstWindowThatTheAppHasShown_OpensOnce_AndEndsTheApplication(bool hasOther)
    {
        var first = new Window("First");
        using var runner = new ApplicationRunner(new ScriptedPlatform(), () =>
        {
            if (hasOther)
            {
                Application.Current.Show(new Window("Other"));
            }

            Application.Current.Show(first);
            return first;
        });
        runner.Turn();
        var windows = Application.Current.Windows.ToArray();
        Assert.HasCount(hasOther ? 2 : 1, windows);
        Assert.AreSame(first, windows[^1]);
        foreach (var window in windows)
        {
            Assert.IsTrue(runner.IsRunning);
            window.Close();
        }

        Assert.IsFalse(runner.IsRunning);
    }

    [TestMethod]
    public void AFirstWindowInAnAreaThatNobodySees_IsRefused()
    {
        var error = Assert.ThrowsExactly<InvalidOperationException>(() => new ApplicationRunner(new ScriptedPlatform(), () =>
        {
            var window = new Window("First");
            _area.Show(window);
            return window;
        }));
        StringAssert.Contains(error.Message, "Return the window with the area.");
    }

    [TestMethod]
    public void TheLastWindow_EndsTheApplication_WhenNothingIsLeftOfTheFirst()
    {
        using var runner = new ApplicationRunner(new ScriptedPlatform(), static () => new Window("First"));
        runner.Turn();
        var next = new Window("Next");
        var first = Replace(runner, next);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.IsFalse(first.IsAlive);
        Assert.IsTrue(runner.IsRunning);
        next.Close();
        Assert.IsFalse(runner.IsRunning);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference Replace(ApplicationRunner runner, Window next)
    {
        var first = Application.Current.Windows[0];
        Application.Current.Show(next);
        first.Close();
        runner.Turn();
        return new WeakReference(first);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AWindowBeforeTheFirstOne_CanCloseBeforeIt(bool isSingle)
    {
        var platform = isSingle ? new ScriptedPlatform { Features = PlatformFeatures.None } : new ScriptedPlatform();
        using var runner = new ApplicationRunner(platform, static () =>
        {
            var splash = new Window("Splash");
            Application.Current.Show(splash);
            splash.Close();
            return new Window("First");
        });
        runner.Turn();
        Assert.IsTrue(runner.IsRunning);
        Assert.HasCount(1, platform.Windows);
    }

    [TestMethod]
    public void ATaskAfterTheWindowHasOpenedAgain_BelongsToIt()
    {
        using var app = Start();
        var window = Create("A");
        BackgroundTask? next = null;
        window.Closed += (_, _) =>
        {
            if (next is null)
            {
                app.Application.Show(window);
                next = BackgroundTask.Start(window, "Next", Wait);
            }
        };
        app.Run(() => _area.Show(window));
        BackgroundTask before = null!;
        app.Run(() => before = BackgroundTask.Start(window, "Before", Wait));
        app.Run(() => app.Window.Content = null);
        app.Run(window.Close);
        Assert.IsTrue(before.HasLeftWindow);
        Assert.IsFalse(next!.HasLeftWindow);
        app.Run(() => { before.Cancel(); next.Cancel(); });
    }

    [TestMethod]
    public void AnAreaThatComesBack_ShowsItsTasksInTheTaskBar()
    {
        using var app = Start();
        var window = Create("A");
        app.Run(() => _area.Show(window));
        BackgroundTask task = null!;
        app.Run(() => task = BackgroundTask.Start(window, "Work", Wait));
        app.Run(() => app.Window.Content = null);
        Assert.AreEqual(WindowProgressKind.None, app.FindWindow("Main").Progress.Kind);
        app.Run(() => app.Window.Content = _area);
        Assert.AreEqual(WindowProgressKind.Unknown, app.FindWindow("Main").Progress.Kind);
        app.Run(task.Cancel);
    }

    private static Task Wait(BackgroundTask task) => Task.Delay(Timeout.Infinite, task.CancellationToken);

    private static void CloseOnTheScreen(Window window)
    {
        if (!window.IsInner)
        {
            window.Close();
        }
    }

    private TestApplication Start()
    {
        var app = new TestApplication(() => new Window("Main") { TitleBar = null, Content = _area, Width = 600, Height = 400 });
        app.Activate();
        return app;
    }

    private Window Create(string title, Window? owner = null, Visual? content = null)
    {
        var window = new Window(title) { Owner = owner, Width = 200, Height = 120, Content = content };
        window.Closed += (_, _) => _log.Add(title);
        return window;
    }

    private sealed class Hook : Visual
    {
        public Action? Attached { get; init; }

        public Action? Detached { get; init; }

        protected override void OnAttached() => Attached?.Invoke();

        protected override void OnDetached() => Detached?.Invoke();
    }
}

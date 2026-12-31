// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A window that goes from an area to the screen or back, while code of the app fails, closes windows or opens new ones.</summary>
[TestClass]
public sealed class WindowMoveTests
{
    private readonly WindowArea _area = new();
    private readonly List<string> _log = [];

    [TestMethod]
    public void AnErrorOnTheWay_ComesAtTheEnd_AndAllArrive()
    {
        using var app = Start();
        var fails = true;
        var owner = Create("A", content: new Hook { Detached = () => Fail(fails) });
        var tool = Create("B", owner);
        Show(app, owner, tool);
        app.Run(() => Assert.AreEqual("On the way.", Assert.ThrowsExactly<InvalidOperationException>(() => app.Application.Show(owner)).Message));
        Assert.IsEmpty(_area.Windows);
        foreach (var window in (ReadOnlySpan<Window>)[owner, tool])
        {
            Assert.IsTrue(window.IsOpen);
            Assert.IsFalse(window.IsInner);
            Assert.AreSame(app.Application, window.Application);
        }

        app.Run(() => Assert.ThrowsExactly<InvalidOperationException>(() => _area.Show(owner)));
        CollectionAssert.AreEqual(new[] { owner, tool }, _area.Windows.ToArray());
        Assert.HasCount(1, app.Application.Windows.Where(static window => !window.IsInner).ToArray());
        fails = false;
        app.Run(owner.Close);
        Assert.AreEqual("B A", Log);
    }

    [TestMethod]
    public void AnErrorOnTheWay_LeavesNoWindowOfTheSystem()
    {
        var platform = new ScriptedPlatform();
        using var run = new ScriptedRun(platform, new Window("Main") { Content = _area }, new TestClock());
        run.Turn();
        var window = Create("A", content: new Hook { Detached = static () => Fail(true) });
        Application.Current.Show(window);
        run.Turn();
        Assert.HasCount(2, platform.Windows);
        Assert.ThrowsExactly<InvalidOperationException>(() => _area.Show(window));
        run.Turn();
        Assert.HasCount(1, platform.Windows);
        Assert.IsTrue(window.IsOpen);
        CollectionAssert.AreEqual(new[] { window }, _area.Windows.ToArray());
    }

    [TestMethod]
    public void AWindowThatCannotArrive_Closes()
    {
        using var app = Start();
        var fails = false;
        var owner = Create("A", content: new Hook { Attached = () => Fail(fails) });
        var tool = Create("B", owner);
        Show(app, owner, tool);
        fails = true;
        app.Run(() => Assert.ThrowsExactly<InvalidOperationException>(() => app.Application.Show(owner)));
        Assert.IsFalse(owner.IsOpen);
        Assert.IsFalse(tool.IsOpen, "It belongs to a window that is gone.");
        Assert.AreEqual("B A", Log);
        Assert.HasCount(1, app.Application.OpenWindows);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AWindowThatIsClosedOnTheWay_DoesNotOpenAgain(bool isOwner)
    {
        using var app = Start();
        var owner = Create("A");
        var tool = Create("B", owner);
        tool.Content = new Hook { Detached = () => (isOwner ? owner : tool).Close() };
        Show(app, owner, tool);
        app.Run(() => app.Application.Show(owner));
        Assert.AreEqual(isOwner ? "B A" : "B", Log);
        Assert.IsFalse(tool.IsOpen);
        Assert.AreEqual(!isOwner, owner.IsOpen);
        Assert.HasCount(isOwner ? 1 : 2, app.Application.OpenWindows);
        Assert.IsEmpty(_area.Windows);
    }

    [TestMethod]
    public void AWindowThatAlwaysOpensAnother_DoesNotStopTheMove()
    {
        using var app = Start();
        var owner = Create("A");
        var count = 0;
        Show(app, owner);
        app.Run(Open);
        app.Run(() => app.Application.Show(owner));
        Assert.IsLessThan(40, count);
        Assert.IsTrue(owner.IsOpen);

        void Open()
        {
            // The test ends too when nothing stops it.
            if (++count < 40)
            {
                _area.Show(new Window("Next") { Owner = owner, Content = new Hook { Detached = Open } });
            }
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AWindowThatJustOpens_CannotBeMoved(bool isOwner)
    {
        using var app = Start();
        var owner = Create("A");
        var window = Create("B", owner);
        window.Content = new Hook { Attached = () => app.Application.Show(isOwner ? owner : window) };
        Show(app, owner);
        app.Run(() => Assert.ThrowsExactly<InvalidOperationException>(() => _area.Show(window)));
        Assert.IsFalse(window.IsOpen);
        CollectionAssert.AreEqual(new[] { app.Window, owner }, app.Application.OpenWindows.ToArray());
        CollectionAssert.AreEqual(new[] { owner }, _area.Windows.ToArray());
        Assert.HasCount(1, app.Application.Windows.Where(static other => !other.IsInner).ToArray());
    }

    [TestMethod]
    public void WindowsInAnAreaWithoutWindow_ComeWithTheirOwner()
    {
        var owner = Create("A");
        var tool = Create("B", owner);
        _area.Show(owner);
        _area.Show(tool);
        using var app = new TestApplication(static () => new Window("Main"));
        app.Run(() => app.Application.Show(owner));
        Assert.AreSame(app.Application, tool.Application);
        Assert.IsEmpty(_area.Windows);
        Assert.IsEmpty(_log);
    }

    [TestMethod]
    public void AWindowInAnAreaOfTheWindow_StaysThere()
    {
        using var app = Start();
        var inside = new WindowArea();
        var owner = Create("A", content: inside);
        var child = Create("B", owner);
        app.Run(() =>
        {
            _area.Show(owner);
            inside.Show(child);
            app.Application.Show(owner);
        });
        CollectionAssert.AreEqual(new[] { child }, inside.Windows.ToArray());
        Assert.AreSame(app.Application, child.Application);
        CollectionAssert.AreEqual(new[] { app.Window, owner }, app.Application.Windows.Where(static window => !window.IsInner).ToArray());
    }

    [TestMethod]
    public void TheOrder_StaysTheOneInWhichTheyWereOpened()
    {
        using var app = Start();
        var (a, b, c) = (Create("A"), Create("B"), Create("C"));
        Show(app, a, b, c);
        app.Run(() =>
        {
            app.Application.Show(b);
            _area.Show(b);
            app.Application.Show(a);
            _area.Show(a);
        });
        app.Run(app.Window.Close);
        Assert.AreEqual("C B A", Log);
    }

    [TestMethod]
    public void AQuestionBeforeTheClose_IsStillAsked()
    {
        using var app = Start();
        var window = Create("A");
        var answer = new TaskCompletionSource();
        var asked = 0;
        window.Closing += async e =>
        {
            asked++;
            await answer.Task;
            e.IsCanceled = true;
        };
        Show(app, window);
        app.Run(window.RequestClose);
        app.Run(() => app.Application.Show(window));
        app.Run(window.RequestClose);
        Assert.AreEqual(1, asked);
        app.Run(answer.SetResult);
        Assert.IsTrue(window.IsOpen);
        app.Run(() => window.Closing += static e => default);
        app.Run(window.RequestClose);
        Assert.AreEqual(2, asked, "It can be asked again.");
    }

    [TestMethod]
    public void AModalWindowOnTheScreen_StillBlocksItsOwner()
    {
        using var app = Start();
        var field = new TextBox();
        var owner = Create("A", content: field);
        var question = Create("B", owner);
        question.IsModal = true;
        var other = Create("C", content: new TextBox());
        Show(app, other, owner, question);
        Assert.IsFalse(app.Window.CanUse(field));
        app.Run(() => app.Application.Show(question));
        Assert.IsFalse(app.Window.CanUse(field));
        Assert.IsTrue(app.Window.CanUse(other.Content!));
        app.Run(question.Close);
        Assert.IsTrue(app.Window.CanUse(field));
    }

    [TestMethod]
    public void CtrlF4_LeavesAWindowThatWentToTheScreen()
    {
        using var app = Start();
        var window = Create("A");
        Show(app, window);
        app.Run(() => app.Application.Show(window));
        app.FindWindow("Main").Activate();
        app.PressKey(Key.F4, KeyModifiers.Control);
        Assert.IsTrue(window.IsOpen);
    }

    [TestMethod]
    public void TheTaskBar_ShowsTheTasksThatAreLeft()
    {
        using var app = Start();
        var (a, b) = (Create("A"), Create("B"));
        Show(app, a, b);
        var tasks = new List<BackgroundTask>();
        app.Run(() =>
        {
            foreach (var window in (ReadOnlySpan<Window>)[a, b])
            {
                tasks.Add(BackgroundTask.Start(window, window.Title, static task => Task.Delay(Timeout.Infinite, task.CancellationToken)));
            }
        });
        app.Run(() => 
        {
            tasks[0].Report(0);
            tasks[1].Report(1);
        });
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(.5, GetProgress().Value);
        app.Run(() => app.Application.Show(a));
        Assert.AreEqual(1, GetProgress().Value);
        app.Run(() => tasks[1].Report(.5));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(.5, GetProgress().Value);

        // The area leaves, and its window closes there.
        app.Run(() => app.Window.Content = null);
        Assert.AreEqual(WindowProgressKind.None, GetProgress().Kind);
        app.Run(b.Close);
        Assert.IsTrue(tasks[1].HasLeftWindow);
        Assert.IsFalse(tasks[0].HasLeftWindow);
        app.Run(() => tasks.ForEach(static task => task.Cancel()));

        WindowProgress GetProgress() => app.FindWindow("Main").Progress;
    }

    private string Log => string.Join(" ", _log);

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

    private void Show(TestApplication app, params Window[] windows) => app.Run(() => Array.ForEach(windows, _area.Show));

    private static void Fail(bool isNow)
    {
        if (isNow)
        {
            throw new InvalidOperationException("On the way.");
        }
    }

    private sealed class Hook : Visual
    {
        public Action? Attached { get; init; }

        public Action? Detached { get; init; }

        protected override void OnAttached() => Attached?.Invoke();

        protected override void OnDetached() => Detached?.Invoke();
    }
}

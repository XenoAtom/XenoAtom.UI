// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Tests;

/// <summary>Events in an order that nobody expects: clicks that wait in the queue, windows and layers that open or close while others do, and late answers.</summary>
[TestClass]
public sealed class WindowOrderTests
{
    [TestMethod]
    public void LaterDoesNotActivateAnUnseenButton()
    {
        var clicks = 0;
        var window = new Window("Test") { Content = new Button("Cancel") };
        using var run = HostingTests.Start(new ScriptedPlatform(), window);
        run.Turn();
        run.Window.Answers.Enqueue(PresentResult.Later);
        window.Content = new Button("Delete").Click(() => clicks++);
        run.Turn();
        Assert.IsTrue(run.Window.IsFrameWanted);
        Click(run.Window.Sink);
        run.Turn();
        Assert.AreEqual(0, clicks);
    }

    [TestMethod]
    public void ModalLayerBlocksAlreadyQueuedClicks()
    {
        var clicks = 0;
        var window = new Window("Test");
        var modal = new Layer { Content = new Button("OK"), IsModal = true };
        window.Content = new Button("Open").Click(() =>
        {
            if (++clicks == 1) modal.Open(window);
        });
        using var run = HostingTests.Start(new ScriptedPlatform(), window);
        run.Turn();
        Click(run.Window.Sink);
        Click(run.Window.Sink);
        run.Turn();
        Assert.IsTrue(modal.IsOpen);
        Assert.AreEqual(1, clicks);
    }

    [TestMethod]
    public void NewOwnedWindowCanVetoPendingClose()
    {
        var answer = new TaskCompletionSource();
        var owner = new Window("Owner");
        owner.Closing += async _ => await answer.Task;
        using var run = HostingTests.Start(new ScriptedPlatform(), owner);
        run.Turn();
        owner.RequestClose();
        var child = new Window("Unsaved") { Owner = owner };
        child.Closing += e => { e.IsCanceled = true; return default; };
        Application.Current.Show(child);
        run.Turn();
        answer.SetResult();
        run.Turn();
        Assert.IsNotNull(child.Application);
    }

    [TestMethod]
    public void OneSystemQuitAsksEachWindowOnce()
    {
        var owner = new Window("Owner");
        var child = new Window("Child") { Owner = owner };
        var questions = 0;
        child.Closing += e => { questions++; e.IsCanceled = true; return default; };
        using var run = HostingTests.Start(new ScriptedPlatform(), owner);
        Application.Current.Show(child);
        run.Turn();
        foreach (var window in run.Platform.Windows) window.Sink.CloseRequested(CloseReason.System);
        run.Turn();
        Assert.AreEqual(1, questions);
    }

    [TestMethod]
    public void ClosingAnOwnerFromChildDetachIsSafe()
    {
        var owner = new Window("Owner");
        using var run = HostingTests.Start(new ScriptedPlatform(), owner);
        var child = new Window("Child") { Owner = owner, Content = new Hook(onDetach: owner.Close) };
        Application.Current.Show(child);
        run.Turn();
        owner.Close();
        run.Turn();
        CollectionAssert.AreEqual(new[] { "Close Child", "Close Owner" }, run.Platform.Log.TakeLast(2).ToArray());
    }

    [TestMethod]
    public void OpeningOwnerCountsAgainstWindowLimit()
    {
        var owner = new Window("Owner");
        var child = new Window("Child") { Owner = owner };
        owner.Content = new Hook(onAttach: () => Application.Current.Show(child));
        Assert.ThrowsExactly<PlatformNotSupportedException>(() =>
        {
            using var run = HostingTests.Start(new ScriptedPlatform { Features = 0 }, owner);
            run.Turn();
        });
    }

    [TestMethod]
    public void ChildOpenedDuringAttachHasPlatformOwner()
    {
        var owner = new Window("Owner");
        var child = new Window("Child") { Owner = owner, IsModal = true };
        owner.Content = new Hook(onAttach: () => Application.Current.Show(child));
        using var run = HostingTests.Start(new ScriptedPlatform(), owner);
        run.Turn();
        Assert.IsNotNull(run.Platform.Windows.Single(w => w.Request.Title == "Child").Request.Owner);
    }

    [TestMethod]
    public void LayerReopenedOnDepartingOwnerDoesNotSurvive()
    {
        var owner = new Button("Test");
        var window = new Window("Test") { Content = owner };
        using var run = HostingTests.Start(new ScriptedPlatform(), window);
        run.Turn();
        var layer = new Layer { Content = new Button("Popup") };
        layer.Open(owner);
        layer.Closed += _ => new Layer { Content = new Button("Another") }.Open(owner);
        window.Content = null;
        run.Turn();
        Assert.IsEmpty(window.Layers);
    }

    [TestMethod]
    public void LayerCloseDoesNotHoverOwner()
    {
        var owner = new Button("Test");
        var window = new Window("Test") { Content = new VStack(owner) };
        using var run = HostingTests.Start(new ScriptedPlatform(), window);
        run.Turn();
        var layer = new Layer { Content = new Button("Popup") };
        layer.Open(owner);
        run.Turn();
        run.Window.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, PointerKind = PointerKind.Pen, Position = new PointF64(480, 320) });
        run.Turn();
        Assert.IsTrue(layer.Content.IsHovered);
        layer.Close();
        run.Turn();
        Assert.IsFalse(owner.IsHovered);
    }

    [TestMethod]
    public void ShutdownDisposesChildrenBeforeTheirOwnerOnUiFailure()
    {
        using var platform = new ScriptedPlatform();
        var windows = new WindowLoop(platform, new ApplicationInfo());
        var owner = new Window("Owner");
        using var loop = new UILoop(windows, () => owner);
        windows.Start();
        loop.Open();
        Application.Current.Show(new Window("Child") { Owner = owner });
        windows.Turn();
        loop.Close();
        windows.End();
        // Wait was already in progress when the UI thread ended.
        windows.Turn();
        CollectionAssert.AreEqual(new[] { "Close Child", "Close Owner" }, platform.Log.TakeLast(2).ToArray());
    }

    [TestMethod]
    public void WatchdogDetectsAnotherMessageInTheSameBatch()
    {
        var time = new ManualTime();
        using var platform = new ScriptedPlatform();
        var windows = new WindowLoop(platform, new ApplicationInfo { TimeProvider = time });
        using var opened = new ManualResetEventSlim();
        using var sent = new ManualResetEventSlim();
        using var handling = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var timeout = TimeSpan.FromSeconds(5);
        using var loop = new UILoop(windows, () =>
        {
            var window = new Window("Test");
            window.Closing += e =>
            {
                handling.Set();
                release.Wait(timeout);
                e.IsCanceled = true;
                return default;
            };
            return window;
        });
        windows.Start();
        var thread = new Thread(() =>
        {
            loop.Open();
            opened.Set();
            sent.Wait(timeout);
            loop.Turn();
            loop.Close();
        });
        thread.Start();
        try
        {
            Assert.IsTrue(opened.Wait(timeout));
            windows.Turn();
            var sink = platform.Windows[0].Sink;
            sink.CloseRequested(CloseReason.User);
            sink.StateChanged(WindowState.Active);
            sent.Set();
            Assert.IsTrue(handling.Wait(timeout));
            time.Advance(TimeSpan.FromSeconds(6));
            windows.Turn();
            CollectionAssert.AreEqual(new[] { false }, platform.Windows[0].Responding);
        }
        finally
        {
            sent.Set();
            release.Set();
            thread.Join(timeout);
            windows.CloseAll();
        }
    }

    [TestMethod]
    public void DetachExceptionDoesNotLeaveAnUnclosablePlatformWindow()
    {
        var window = new Window("Test") { Content = new Hook(onDetach: () => throw new InvalidOperationException("Detach")) };
        using var run = HostingTests.Start(new ScriptedPlatform(), window);
        var failures = new List<Exception>();
        Application.Current.Failed += failures.Add;
        run.Turn();
        run.Window.Sink.CloseRequested(CloseReason.User);
        run.Turn();
        Assert.HasCount(1, failures);
        Assert.IsEmpty(Application.Current.Windows);
        Assert.IsEmpty(run.Platform.Windows);
    }

    [TestMethod]
    public void ClosingFromAttachIsHonored()
    {
        var owner = new Window("Owner");
        using var run = HostingTests.Start(new ScriptedPlatform(), owner);
        var child = new Window("Child") { Owner = owner };
        child.Content = new Hook(onAttach: child.Close);
        Application.Current.Show(child);
        run.Turn();
        Assert.IsNull(child.Application);
    }

    [TestMethod]
    public void ClosingOtherWindowDuringLayerDismissalDoesNotInvalidateFrame()
    {
        var anchor = new Button("Anchor");
        var owner = new Window("Owner") { Content = anchor };
        using var run = HostingTests.Start(new ScriptedPlatform(), owner);
        var other = new Window("Other");
        Application.Current.Show(other);
        var layer = new Layer { Content = new Button("Popup"), Anchor = anchor };
        layer.Closed += _ => other.Close();
        layer.Open(owner);
        run.Turn();
        anchor.IsVisible = false;
        run.Turn();
        Assert.IsNull(other.Application);
    }

    [TestMethod]
    public void ClosingDuringLayerDismissalDoesNotLeaveDetachedFocus()
    {
        var owner = new Button("Owner");
        var window = new Window("Window") { Content = owner };
        using var run = HostingTests.Start(new ScriptedPlatform(), window);
        run.Turn();
        owner.Focus();
        var outer = new Layer { Content = new Button("Outer"), IsModal = true };
        outer.Open(owner);
        var inner = new Layer { Content = new Button("Inner"), IsModal = true };
        inner.Open(outer.Content);
        run.Turn();
        outer.Close();
        run.Turn();
        Assert.AreSame(owner, window.FocusedVisual);
    }

    [TestMethod]
    public void InterdependentWindowsCannotKeepTurnBusyForever()
    {
        var a = new Button("A");
        var b = new Button("B");
        var evaluations = 0;
        // Stop the oscillation ourselves after 64 rounds so the test cannot hang.
        a.Width(() => ++evaluations <= 64 && b.Size.Width < 100 ? 150 : 50);
        b.Width(() => a.Size.Width < 100 ? 50 : 150);
        using var run = HostingTests.Start(new ScriptedPlatform(), new Window("First") { Content = a });
        Application.Current.Show(new Window("Second") { Content = b });
        run.Runner.Turn();
        Assert.IsLessThan(64, evaluations);
    }

    [TestMethod]
    public void RestoreAfterFocusLossExceptionStillFlushesHiddenQueue()
    {
        var focused = new BadFocus();
        var window = new Window("Test") { Content = focused };
        var failures = new List<Exception>();
        using var run = HostingTests.Start(new ScriptedPlatform(), window);
        Application.Current.Failed += failures.Add;
        run.Turn();
        Assert.IsTrue(focused.Focus());
        run.Window.Sink.StateChanged(WindowState.Hidden | WindowState.Active);
        run.Turn();
        run.Window.Resize(100, 200);
        run.Turn();
        run.Window.Sink.StateChanged(WindowState.None);
        run.Turn();
        Assert.HasCount(1, failures);
        Assert.AreEqual(WindowState.None, window.State);
        Assert.AreEqual(new SizeF64(100, 200), run.Window.Frames[^1].Metrics.Size);
    }

    [TestMethod]
    public void DisposingRunnerInvalidatesOutstandingCloseAnswers()
    {
        var owner = new Window("Owner");
        var answer = new TaskCompletionSource();
        var next = new TaskCompletionSource<int>();
        var uiThread = Environment.CurrentManagedThreadId;
        owner.Closing += async _ => await answer.Task;
        owner.Closing += _ => { next.SetResult(Environment.CurrentManagedThreadId); return default; };
        using (var run = HostingTests.Start(new ScriptedPlatform(), owner))
        {
            run.Turn();
            owner.RequestClose();
        }
        answer.SetResult();
        if (next.Task.Wait(TimeSpan.FromMilliseconds(200)))
        {
            Assert.Fail($"After disposal the second handler ran on thread {next.Task.Result}, UI thread was {uiThread}.");
        }
    }

    [TestMethod]
    public void FailedOwnerNeverCreatesOrphan()
    {
        var platform = new ScriptedPlatform
        {
            GetMetrics = request => request.Title == "Bad" ? throw new NotSupportedException() : ScriptedPlatform.CreateMetrics(request.Size)
        };
        using var run = HostingTests.Start(platform, new Window("Other"));
        Application.Current.Failed += _ => { };
        var owner = new Window("Bad");
        Application.Current.Show(owner);
        Application.Current.Show(new Window("Child") { Owner = owner, IsModal = true });
        run.Turn();
        Assert.IsFalse(platform.Log.Contains("Create Child"));
    }

    [TestMethod]
    public void LayerClosingDuringAttachDoesNotRemainInDismissalLoop()
    {
        var window = new Window("Test");
        using var run = HostingTests.Start(new ScriptedPlatform(), window);
        run.Turn();
        Layer? layer = null;
        layer = new Layer { Content = new Hook(onAttach: () => layer!.Close()), IsDismissedOutside = true };
        layer.Open(window);
        Assert.IsFalse(layer.IsOpen);
        // DismissLayers would loop here. Show directly that another Close cannot remove it.
        layer.Close();
        Assert.IsEmpty(window.Layers);
    }

    [TestMethod]
    public void ReleaseOverOwnedPopupIsOutsideCapturedButton()
    {
        var clicks = 0;
        var button = new Button("Owner").Click(() => clicks++);
        var window = new Window("Window") { Content = new VStack(button) };
        using var run = HostingTests.Start(new ScriptedPlatform(), window);
        run.Turn();
        var press = new InputEvent { Kind = InputEventKind.PointerPressed, Button = PointerButton.Left, Position = new PointF64(10, 10) };
        run.Window.Sink.Input(press);
        run.Turn();
        Assert.IsTrue(button.IsPressed);
        var layer = new Layer { Content = new Button("Popup"), IsDismissedOutside = true };
        layer.Open(button);
        run.Turn();
        run.Window.Sink.Input(press with { Kind = InputEventKind.PointerReleased, Position = new PointF64(480, 320) });
        run.Turn();
        Assert.AreEqual(0, clicks);
    }

    [TestMethod]
    public void ANewlyHiddenButtonDoesNotReceiveTheNextQueuedClick()
    {
        var clicks = 0;
        var button = new Button("Hide");
        button.Click(() => { clicks++; button.IsVisible = false; });
        var window = new Window("Window") { Content = button };
        using var run = HostingTests.Start(new ScriptedPlatform(), window);
        run.Turn();
        Click(run.Window.Sink);
        Click(run.Window.Sink);
        run.Turn();
        Assert.AreEqual(1, clicks);
    }

    private sealed class BadFocus : Visual
    {
        protected internal override bool IsFocusable => true;
        protected internal override void OnFocusLost() => throw new InvalidOperationException("Focus");
    }

    private static void Click(IWindowSink sink)
    {
        var press = new InputEvent { Kind = InputEventKind.PointerPressed, Button = PointerButton.Left, Position = new PointF64(10, 10) };
        sink.Input(press);
        sink.Input(press with { Kind = InputEventKind.PointerReleased });
    }

    private sealed class Hook(Action? onAttach = null, Action? onDetach = null) : Visual
    {
        protected override void OnAttached() => onAttach?.Invoke();
        protected override void OnDetached() => onDetach?.Invoke();
    }
}

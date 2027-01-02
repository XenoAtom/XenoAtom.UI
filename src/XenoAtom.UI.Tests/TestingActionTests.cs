// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a test does with the pointer, and how it moves the time.</summary>
[TestClass]
public sealed class TestingActionTests
{
    [TestMethod]
    public void Click_OnWhatIsCovered_SaysByWhat()
    {
        var clicked = 0;
        var cover = new Pad { Id = "cover", Width = 200, Height = 200 };
        using var app = TestApplication.Show(new ZStack(new Button("Go") { Width = 100, Height = 40 }.Click(() => clicked++), cover));
        var button = app.Find(Role.Button, "Go");
        foreach (var action in new Action[] { button.Click, button.Hover, button.DoubleClick, button.RightClick, () => button.Wheel(0, 1) })
        {
            Assert.Contains("Pad #cover", Assert.ThrowsExactly<TestFailedException>(action).Message.Split(" covers ")[0]);
        }

        Assert.AreEqual(0, cover.Log.Count(static line => line.StartsWith("Pressed", StringComparison.Ordinal)), "It failed before a button went down.");
        button.Press();
        Assert.AreEqual(1, clicked, "A screen reader does not care.");
        cover.IsVisible = false;
        app.Turn();
        button.Click();
        Assert.AreEqual(2, clicked);
    }

    [TestMethod]
    public void Click_BehindADialog_SaysWhatIsInTheWay()
    {
        var (behind, inDialog) = (0, 0);
        var button = new Button("Behind").Click(() => behind++);
        using var app = TestApplication.Show(button);
        var layer = new Layer { Content = new Button("Yes").Click(() => inDialog++), IsModal = true };
        layer.Open(button);

        // Without a turn: the pointer goes to what a person sees, and that is laid out.
        app.Find(Role.Button, "Yes").Click();
        Assert.AreEqual(1, inDialog);
        Assert.StartsWith("Dialog", Assert.ThrowsExactly<TestFailedException>(app.Find<Button>(candidate => ReferenceEquals(candidate, button)).Click).Message.Split(" covers ")[0]);
        Assert.AreEqual(0, behind);
    }

    [TestMethod]
    public void Click_OutsideOfTheWindow_Fails()
    {
        using var app = TestApplication.Show(new Button("Go") { Margin = new InsetsF64(0, 300, 0, 0), Height = 40 });
        app.Find(Role.Button).Click();
        app.Resize(new SizeF64(200, 200));
        Assert.Contains("is not in its window", Assert.ThrowsExactly<TestFailedException>(app.Find(Role.Button).Click).Message);
    }

    [TestMethod]
    public void Click_OnTheTextInAButton_IsForTheButton()
    {
        var clicked = 0;
        using var app = TestApplication.Show(new Button("Go").Click(() => clicked++));
        app.Find<TextBlock>().Click();
        Assert.AreEqual(1, clicked);
    }

    [TestMethod]
    public void Click_OnADisabledButton_DoesNothing()
    {
        var clicked = 0;
        using var app = TestApplication.Show(new Button("Go") { IsEnabled = false }.Click(() => clicked++));
        app.Find(Role.Button).Click();
        Assert.AreEqual(0, clicked);
    }

    [TestMethod]
    public void Click_FollowsWhatMovesUnderThePointer()
    {
        var clicked = 0;
        var button = new Button("Go") { Height = 40 }.Click(() => clicked++);
        using var app = TestApplication.Show(new VStack(button));
        _ = new HoverWatch(button, app);
        app.Find(Role.Button).Click();
        Assert.AreEqual(1, clicked);
        Assert.AreEqual(30, button.Margin.Top);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AWindowThatClosesWhileAButtonIsDown_EndsTheClick(bool isLast)
    {
        using var app = new TestApplication(static () => new Window("Main"));
        var pad = new Pad { Name = "Pad" };
        var second = new Window("Second") { Content = pad };
        pad.Pressed = second.Close;
        app.Application.Show(second);
        var node = app.FindWindow("Second").Find(Role.Group, "Pad");
        if (isLast)
        {
            app.Window.Close();
        }

        node.DoubleClick();
        Assert.AreEqual("Moved Pressed Left", string.Join(' ', pad.Take()));
        Assert.AreEqual(!isLast, app.IsRunning);
    }

    [TestMethod]
    public void Pointer_SendsWhatAPersonDoes()
    {
        var pad = new Pad { Width = 100, Height = 100, Name = "Pad" };
        using var app = TestApplication.Show(new VStack(pad, new Button("Go")));
        var node = app.Find(Role.Group, "Pad");
        node.DoubleClick();
        Assert.AreEqual("Moved Pressed Left Released Left Pressed Left Released Left", string.Join(' ', pad.Take()));
        node.RightClick();
        Assert.AreEqual("Moved Pressed Right Released Right", string.Join(' ', pad.Take()));
        node.DragTo(new PointF64(90, 90));
        Assert.AreEqual("Moved Pressed Left Moved Moved Moved Moved Released Left", string.Join(' ', pad.Take()));
        Assert.AreEqual(new PointF64(90, 90), pad.Last);
        var go = app.Find(Role.Button);
        node.DragTo(go);
        Assert.AreEqual(go.Bounds.Center, pad.Last);
    }

    [TestMethod]
    public void AnAppThatIsNeverQuiet_Fails()
    {
        using var app = TestApplication.Show("Text");
        void Post() => app.Application.Dispatcher.Post(Post);
        Post();
        var message = Assert.ThrowsExactly<TestFailedException>(app.Turn).Message;
        Assert.Contains("is not quiet", message);
        Assert.Contains("No value has changed", message);
    }

    [TestMethod]
    public void AnAppThatIsNeverQuiet_FailsWithWhatChanges()
    {
        var count = new State<int>(0);
        using var app = TestApplication.Show(new TextBlock(() => $"{count.Value} sheep"));
        void Post() => app.Application.Dispatcher.Post(() =>
        {
            count.Value++;
            Post();
        });
        Post();
        Assert.Contains("sheep", Assert.ThrowsExactly<TestFailedException>(app.Turn).Message);
    }

    [TestMethod]
    public void AnAppThatIsNeverQuiet_DoesNotNameAnOlderChange()
    {
        var label = new TextBlock("Before");
        using var app = TestApplication.Show(label);
        using var listener = app.Inspector.Changes.Listen();
        app.Run(() => label.Text = "Long ago");
        void Post() => app.Application.Dispatcher.Post(Post);
        Post();
        Assert.Contains("No value has changed", Assert.ThrowsExactly<TestFailedException>(app.Turn).Message);
    }

    [TestMethod]
    public void Advance_RunsTimersInTheirOrder()
    {
        using var app = TestApplication.Show("Text");
        var clock = app.Application.TimeProvider;
        var start = clock.GetTimestamp();
        var log = new List<string>();
        using var late = Add("late", 30, Timeout.Infinite);
        using var periodic = Add("periodic", 10, 10);
        using var first = Add("first", 10, Timeout.Infinite);
        using var never = Add("never", Timeout.Infinite, 1);
        app.Turn();
        Assert.IsEmpty(log);
        app.Advance(TimeSpan.FromMilliseconds(30));
        Assert.AreEqual("periodic 10, first 10, periodic 20, late 30, periodic 30", string.Join(", ", log));
        periodic.Dispose();
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.HasCount(5, log);
        Assert.AreEqual(TimeSpan.FromMilliseconds(1030), clock.GetElapsedTime(start));
        using var now = Add("now", 0, 0);
        Assert.HasCount(5, log);
        app.Turn();
        Assert.AreEqual("now 1030", log[5]);
        app.Turn();
        Assert.HasCount(6, log, "A period of zero is none, as for all timers of .NET.");
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => app.Advance(TimeSpan.FromTicks(-1)));

        ITimer Add(string name, int due, int period) => clock.CreateTimer(
            _ => log.Add(FormattableString.Invariant($"{name} {clock.GetElapsedTime(start).TotalMilliseconds}")),
            null,
            TimeSpan.FromMilliseconds(due),
            TimeSpan.FromMilliseconds(period));
    }

    [TestMethod]
    public void Advance_LetsAMethodOfTheAppGoOn()
    {
        var text = new State<string>("");
        Button button = null!;
        using var app = new TestApplication(() => new Window("Test")
        {
            Content = new VStack(new TextBlock(() => text.Value), button = new Button("Save").Click(() => _ = SaveAsync())),
        });
        app.Find(Role.Button, "Save").Click();
        app.ExpectTree("""
            Window "Test"
              Text "Saving…"
              …
            """);
        app.Advance(TimeSpan.FromMilliseconds(1999));
        Assert.AreEqual("Saving…", app.Find(Role.Text).Name);
        app.Advance(TimeSpan.FromMilliseconds(1));
        Assert.AreEqual("Saved", app.Find(Role.Text).Name);

        async Task SaveAsync()
        {
            text.Value = "Saving…";
            await Task.Delay(TimeSpan.FromSeconds(2), button.Window!.Application!.TimeProvider);
            text.Value = "Saved";
        }
    }

    [TestMethod]
    public void AFakeService_NeedsNoWaiting()
    {
        var answer = new TaskCompletionSource<string>();
        var text = new State<string>("Loading…");
        using var app = TestApplication.Show(new TextBlock(() => text.Value));
        app.Run(() => _ = LoadAsync());
        Assert.AreEqual("Loading…", app.Find(Role.Text).Name);
        answer.SetResult("melody");
        app.Turn();
        Assert.AreEqual("melody", app.Find(Role.Text).Name);

        async Task LoadAsync() => text.Value = await answer.Task;
    }

    [TestMethod]
    public void WaitUntil_WaitsForAnotherThread()
    {
        var count = new State<int>(0);
        using var app = TestApplication.Show(new TextBlock(() => $"{count.Value}"));
        var dispatcher = app.Application.Dispatcher;
        var thread = new Thread(() =>
        {
            for (var i = 0; i < 3; i++)
            {
                Thread.Sleep(10);
                dispatcher.Post(() => count.Value++);
            }
        });
        thread.Start();
        app.WaitUntil(() => app.Exists(Role.Text, "3"));
        thread.Join();

        var message = Assert.ThrowsExactly<TestFailedException>(() => app.WaitUntil(() => app.Exists(Role.Dialog), TimeSpan.FromMilliseconds(20))).Message;
        Assert.Contains("app.Exists(Role.Dialog)", message);
        Assert.Contains("Text \"3\"", message);
    }

    [TestMethod]
    [DoNotParallelize]
    public void WaitUntil_GivesItsThreadToTheWorkThatItWaitsFor()
    {
        if (Environment.ProcessorCount < 4)
        {
            Assert.Inconclusive("With so few processors, the pool begins another thread only after a while in any case.");
        }

        // More tests than the pool has threads, and each waits for work that needs another one. Without help, the pool begins one after half a second. Something else can use the computer too.
        var times = new List<double>();
        do
        {
            ThreadPool.GetMinThreads(out var least, out _);
            var count = Math.Max(least, ThreadPool.ThreadCount) + 1;
            using var barrier = new Barrier(count);
            var tests = Enumerable.Range(0, count).Select(i => Task.Run(() =>
            {
                var isDone = new State<bool>(false);
                using var app = TestApplication.Show(new TextBlock(() => isDone.Value ? "Done" : "Works"));
                var dispatcher = app.Application.Dispatcher;
                barrier.SignalAndWait();
                var start = Stopwatch.GetTimestamp();
                _ = Task.Run(() => dispatcher.Post(() => isDone.Value = true));
                app.WaitUntil(() => app.Exists(Role.Text, "Done"));
                return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            })).ToArray();

            // To wait for a task here would help the pool too.
            while (!tests.All(static test => test.IsCompleted))
            {
                Thread.Sleep(5);
            }

            times.Add(tests.Max(static test => test.Result));
        }
        while (times[^1] > 250 && times.Count < 5);

        Assert.IsLessThan(250, times[^1], $"The tests waited {string.Join(", ", times.Select(static time => $"{time:0}"))} ms. The pool has {ThreadPool.ThreadCount} threads, and {ThreadPool.PendingWorkItemCount} items wait for one.");
    }

    [TestMethod]
    public void ATest_HasNoContextOfTheApp()
    {
        var before = SynchronizationContext.Current;
        SynchronizationContext? inside = null;
        using var app = TestApplication.Show(new Button("Go").Click(() => inside = SynchronizationContext.Current));
        Assert.AreSame(before, SynchronizationContext.Current);
        app.Find(Role.Button).Press();
        Assert.IsNotNull(inside);
        Assert.AreSame(before, SynchronizationContext.Current);

        Exception? exception = null;
        var other = new Thread(() => exception = Assert.ThrowsExactly<InvalidOperationException>(app.Turn));
        other.Start();
        other.Join();
        Assert.Contains("WaitUntil", exception!.Message);
    }

    /// <summary>Moves a button down when the pointer comes over it.</summary>
    private sealed class HoverWatch
    {
        public HoverWatch(Button button, TestApplication app) => app.Inspector.TurnEnded += () =>
        {
            if (button.IsHovered && button.Margin.Top == 0)
            {
                button.Margin = new InsetsF64(0, 30, 0, 0);
            }
        };
    }

    [TestMethod]
    public void AKeyThatMovesTheKeyboard_LeavesItsCharacterOut()
    {
        // A field for one digit goes to the button after it.
        var button = new Button("Next");
        var field = new TextBox { Name = "Digit" };
        field.OnPreviewKeyDown((_, ref _) => button.Focus());
        using var app = TestApplication.Show(new VStack(field, button));
        field.Focus();
        app.Type("a");
        Assert.AreSame(button, app.Window.FocusedVisual);
        Assert.AreEqual("", field.Text);
        Assert.Contains("Nobody can write now", Assert.ThrowsExactly<TestFailedException>(() => app.Type("b")).Message);
    }

    [TestMethod]
    public void AKeyThatClosesTheWindow_EndsTheText()
    {
        var field = new TextBox { Name = "Digit" };
        field.OnPreviewKeyDown(static (sender, ref _) => sender.Window!.Close());
        using var app = TestApplication.Show(field);
        field.Focus();
        app.Type("a");
        Assert.IsFalse(app.IsRunning);
    }

    /// <summary>Takes the pointer and writes down what it did.</summary>
    private sealed class Pad : Visual
    {
        public List<string> Log { get; } = [];

        public PointF64 Last { get; private set; }

        public Action? Pressed { get; set; }

        protected internal override bool IsPointerTarget => true;

        public List<string> Take()
        {
            var log = Log.ToList();
            Log.Clear();
            return log;
        }

        protected internal override void OnPointerPressed(ref PointerEvent e)
        {
            CapturePointer();
            Add(e, $"Pressed {e.Button}");
            Pressed?.Invoke();
        }

        protected internal override void OnPointerMoved(ref PointerEvent e) => Add(e, "Moved");

        protected internal override void OnPointerReleased(ref PointerEvent e) => Add(e, $"Released {e.Button}");

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(100, 100));

        private void Add(in PointerEvent e, string text)
        {
            Log.Add(text);
            Last = e.PositionInWindow;
        }
    }
}

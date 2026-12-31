// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What two reviews have found: a test must never say that a wrong app is right.</summary>
[TestClass]
public sealed partial class TestingFalseSuccessTests
{
    private static object? s_kept;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Click_WhereTheControlIsCutOff_Fails(bool hasPadBehind)
    {
        var clicked = 0;
        Visual content = new VStack(new Button("Go") { MinWidth = 100, Height = 40 }.Click(() => clicked++)) { Width = 30, Height = 40, ClipToBounds = true };
        using var app = TestApplication.Show(hasPadBehind ? new Pad { Content = content } : content);
        AssertFails("cut off", app.Find(Role.Button).Click);
        AssertFails("cut off", app.Find(Role.Button).Hover);
        Assert.AreEqual(0, clicked);
    }

    [TestMethod]
    public void Click_WhileAnotherControlHoldsThePointer_Fails()
    {
        var clicked = 0;
        using var app = TestApplication.Show(new VStack(new Button("First"), new Button("Second").Click(() => clicked++)));
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = app.Find(Role.Button, "First").Bounds.Center, Button = PointerButton.Left });
        AssertFails("Nothing takes the pointer", app.Find(Role.Button, "Second").Click);
        Assert.AreEqual(0, clicked);
    }

    [TestMethod]
    public void Click_BehindAModalWindow_Fails()
    {
        var clicked = 0;
        using var app = TestApplication.Show(new Button("Go").Click(() => clicked++));
        app.Application.Show(new Window("Modal") { Owner = app.Window, IsModal = true });
        AssertFails("Nothing takes the pointer", app.FindWindow("Test").Find(Role.Button).Click);
        Assert.AreEqual(0, clicked);
    }

    [TestMethod]
    public void Click_ThroughATextInALayer_IsNoClickOnTheText()
    {
        var clicked = 0;
        var owner = new Button("Owner") { Width = 960, Height = 640 }.Click(() => clicked++);
        using var app = TestApplication.Show(owner);
        new Layer { Content = new TextBlock("Tip") { Id = "tip" } }.Open(owner);
        AssertFails("covers", app.Find("tip").Click);
        Assert.AreEqual(0, clicked);
    }

    [TestMethod]
    [DataRow(WindowState.Hidden)]
    [DataRow(WindowState.Covered)]
    public void Click_InAWindowThatNobodySees_Fails(WindowState state)
    {
        var clicked = 0;
        using var app = TestApplication.Show(new Button("Go").Click(() => clicked++));
        app.ChangeState(state);
        AssertFails($"{state}", app.Find(Role.Button).Click);
        Assert.AreEqual(0, clicked);
        app.ChangeState(WindowState.None);
        app.Find(Role.Button).Click();
        Assert.AreEqual(1, clicked);
    }

    [TestMethod]
    [DataRow(2, true)]
    [DataRow(int.MaxValue, false)]
    public void Click_FollowsAControlUntilItRests(int moves, bool canClick)
    {
        var button = new Pad { Width = 40, Height = 20, HorizontalAlignment = HorizontalAlignment.Start, VerticalAlignment = VerticalAlignment.Top, Name = "Pad" };
        button.Moved = () =>
        {
            if (moves-- > 0)
            {
                button.Margin = new InsetsF64(0, (button.Margin.Top + 60) % 480, 0, 0);
            }
        };
        using var app = TestApplication.Show(button);
        var node = app.Find(Role.Group, "Pad");
        if (canClick)
        {
            node.Click();
            Assert.AreEqual(1, button.Presses);
        }
        else
        {
            AssertFails("does not rest", node.Click);
            Assert.AreEqual(0, button.Presses);
        }
    }

    [TestMethod]
    public void DragTo_GoesToWhereTheTargetIsNow()
    {
        var pad = new Pad { Width = 40, Height = 40, Name = "Pad" };
        var target = new Button("Target");
        using var app = TestApplication.Show(new VStack(pad, target));
        var node = app.Find(Role.Button);
        target.Margin = new InsetsF64(0, 100, 0, 0);
        app.Find(Role.Group, "Pad").DragTo(node);
        Assert.AreEqual(node.Bounds.Center, pad.Last);
    }

    [TestMethod]
    public void AWindowInThePlaceOfAnother_IsNotTakenForIt()
    {
        using var app = new TestApplication(static () => new Window("Main"));
        var old = new Window("Old") { Width = 300, Height = 200 };
        app.Application.Show(old);
        app.Application.Show(new Window("Keep") { Width = 400, Height = 250 });
        app.Turn();
        old.Close();
        app.Application.Show(new Window("New") { Width = 500, Height = 300 });
        app.FindWindow("New").Resize(new SizeF64(600, 350));
        Assert.AreEqual(new SizeF64(400, 250), app.FindWindow("Keep").Size);
        Assert.AreEqual(new SizeF64(600, 350), app.FindWindow("New").Size);
        Assert.AreEqual(new Size32(600, 350), app.FindWindow("New").Capture().Size);
    }

    [TestMethod]
    public void Turn_EndsWithTheFrame_AlsoWhenTheEndOfATurnChangesAValue()
    {
        var text = new TextBlock("Old") { Width = 100, Height = 30 };
        using var app = TestApplication.Show(text);
        var before = app.Capture();
        app.Inspector.TurnEnded += () => text.Text = "New";
        app.Application.Dispatcher.Post(static () => { });
        app.Turn();
        Assert.AreEqual("New", app.Find(Role.Text).Name);
        Assert.IsFalse(BitmapComparison.Compare(before, app.Capture()).IsEqual);
    }

    [TestMethod]
    public void CountWork_CountsLayoutWithoutANewPicture()
    {
        var state = new State<int>(0);
        var measured = 0;
        using var app = TestApplication.Show(new Watcher(() =>
        {
            _ = state.Value;
            measured++;
        }));
        measured = 0;
        var work = app.CountWork(() => state.Value++);
        Assert.AreEqual(1, measured);
        Assert.AreEqual((1, 0, 0), (work.Measured, work.Scenes, work.Frames));
    }

    [TestMethod]
    public void CountWork_OfAWindowThatOpensAgain()
    {
        using var app = TestApplication.Show("Main");
        using var listener = app.Inspector.Frames.Listen();
        var second = new Window("Second") { Content = "Text" };
        app.Application.Show(second);
        var window = app.FindWindow("Second");
        window.Resize(new SizeF64(100, 100));
        window.Resize(new SizeF64(200, 100));
        var work = app.CountWork(() =>
        {
            second.Close();
            app.Application.Show(second);
        });
        Assert.AreEqual((1, 1), (work.Scenes, work.Frames), $"{work}");
    }

    [TestMethod]
    public void Allocations_CountsEachByteOnce()
    {
        var value = new State<int>(0);
        using var app = TestApplication.Show(new TextBlock(() =>
        {
            s_kept = new byte[1000 + value.Value % 2];
            return "Text";
        }));
        AssertIsAboutThousand(app.Allocations(() => value.Value++));
        AssertIsAboutThousand(app.Allocations(() => app.Run(() =>
        {
            value.Value++;
            app.Turn();
        })));
        AssertIsAboutThousand(app.Allocations(() =>
        {
            try
            {
                app.Run(static () =>
                {
                    s_kept = new byte[1000];
                    throw new InvalidOperationException();
                });
            }
            catch (InvalidOperationException)
            {
            }
        }));

        // An exception has some bytes too.
        static void AssertIsAboutThousand(long bytes) => Assert.IsTrue(bytes is >= 1000 and < 2000, $"{bytes} bytes");
    }

    [TestMethod]
    public void Allocations_RefusesWhatItCannotCount()
    {
        using var app = TestApplication.Show(new Button("Go").Click(static () => s_kept = new byte[1000]));
        var button = app.Find(Role.Button);
        Assert.Contains("Run", Assert.ThrowsExactly<InvalidOperationException>(() => app.Allocations(button.Press)).Message);
        button.Press();
    }

    [TestMethod]
    public void AMask_IsNotLargerThanItSays()
    {
        var probe = new Probe(1, 1) { Margin = new InsetsF64(3, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Start, VerticalAlignment = VerticalAlignment.Top };
        using var app = new TestApplication(() => new Window("Test") { Width = 60, Height = 60, Content = probe }, 1.5);

        // The first pixel is from 3.5 to 4.17, and the mask starts with the second one.
        var third = 1 / 1.5;
        var options = new CaptureOptions { Region = RectF64.FromSize(2 * third, 0, 10, 10), Masks = [RectF64.FromSize(5 * third, 0, 5, 10), RectF64.FromSize(0.3, 0.3, 0, 0)] };
        var (open, masked) = (app.Capture(options with { Masks = [] }), app.Capture(options));
        Assert.AreEqual(3, BitmapComparison.Compare(open, masked).Bounds.Left);
        Assert.ThrowsExactly<ArgumentException>(() => app.Capture(new CaptureOptions { Masks = [new RectF64(0, 0, double.NaN, 1)] }));
    }

    [TestMethod]
    public void Timers_RunAsThoseOfTheSystem()
    {
        using var app = TestApplication.Show("Text");
        var clock = app.Application.TimeProvider;
        var value = new AsyncLocal<int> { Value = 1 };
        var log = new List<string>();
        ITimer? first = null, second = null, last = null;
        app.Run(() =>
        {
            first = Add(() => log.Add($"{SynchronizationContext.Current is null} {value.Value}"), 10);
            second = Add(() =>
            {
                log.Add($"{app.FrameCount}");
                value.Value = 3;
                app.Window.Content = "Other";
            }, 10);
            last = Add(() => log.Add($"{app.FrameCount}"), 10);
        });
        value.Value = 2;
        app.Advance(TimeSpan.FromMilliseconds(10));
        Assert.AreEqual("True 1, 1, 1", string.Join(", ", log), "Timers of the same moment run before the frame.");
        Assert.AreEqual(2, value.Value);
        using var far = Add(() => log.Add("far"), 0);
        far.Change(TimeSpan.MaxValue, Timeout.InfiniteTimeSpan);
        app.Turn();
        Assert.HasCount(3, log);

        // After the end nothing runs any more.
        using var late = Add(() => log.Add("late"), 5);
        app.Window.Close();
        app.Turn();
        app.Advance(TimeSpan.FromSeconds(1));
        app.Turn();
        Assert.HasCount(3, log);
        GC.KeepAlive((first, second, last));

        ITimer Add(Action action, int due) => clock.CreateTimer(_ => action(), null, TimeSpan.FromMilliseconds(due), Timeout.InfiniteTimeSpan);
    }

    [TestMethod]
    public void AnAdvanceInATimer_DoesNotTurnTheClockBack()
    {
        using var app = TestApplication.Show("Text");
        var clock = app.Application.TimeProvider;
        using var timer = clock.CreateTimer(_ => app.Advance(TimeSpan.FromSeconds(5)), null, TimeSpan.FromSeconds(1), Timeout.InfiniteTimeSpan);
        app.Advance(TimeSpan.FromSeconds(2));
        Assert.AreEqual(TimeSpan.FromSeconds(6), ApplicationInfo.GetTime(clock));
    }

    [TestMethod]
    public void Dispose_OnAnotherThread_LeavesTheAppAsItIs()
    {
        var app = TestApplication.Show("Text");
        Exception? failure = null;
        var other = new Thread(() => failure = Assert.ThrowsExactly<InvalidOperationException>(app.Dispose));
        other.Start();
        other.Join();
        Assert.Contains("await", failure!.Message);
        Assert.AreEqual("Text", app.Find(Role.Text).Name);
        app.Dispose();
        using var next = TestApplication.Show("Next");
    }

    [TestMethod]
    public void ThePointer_IsInOneWindow()
    {
        using var app = TestApplication.Show(new Button("First"));
        app.Application.Show(new Window("Second") { Content = new Button("Second") });
        var (first, second) = (app.FindWindow("Test").Find<Button>(), app.FindWindow("Second").Find<Button>());
        first.Hover();
        Assert.IsTrue(first.Visual.IsHovered);
        second.Hover();
        Assert.IsTrue(second.Visual.IsHovered);
        Assert.IsFalse(first.Visual.IsHovered);
        app.FindWindow("Second").RequestClose();
        first.Hover();
        Assert.IsTrue(first.Visual.IsHovered);
    }

    [TestMethod]
    public void OneWindowIsActive()
    {
        using var app = TestApplication.Show("Main");
        app.Application.Show(new Window("Second"));
        var (main, second) = (app.FindWindow("Test"), app.FindWindow("Second"));
        main.ChangeState(WindowState.Active);
        second.ChangeState(WindowState.Active);
        Assert.IsTrue(second.IsActive);
        Assert.IsFalse(main.IsActive);
    }

    [TestMethod]
    public void AKeyThatClosesTheActiveWindow_IsNoFailure()
    {
        using var app = TestApplication.Show("Main");
        app.Application.Show(new Window("Second"));
        var third = new Window("Third");
        third.Content = new Button("Close") { Name = "Close" };
        ((Button)third.Content).Clicked += (_, _) => third.Close();
        app.Application.Show(third);
        app.FindWindow("Third").Activate();
        app.FindWindow("Third").Find(Role.Button).Focus();
        app.PressKey(Key.Enter);
        app.FindWindow("Second").RequestClose();
        Assert.HasCount(1, app.Application.Windows);
    }

    [TestMethod]
    public void Capture_IsTheFrame_AndNotTheNewSize()
    {
        using var app = TestApplication.Show("Main");
        app.ChangeState(WindowState.Hidden);
        app.Resize(new SizeF64(100, 50));
        Assert.AreEqual(new Size32(960, 640), app.Capture().Size);
        app.ChangeState(WindowState.None);
        Assert.AreEqual(new Size32(100, 50), app.Capture().Size);
        app.Resize(new SizeF64(.2, .2));
        Assert.AreEqual(new Size32(1, 1), app.Capture().Size);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => app.Resize(new SizeF64(-1, 10)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => app.Resize(new SizeF64(10, double.NaN)));
    }

    [TestMethod]
    public void AHiddenOrDisabledPanel_HidesAndDisablesWhatIsInIt()
    {
        var panel = new VStack(new Button("Go")) { Id = "panel", IsEnabled = false };
        using var app = TestApplication.Show(panel);
        Assert.IsFalse(app.Find("panel").IsEnabled);
        panel.IsVisible = false;
        app.Turn();
        Assert.IsFalse(app.Exists(Role.Button));
        Assert.IsFalse(app.Find("panel").Exists(Role.Button));
        AssertFails("hidden", () => app.Find("panel").GetTree());
    }

    private static void AssertFails(string text, Action action) => Assert.Contains(text, Assert.ThrowsExactly<TestFailedException>(action).Message);

    /// <summary>Takes the pointer.</summary>
    private sealed class Pad : Visual
    {
        public Visual? Content
        {
            init => AddChild(value!);
        }

        public Action? Moved { get; set; }

        public int Presses { get; private set; }

        public PointF64 Last { get; private set; }

        protected internal override bool IsPointerTarget => true;

        protected internal override void OnPointerPressed(ref PointerEvent e)
        {
            CapturePointer();
            Presses++;
        }

        protected internal override void OnPointerMoved(ref PointerEvent e) => Moved?.Invoke();

        protected internal override void OnPointerReleased(ref PointerEvent e) => Last = e.PositionInWindow;
    }

    /// <summary>Reads something each time it is measured.</summary>
    private sealed class Watcher(Action measured) : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context)
        {
            measured();
            return new SizeHints(new SizeF64(10, 10));
        }
    }
}

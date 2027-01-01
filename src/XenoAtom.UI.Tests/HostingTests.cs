// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Tests;

/// <summary>What the framework and a window system tell each other about windows.</summary>
[TestClass]
public sealed class HostingTests
{
    [TestMethod]
    public void Features_AreKnownBeforeTheFirstWindow()
    {
        var platform = new ScriptedPlatform
        {
            Features = PlatformFeatures.Popups,
            Identity = new AppIdentity("com.example.test") { SettingsFolder = "settings" },
            Started = static sink => sink.SettingsChanged(new SystemSettings { IsDark = true }),
        };
        Application? application = null;
        bool? isDark = null;
        using var runner = new ApplicationRunner(platform, new ApplicationInfo { Name = "Test" }, () =>
        {
            application = Application.Current;
            isDark = application.SystemSettings.IsDark;
            return new Window("Test");
        });
        Assert.AreEqual(PlatformFeatures.Popups, application!.Features);
        Assert.AreEqual("com.example.test", application.Info.AppId);
        Assert.AreEqual("settings", application.Identity?.SettingsFolder);
        Assert.IsTrue(isDark);
    }

    [TestMethod]
    public void AnotherAppId_IsAnErrorAtTheStart()
    {
        var platform = new ScriptedPlatform { Identity = new AppIdentity("com.example.test") };
        var isCreated = false;
        Assert.ThrowsExactly<InvalidOperationException>(() => new ApplicationRunner(platform, new ApplicationInfo { AppId = "com.example.other" }, () =>
        {
            isCreated = true;
            return new Window("Test");
        }));
        Assert.IsFalse(isCreated);
        Assert.IsTrue(platform.IsDisposed);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("..")]
    [DataRow("a/b")]
    [DataRow("a b")]
    [DataRow("ä")]
    public void AppId_CanNameAFolder(string id) => Assert.ThrowsExactly<ArgumentException>(() => new ApplicationInfo { AppId = id });

    [TestMethod]
    public void SecondWindow_NeedsTheFeature_ToBeOneOfTheSystem()
    {
        using var test = Start(new ScriptedPlatform { Features = PlatformFeatures.None }, new Window("First"));

        // The first window is not created yet, and counts.
        var second = new Window("Second");
        Application.Current.Show(second);
        test.Turn();
        Assert.IsTrue(second.IsInner);
        Assert.HasCount(1, test.Platform.Windows);
    }

    /// <summary>A program that clicks waits for the frame: until then, the pointer is over what was there before.</summary>
    [TestMethod]
    [DataRow("shown")]
    [DataRow("hidden")]
    [DataRow("closed")]
    public void AFrameThatHasToWait_IsWaitedFor(string end)
    {
        var text = new State<string>("One");
        var window = new Window("Test") { Content = new TextBlock(() => text.Value) };
        using var test = Start(new ScriptedPlatform(), window);
        Application.Current.Show(new Window("Second"));
        test.Turn();
        Assert.IsTrue(Wait().IsCompleted, "It shows all already.");

        test.Window.CanPresent = false;
        text.Value = "Two";
        test.Turn();
        var isShown = Wait();
        Assert.IsFalse(isShown.IsCompleted);
        switch (end)
        {
            case "shown":
                test.Window.CanPresent = true;
                test.Window.TellFrame(16);
                break;
            case "hidden":
                test.Window.Sink.StateChanged(WindowState.Hidden);
                break;
            default:
                window.Close();
                break;
        }

        test.Turn();
        Assert.IsTrue(isShown.IsCompleted);
        Assert.IsTrue(Wait().IsCompleted);

        Task Wait()
        {
            var task = Application.Current.WaitForFrameAsync(window);
            test.Turn();
            return task;
        }
    }

    [TestMethod]
    public void WindowWithoutAScreen_IsLaidOutWhenItGetsOne()
    {
        var measured = 0;
        var platform = new ScriptedPlatform { GetMetrics = static _ => null };
        var text = new State<string>("a");
        using var test = Start(platform, new Window("Test") { Content = new TextBlock(() => $"{text.Value}{++measured}") });
        test.Turn();
        text.Value = "b";
        test.Turn();
        Assert.AreEqual(0, measured);
        Assert.IsEmpty(test.Window.Frames);
        test.Window.Resize(200, 100);
        test.Turn();
        Assert.AreEqual(1, measured);
        Assert.HasCount(1, test.Window.Frames);
        Assert.AreEqual(new SizeF64(200, 100), test.Window.Frames[0].Metrics.Size);
    }

    [TestMethod]
    public void HiddenWindow_IsLaidOutOnceWhenItIsSeenAgain()
    {
        var measured = 0;
        var text = new State<string>("a");
        var window = new Window("Test") { Content = new TextBlock(() => $"{text.Value}{++measured}") };
        using var test = Start(new ScriptedPlatform(), window);
        test.Turn();
        var (before, frames) = (measured, test.Window.Frames.Count);
        test.Window.Sink.StateChanged(WindowState.Hidden);
        for (var i = 0; i < 10; i++)
        {
            text.Value += "b";
            window.Title = $"{i}";
            test.Window.Resize(200 + i, 100);
            test.Turn();
        }

        Assert.AreEqual(WindowState.Hidden, window.State);
        Assert.AreEqual(before, measured);
        Assert.HasCount(frames, test.Window.Frames);
        Assert.AreEqual("9", test.Window.Request.Title, "The task bar shows it.");
        test.Window.Sink.StateChanged(WindowState.None);
        test.Turn();
        Assert.HasCount(frames + 2, test.Window.Frames, "What is there is shown at once, and then the new layout.");

        // Once for the text and once for the size, and not for each change.
        Assert.IsInRange(before + 1, before + 2, measured);
        Assert.AreEqual(new SizeF64(209, 100), test.Window.Frames[^1].Metrics.Size);
        Assert.AreEqual(new SizeF64(209, 100), window.Size);
    }

    [TestMethod]
    public void WindowThatTheApplicationMinimizes_IsHiddenWhenTheSystemSaysSo()
    {
        var measured = 0;
        var text = new State<string>("a");
        var window = new Window("Test") { Content = new TextBlock(() => $"{text.Value}{++measured}") };
        using var test = Start(new ScriptedPlatform(), window);
        test.Turn();

        // A system can refuse it without a word. Then somebody still sees the window.
        window.State = WindowState.Hidden;
        var before = measured;
        text.Value = "b";
        test.Turn();
        Assert.IsGreaterThan(before, measured);
        test.Window.Sink.StateChanged(WindowState.Hidden);
        test.Turn();
        before = measured;
        text.Value = "c";
        test.Turn();
        Assert.AreEqual(before, measured);

        // The state is known to be another one before the system answers.
        window.State = WindowState.None;
        test.Window.Sink.StateChanged(WindowState.None);
        test.Turn();
        Assert.IsGreaterThan(before, measured);
    }

    [TestMethod]
    public void CoveredWindow_IsLaidOut()
    {
        var measured = 0;
        var text = new State<string>("a");
        using var test = Start(new ScriptedPlatform(), new Window("Test") { Content = new TextBlock(() => $"{text.Value}{++measured}") });
        test.Turn();
        test.Window.Sink.StateChanged(WindowState.Covered);
        var before = measured;
        text.Value = "b";
        test.Turn();
        Assert.IsGreaterThan(before, measured);
    }

    [TestMethod]
    public void HiddenWindow_DoesNotHoldUpAnotherOne()
    {
        var text = new State<string>("a");
        using var test = Start(new ScriptedPlatform(), new Window("First") { Content = new TextBlock(() => text.Value) });
        Application.Current.Show(new Window("Second") { Content = new TextBlock(() => text.Value) });
        test.Turn();
        test.Window.Sink.StateChanged(WindowState.Hidden);
        test.Turn();
        var (first, second) = (test.Platform.Windows[0].Frames.Count, test.Platform.Windows[1].Frames.Count);
        text.Value = "b";
        test.Turn();
        Assert.HasCount(first, test.Platform.Windows[0].Frames);
        Assert.HasCount(second + 1, test.Platform.Windows[1].Frames);
    }

    [TestMethod]
    public void ErrorInOneWindow_DoesNotStopTheOther()
    {
        var text = new State<string>("a");
        var failures = new List<Exception>();
        using var test = Start(new ScriptedPlatform(), new Window("First") { Content = new TextBlock(() => text.Value == "a" ? "a" : throw new NotSupportedException("Mine")) });
        Application.Current.Failed += failures.Add;
        Application.Current.Show(new Window("Second") { Content = new TextBlock(() => text.Value) });
        test.Turn();
        var frames = test.Platform.Windows[1].Frames.Count;
        text.Value = "b";
        test.Turn();
        Assert.HasCount(1, failures);
        Assert.HasCount(frames + 1, test.Platform.Windows[1].Frames);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WindowThatCannotBeCreated_IsAnErrorOnTheUIThread(bool isHandled)
    {
        var failures = new List<Exception>();
        var platform = new ScriptedPlatform { GetMetrics = static request => request.Title == "Bad" ? throw new NotSupportedException("No window") : ScriptedPlatform.CreateMetrics(request.Size) };
        using var test = Start(platform, new Window("Test"));
        if (isHandled)
        {
            Application.Current.Failed += failures.Add;
        }

        var bad = new Window("Bad");
        Application.Current.Show(bad);
        if (isHandled)
        {
            test.Turn();
            Assert.AreEqual("No window", failures.Single().Message);
        }
        else
        {
            Assert.AreEqual("No window", Assert.ThrowsExactly<NotSupportedException>(test.Turn).Message);
        }

        Assert.IsNull(bad.Application);
        Assert.HasCount(1, Application.Current.Windows);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WindowThatTheSystemRefusesLater_IsAnErrorOnTheUIThread(bool isHandled)
    {
        var failures = new List<Exception>();
        using var test = Start(new ScriptedPlatform(), new Window("Test"));
        if (isHandled)
        {
            Application.Current.Failed += failures.Add;
        }

        var bad = new Window("Bad");
        Application.Current.Show(bad);
        test.Turn();
        var refused = test.Platform.Windows[1];
        var frames = refused.Frames.Count;
        refused.Sink.Failed(new NotSupportedException("No window"));
        refused.Sink.Failed(new NotSupportedException("Again"));
        refused.Sink.Exposed();
        if (isHandled)
        {
            test.Turn();
            Assert.AreEqual("No window", failures.Single().Message);
        }
        else
        {
            Assert.AreEqual("No window", Assert.ThrowsExactly<NotSupportedException>(test.Turn).Message);
        }

        test.Turn();
        Assert.IsNull(bad.Application);
        Assert.HasCount(1, Application.Current.Windows);
        Assert.HasCount(1, test.Platform.Windows);
        Assert.HasCount(frames, refused.Frames);

        // The window is gone, and nobody listens any more.
        refused.Sink.Failed(new NotSupportedException("Late"));
        test.Turn();
        Assert.HasCount(isHandled ? 1 : 0, failures);
    }

    [TestMethod]
    public void PopupThatTheSystemRefusesLater_StaysInTheWindowOfItsOwner()
    {
        var button = new Button("Menu");
        using var test = Start(new ScriptedPlatform { Features = PlatformFeatures.Popups }, new Window("Test") { Width = 200, Height = 100, Content = new VStack(button) });
        test.Turn();
        var popup = new Layer { Anchor = button, Content = new Probe(80, 300) };
        popup.Open(button);
        test.Turn();
        Assert.IsTrue(popup.HasWindow);
        var frames = test.Window.Frames.Count;
        test.Platform.Windows[1].Sink.Failed(new NotSupportedException("No popup"));
        test.Turn();
        Assert.IsTrue(popup.IsOpen);
        Assert.IsFalse(popup.HasWindow);
        Assert.HasCount(1, test.Platform.Windows);
        Assert.IsGreaterThan(frames, test.Window.Frames.Count);
        Assert.IsLessThanOrEqualTo(100.0, popup.Content.GetPositionInWindow().Y + popup.Content.Size.Height);
    }

    [TestMethod]
    public void Post_GivesTheApplicationOnItsThread()
    {
        var log = new List<string>();
        var platform = new ScriptedPlatform { Started = sink => sink.Post(application => log.Add($"start {application.Windows.Count} {ReferenceEquals(application, Application.Current)}")) };
        using (var test = Start(platform, new Window("Test")))
        {
            Assert.IsEmpty(log, "There was no application yet.");
            test.Turn();
            CollectionAssert.AreEqual(new[] { "start 1 True" }, log);

            var thread = new Thread(() => platform.Sink.Post(application => log.Add($"{application.Windows.Count} {Environment.CurrentManagedThreadId}")));
            thread.Start();
            thread.Join();
            Assert.IsTrue(platform.IsWoken);
            Assert.HasCount(1, log);
            test.Turn();
            Assert.AreEqual($"1 {Environment.CurrentManagedThreadId}", log[1]);

            var failures = new List<Exception>();
            Application.Current.Failed += failures.Add;
            platform.Sink.Post(static _ => throw new NotSupportedException("Mine"));
            test.Turn();
            Assert.AreEqual("Mine", failures.Single().Message);

            // The end comes first.
            Application.Current.Shutdown();
            platform.Sink.Post(_ => log.Add("late"));
            test.Turn();
        }

        platform.Sink.Post(_ => log.Add("too late"));
        Assert.HasCount(2, log);
        Assert.ThrowsExactly<ArgumentNullException>(() => platform.Sink.Post(null!));
    }

    [TestMethod]
    public void Post_RunsOnTheUIThreadOfItsOwn()
    {
        IPlatformSink sink;
        var late = 0;
        using (var run = new ThreadedRun(static () => new Window("Test")))
        {
            sink = run.Sink;
            var (posted, ui) = (0, 0);
            run.Run(() => ui = Environment.CurrentManagedThreadId);
            sink.Post(application => Volatile.Write(ref posted, application.Windows.Count == 1 ? Environment.CurrentManagedThreadId : -1));
            run.Until(() => Volatile.Read(ref posted) != 0);
            Assert.AreEqual(ui, posted);
            Assert.AreNotEqual(Environment.CurrentManagedThreadId, posted);
        }

        sink.Post(_ => late++);
        Assert.AreEqual(0, late);
    }

    [TestMethod]
    public void Closed_ComesWhoeverClosesTheWindow()
    {
        var log = new List<string>();
        using var test = Start(new ScriptedPlatform(), Create("First"));
        var application = Application.Current;
        var owner = Show("Owner");
        Show("Owned", owner);
        owner.Close();
        Expect("Owned Owner");

        Show("User").Closing += static async e => await Task.CompletedTask;
        test.Platform.Windows[1].Sink.CloseRequested(CloseReason.User);
        test.Turn();
        Expect("User");

        var stays = Show("Stays");
        stays.Closing += static e =>
        {
            e.IsCanceled = true;
            return default;
        };
        test.Platform.Windows[1].Sink.CloseRequested(CloseReason.User);
        test.Turn();
        Expect("");

        // It can open again, and each time has an end.
        stays.Close();
        application.Show(stays);
        test.Turn();
        stays.Close();
        Expect("Stays Stays");

        application.Shutdown();
        Expect("First");
        Assert.IsFalse(test.Runner.IsRunning);

        Window Create(string title)
        {
            var visual = new TextBlock(title);
            var window = new Window(title) { Content = visual };
            window.Closed += (sender, _) =>
            {
                Assert.AreSame(window, sender);
                Assert.IsNull(window.Application);
                Assert.IsNull(visual.Window);
                log.Add(title);
            };
            return window;
        }

        Window Show(string title, Window? owner = null)
        {
            var window = Create(title);
            window.Owner = owner;
            application.Show(window);
            test.Turn();
            return window;
        }

        void Expect(string closed)
        {
            Assert.AreEqual(closed, string.Join(' ', log));
            log.Clear();
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Closed_CanShowAnotherWindowOrFail(bool fails)
    {
        var first = new Window("First");
        using var test = Start(new ScriptedPlatform(), first);
        var application = Application.Current;
        first.Closed += (_, _) =>
        {
            application.Show(new Window("Next"));
            if (fails)
            {
                throw new NotSupportedException("Mine");
            }
        };
        if (fails)
        {
            Assert.AreEqual("Mine", Assert.ThrowsExactly<NotSupportedException>(first.Close).Message);
        }
        else
        {
            first.Close();
        }

        test.Turn();
        Assert.IsTrue(test.Runner.IsRunning);
        Assert.AreEqual("Next", test.Platform.Windows.Single().Request.Title);
        Assert.AreEqual("Next", application.Windows.Single().Title);
    }

    [TestMethod]
    public void Closing_CanSayNoAfterAnAwait()
    {
        var answers = new Queue<TaskCompletionSource<bool>>();
        var window = new Window("Test");
        var reasons = new List<CloseReason>();
        window.Closing += async e =>
        {
            reasons.Add(e.Reason);
            var answer = new TaskCompletionSource<bool>();
            answers.Enqueue(answer);
            e.IsCanceled = !await answer.Task;
        };
        using var test = Start(new ScriptedPlatform(), window);
        test.Turn();
        test.Window.Sink.CloseRequested(CloseReason.System);
        test.Window.Sink.CloseRequested(CloseReason.User);
        test.Turn();
        test.Window.Sink.CloseRequested(CloseReason.User);
        test.Turn();
        Assert.HasCount(1, answers, "While a question is open, there is no second one.");
        answers.Dequeue().SetResult(false);
        test.Turn();
        Assert.IsTrue(test.Runner.IsRunning);
        window.RequestClose();
        test.Turn();
        answers.Dequeue().SetResult(true);
        test.Turn();
        Assert.IsFalse(test.Runner.IsRunning);
        CollectionAssert.AreEqual(new[] { CloseReason.System, CloseReason.User }, reasons);
    }

    [TestMethod]
    public void AnswerAfterTheEnd_IsIgnored()
    {
        var answer = new TaskCompletionSource();
        var second = new Window("Second");
        second.Closing += async _ => await answer.Task;
        using var test = Start(new ScriptedPlatform(), new Window("First"));
        Application.Current.Show(second);
        test.Turn();
        second.RequestClose();
        test.Turn();
        second.Close();

        // The same window opens again, and the old answer is not for it.
        Application.Current.Show(second);
        test.Turn();
        answer.SetResult();
        test.Turn();
        Assert.IsNotNull(second.Application);
    }

    [TestMethod]
    public void ErrorInClosing_KeepsTheWindow()
    {
        var failures = new List<Exception>();
        var window = new Window("Test");
        window.Closing += static async _ =>
        {
            await Task.Yield();
            throw new NotSupportedException("Mine");
        };
        using var test = Start(new ScriptedPlatform(), window);
        Application.Current.Failed += failures.Add;
        window.RequestClose();
        test.Turn();
        Assert.AreEqual("Mine", failures.Single().Message);
        Assert.IsTrue(test.Runner.IsRunning);
    }

    [TestMethod]
    public void WindowWithoutAnIcon_HasTheOneOfTheApplication()
    {
        var (common, own) = (CreateIcon(), CreateIcon());
        var platform = new ScriptedPlatform();
        var first = new Window("First");
        using var runner = new ApplicationRunner(platform, new ApplicationInfo { Icon = common }, () => first);
        runner.Application.Show(new Window("Second") { Icon = own });
        runner.Turn();
        Assert.AreSame(common, platform.Windows.Single(static window => window.Request.Title == "First").Request.Icon);
        Assert.AreSame(own, platform.Windows.Single(static window => window.Request.Title == "Second").Request.Icon);

        first.Icon = own;
        runner.Turn();
        Assert.AreSame(own, platform.Windows.Single(static window => window.Request.Title == "First").Request.Icon);
        first.Icon = null;
        runner.Turn();
        Assert.AreSame(common, platform.Windows.Single(static window => window.Request.Title == "First").Request.Icon);

        static Bitmap CreateIcon() => new(new Size32(4, 4), BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque, new byte[4 * 4 * 4]);
    }

    [TestMethod]
    public void OwnedWindow_ClosesBeforeItsOwner()
    {
        var first = new Window("First");
        using var test = Start(new ScriptedPlatform(), first);
        var second = new Window("Second") { Owner = first, IsModal = true };
        var third = new Window("Third") { Owner = second };
        var isAllowed = false;
        third.Closing += e =>
        {
            e.IsCanceled = !isAllowed;
            return default;
        };
        Application.Current.Show(second);
        Application.Current.Show(third);
        test.Turn();
        Assert.AreSame(test.Platform.Windows[0], test.Platform.Windows[1].Request.Owner);
        Assert.IsTrue(test.Platform.Windows[1].Request.IsModal);
        Assert.ThrowsExactly<InvalidOperationException>(() => second.Owner = null);
        first.RequestClose();
        test.Turn();
        Assert.HasCount(3, test.Platform.Windows, "When one says no, all stay.");
        isAllowed = true;
        test.Platform.Log.Clear();
        first.RequestClose();
        test.Turn();
        CollectionAssert.AreEqual(new[] { "Close Third", "Close Second", "Close First" }, test.Platform.Log);
    }

    [TestMethod]
    public void OwnerOfAModalWindow_GetsNoInput()
    {
        var clicks = 0;
        var button = new Button("Go").Click(() => clicks++);
        var first = new Window("First") { Content = button };
        using var test = Start(new ScriptedPlatform(), first);
        test.Turn();
        Send(InputEventKind.PointerPressed);
        Assert.IsTrue(button.IsPressed);
        var second = new Window("Second") { Owner = first, IsModal = true };
        Application.Current.Show(second);
        Assert.IsFalse(button.IsPressed);
        Send(InputEventKind.PointerReleased);
        test.Platform.Log.Clear();
        Send(InputEventKind.PointerPressed);
        Send(InputEventKind.PointerReleased);
        Assert.AreEqual(0, clicks);
        CollectionAssert.AreEqual(new[] { "Activate Second" }, test.Platform.Log);
        second.Close();
        Send(InputEventKind.PointerPressed);
        Send(InputEventKind.PointerReleased);
        Assert.AreEqual(1, clicks);

        void Send(InputEventKind kind)
        {
            test.Window.Sink.Input(new InputEvent { Kind = kind, Position = new PointF64(10, 10), Button = PointerButton.Left });
            test.Turn();
        }
    }

    [TestMethod]
    public void OwnerOfAModalWindow_IsNotClosedByTheUser()
    {
        var first = new Window("First");
        using var test = Start(new ScriptedPlatform(), first);
        var modal = new Window("Modal") { Owner = first, IsModal = true };
        Application.Current.Show(modal);
        test.Turn();
        test.Platform.Log.Clear();
        test.Window.Sink.CloseRequested(CloseReason.User);
        test.Turn();
        Assert.IsNotNull(modal.Application);
        CollectionAssert.AreEqual(new[] { "Activate Modal" }, test.Platform.Log);
    }

    /// <summary>A click on a title that the system draws makes the owner active, and no press comes. The keys would go to the owner, which does nothing with them.</summary>
    [TestMethod]
    public void OwnerOfAModalWindow_GivesTheKeyboardOn()
    {
        var first = new Window("First");
        using var test = Start(new ScriptedPlatform(), first);
        var modal = new Window("Modal") { Owner = first, IsModal = true };
        var last = new Window("Last") { Owner = modal, IsModal = true };
        Application.Current.Show(modal);
        Application.Current.Show(last);
        test.Turn();
        for (var i = 0; i < 2; i++)
        {
            test.Platform.Log.Clear();
            ChangeState(i, WindowState.Active);
            CollectionAssert.AreEqual(new[] { "Activate Last" }, test.Platform.Log, "The one that waits for no other.");

            // The system has refused it.
            ChangeState(i, WindowState.Active | WindowState.Maximized);
            test.Turn();
            Assert.HasCount(1, test.Platform.Log);
            ChangeState(i, WindowState.None);
        }

        test.Platform.Log.Clear();
        ChangeState(2, WindowState.Active);
        last.Close();
        modal.Close();
        test.Turn();
        test.Platform.Log.Clear();
        ChangeState(0, WindowState.Active);
        Assert.IsEmpty(test.Platform.Log);

        void ChangeState(int window, WindowState state)
        {
            test.Platform.Windows[window].Sink.StateChanged(state);
            test.Turn();
        }
    }

    /// <summary>The thread of the application can be late. To activate a window would take the user out of the other application.</summary>
    [TestMethod]
    public void OwnerOfAModalWindow_LeavesTheUserInAnotherApplication()
    {
        var first = new Window("First");
        using var test = Start(new ScriptedPlatform(), first);
        Application.Current.Show(new Window("Modal") { Owner = first, IsModal = true });
        test.Turn();
        test.Platform.Log.Clear();
        test.Window.Sink.StateChanged(WindowState.Active);
        test.Window.Sink.StateChanged(WindowState.None);
        test.Turn();
        Assert.IsEmpty(test.Platform.Log);
    }

    /// <summary>The user can minimize a modal window: the system makes the owner active then. A click there brings the window back, and so does the wish to close the owner.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void OwnerOfAModalWindow_BringsItBackWhenItIsMinimized(bool closes)
    {
        var first = new Window("First");
        using var test = Start(new ScriptedPlatform(), first);
        var modal = new Window("Modal") { Owner = first, IsModal = true };
        Application.Current.Show(modal);
        test.Turn();
        test.Platform.Windows[1].Sink.StateChanged(WindowState.Hidden | WindowState.Maximized);
        test.Turn();
        test.Platform.Log.Clear();
        test.Window.Sink.StateChanged(WindowState.Active);
        test.Turn();
        Assert.IsEmpty(test.Platform.Log);
        if (closes)
        {
            test.Window.Sink.CloseRequested(CloseReason.User);
        }
        else
        {
            test.Window.Sink.Input(new InputEvent { Kind = InputEventKind.PointerPressed, Position = new PointF64(10, 10), Button = PointerButton.Left });
        }

        test.Turn();
        CollectionAssert.AreEqual(new[] { "State Maximized", "Activate Modal" }, test.Platform.Log);
    }

    [TestMethod]
    public void RunThatOpensAWindow_IsNoError()
    {
        var isWanted = new State<bool>(false);
        var second = new Window("Second");
        using var test = Start(new ScriptedPlatform(), new Window("First")
        {
            Content = new ComputedVisual(() =>
            {
                if (isWanted.Value)
                {
                    Application.Current.Show(second);
                }

                return new TextBlock("text");
            }),
        });
        test.Turn();
        isWanted.Value = true;
        test.Turn();
        Assert.IsNotEmpty(test.Platform.Windows[1].Frames);
    }

    [TestMethod]
    public void VisualThatFailsToComeIn_LeavesNothingBehind()
    {
        var failing = new FailingVisual();
        var inside = new Button("In");
        var window = new Window("Second") { Content = new VStack(inside, failing, new Button("After")) };
        using var test = Start(new ScriptedPlatform(), new Window("First"));
        Assert.ThrowsExactly<NotSupportedException>(() => Application.Current.Show(window));
        Assert.IsNull(inside.Window);
        Assert.HasCount(1, Application.Current.Windows);
        failing.IsFixed = true;
        Application.Current.Show(window);
        test.Turn();
        Assert.AreSame(window, inside.Window);
    }

    private sealed class FailingVisual : Visual
    {
        public bool IsFixed { get; set; }

        protected override void OnAttached()
        {
            if (!IsFixed)
            {
                throw new NotSupportedException("Mine");
            }
        }
    }

    [TestMethod]
    public void OwnerMustBeOpen()
    {
        using var test = Start(new ScriptedPlatform(), new Window("First"));
        Assert.ThrowsExactly<InvalidOperationException>(() => Application.Current.Show(new Window("Second") { Owner = new Window("Other") }));
        var one = new Window("One");
        var two = new Window("Two") { Owner = one };
        Assert.ThrowsExactly<ArgumentException>(() => one.Owner = two);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Stopping_EndsWithoutAQuestion(bool hasMetrics)
    {
        var window = new Window("Test");
        window.Closing += static async _ => await new TaskCompletionSource().Task;
        var platform = new ScriptedPlatform { GetMetrics = request => hasMetrics ? ScriptedPlatform.CreateMetrics(request.Size) : null };
        using var test = Start(platform, window);
        test.Turn();
        window.RequestClose();
        test.Turn();
        Assert.IsTrue(test.Runner.IsRunning);
        platform.Sink.Stopping();
        test.Turn();
        Assert.IsFalse(test.Runner.IsRunning);
        Assert.IsEmpty(platform.Windows);
    }

    [TestMethod]
    public void State_GoesBothWays()
    {
        var window = new Window("Test") { State = WindowState.Maximized | WindowState.Active };
        using var test = Start(new ScriptedPlatform(), window);
        test.Turn();
        Assert.AreEqual(WindowState.Maximized, test.Window.Request.State);
        test.Window.Sink.StateChanged(WindowState.Active);
        test.Turn();
        Assert.IsTrue(window.IsActive);
        Assert.AreEqual(WindowState.Active, window.State);
        test.Platform.Log.Clear();
        window.State = WindowState.FullScreen;
        Assert.AreEqual(WindowState.FullScreen | WindowState.Active, window.State, "A value changes at once.");
        window.Activate();
        test.Turn();
        CollectionAssert.AreEqual(new[] { "State FullScreen", "Activate Test" }, test.Platform.Log);
    }

    [TestMethod]
    public void WindowThatOpensMinimized_HasAFirstFrame()
    {
        using var test = Start(new ScriptedPlatform(), new Window("Test") { State = WindowState.Hidden });
        test.Turn();
        Assert.AreEqual(WindowState.Hidden, test.Window.Request.State);
        Assert.HasCount(1, test.Window.Frames);
    }

    [TestMethod]
    public void HangingApplication_IsReportedAfterFiveSeconds()
    {
        var timeout = TimeSpan.FromSeconds(20);
        using var isIn = new ManualResetEventSlim();
        using var canLeave = new ManualResetEventSlim();
        var time = new ManualTime();
        var info = new ApplicationInfo { TimeProvider = time };
        var platform = new ScriptedPlatform();
        var windows = new WindowLoop(platform, info);
        using var loop = new UILoop(windows, () => new Window("Test") { Content = new Button("Go").Click(() =>
        {
            isIn.Set();
            canLeave.Wait(timeout);
        }) });
        windows.Start();
        var thread = new Thread(loop.RunThread) { IsBackground = true };
        thread.Start();
        Until(() => platform.Windows is [{ Frames.Count: > 0 }]);
        var window = platform.Windows[0];
        Press(InputEventKind.PointerPressed);
        Press(InputEventKind.PointerReleased);
        Assert.IsTrue(isIn.Wait(timeout));
        Press(InputEventKind.PointerMoved);
        time.Advance(TimeSpan.FromSeconds(3));
        windows.Turn();
        Assert.IsEmpty(window.Responding);
        platform.Wait(false);
        time.Advance(TimeSpan.FromSeconds(3));
        Assert.IsTrue(platform.IsWoken, "The window thread sleeps, and has to hear of it.");
        windows.Turn();
        CollectionAssert.AreEqual(new[] { false }, window.Responding);
        canLeave.Set();
        Until(() => window.Responding.Count == 2);
        CollectionAssert.AreEqual(new[] { false, true }, window.Responding);

        // One look after the last message, and then nothing runs any more.
        time.Advance(TimeSpan.FromSeconds(6));
        Assert.AreEqual(0, time.ActiveTimers);
        platform.Sink.Stopping();
        Until(() => windows.IsDone);
        Assert.IsTrue(thread.Join(timeout));
        windows.CloseAll();

        void Press(InputEventKind kind) => window.Sink.Input(new InputEvent { Kind = kind, Position = new PointF64(10, 10), Button = kind == InputEventKind.PointerMoved ? PointerButton.None : PointerButton.Left });

        void Until(Func<bool> condition) => Assert.IsTrue(SpinWait.SpinUntil(() =>
        {
            windows.Turn();
            return condition();
        }, timeout));
    }

    internal static ScriptedRun Start(ScriptedPlatform platform, Window window) => new(platform, window, TimeProvider.System);
}

/// <summary>An application on a <see cref="ScriptedPlatform"/>, on the thread of the test.</summary>
internal sealed class ScriptedRun(ScriptedPlatform platform, Window window, TimeProvider time, bool hasSoftScrolling = false) : IDisposable
{
    public ScriptedPlatform Platform => platform;

    public ApplicationRunner Runner { get; } = new(platform, new ApplicationInfo { TimeProvider = time }, () => hasSoftScrolling ? window.WithSoftScrolling() : window);

    public ScriptedWindow Window => platform.Windows[0];

    /// <summary>Runs until nothing is left to do.</summary>
    public void Turn()
    {
        do
        {
            Runner.Turn();
        }
        while (platform.IsWoken && Runner.IsRunning);
    }

    public void Dispose() => Runner.Dispose();
}

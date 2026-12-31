// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Tasks;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Work that takes long, what the user sees of it, and what happens when its window closes.</summary>
[TestClass]
public sealed class BackgroundTaskTests
{
    [TestMethod]
    public void ShortWork_ShowsNothing()
    {
        using var app = Show();
        var work = new Work();
        var task = work.Start(app);
        Assert.AreEqual(BackgroundTaskState.Running, Read(app, () => task.State));
        work.Finish(app);
        Assert.AreEqual(BackgroundTaskState.Done, Read(app, () => task.State));
        Assert.AreEqual(BackgroundTaskState.Done, task.Completion.Result);
        app.Advance(TimeSpan.FromSeconds(3));
        Assert.IsNull(FindPanel(app));
        Assert.AreEqual(0, Read(app, () => app.Application.BackgroundTasks.Count));
    }

    [TestMethod]
    public void LongWork_ShowsAMessage_ThatGoesAfterItsEnd()
    {
        using var app = Show();
        var work = new Work();
        var task = work.Start(app);
        app.Advance(TimeSpan.FromSeconds(.9));
        Assert.IsNull(FindPanel(app));
        app.Advance(TimeSpan.FromSeconds(.2));
        Assert.IsNotNull(FindPanel(app));
        task.Report(3, 12, "a.txt");
        app.Turn();
        Assert.AreEqual("25%", app.Find(Role.ProgressBar, "Copy").Node.Value?.Replace(" ", ""));
        Assert.IsTrue(HasText(app, "a.txt"));

        // It does not go while the work runs.
        app.Advance(TimeSpan.FromMinutes(1));
        Assert.IsNotNull(FindPanel(app));
        work.Finish(app);
        Assert.IsTrue(HasText(app, "Done"));
        Assert.AreEqual(0, Read(app, () => app.Application.BackgroundTasks.Count));
        app.Advance(TimeSpan.FromSeconds(30));
        Assert.IsNull(FindPanel(app));
    }

    [TestMethod]
    public void AReaderHearsTheBeginningAndTheEnd_AndNotEachStep()
    {
        using var app = Show();
        var work = new Work();
        var task = work.Start(app);
        app.Advance(TimeSpan.FromSeconds(1.1));
        Assert.AreEqual("Copy", app.Find(Role.Status).Node.Name);
        task.Report(3, 12, "a.txt");
        app.Turn();
        Assert.AreEqual("Copy", app.Find(Role.Status).Node.Name);
        work.Finish(app);
        Assert.AreEqual("Copy: Done", app.Find(Role.Status).Node.Name);
    }

    [TestMethod]
    public void Cancel_WaitsForTheEndOfTheWork()
    {
        using var app = Show();
        var work = new Work { ListensToCancel = false };
        var task = work.Start(app);
        app.Advance(TimeSpan.FromSeconds(1.1));
        app.Find(Role.Button, "Cancel").Click();
        Assert.AreEqual(BackgroundTaskState.Canceling, Read(app, () => task.State));
        Assert.IsTrue(HasText(app, "Stopping"));
        app.WaitUntil(() => task.CancellationToken.IsCancellationRequested);
        work.Finish(app);
        Assert.AreEqual(BackgroundTaskState.Canceled, Read(app, () => task.State));
        Assert.IsNull(FindPanel(app));
    }

    [TestMethod]
    public void AnError_StaysWithAButtonThatTriesAgain()
    {
        using var app = Show();
        var work = new Work();
        var task = work.Start(app);
        task.Report(.5, "a.txt");
        work.Fail(app, "The disk is full.");
        Assert.AreEqual(BackgroundTaskState.Failed, Read(app, () => task.State));
        Assert.AreEqual("The disk is full.", Read(app, () => task.Error!.Message));
        Assert.IsTrue(HasText(app, "The disk is full."));
        app.Advance(TimeSpan.FromMinutes(5));
        Assert.AreEqual("Copy: The disk is full.", app.Find(Role.Status).Node.Name);

        app.Find(Role.Button, "Try again").Click();
        app.WaitUntil(() => work.Starts == 2);
        Assert.AreEqual(BackgroundTaskState.Running, Read(app, () => task.State));
        Assert.IsNull(Read(app, () => task.Error));
        Assert.IsNull(Read(app, () => task.Progress));
        Assert.IsNotNull(FindPanel(app));
        work.Finish(app);
        Assert.AreEqual(BackgroundTaskState.Done, Read(app, () => task.State));
    }

    [TestMethod]
    public void AMessageThatTheUserCloses_ComesBackOnlyWithAnError()
    {
        using var app = Show();
        var work = new Work();
        var task = work.Start(app);
        app.Advance(TimeSpan.FromSeconds(1.1));
        app.PressKey(Key.F6);
        app.PressKey(Key.Escape);
        Assert.IsNull(FindPanel(app));
        app.Advance(TimeSpan.FromSeconds(10));
        Assert.IsNull(FindPanel(app));
        Assert.AreEqual(BackgroundTaskState.Running, Read(app, () => task.State));
        work.Fail(app, "The disk is full.");
        Assert.IsNotNull(FindPanel(app));
        app.Find(Role.Button, "Close").Click();
        Assert.IsNull(FindPanel(app));
        Assert.AreEqual(0, Read(app, () => app.Application.BackgroundTasks.Count));
    }

    [TestMethod]
    public void AList_ShowsTheTasks_InThePlaceOfTheMessages()
    {
        using var app = Show(new TaskList());
        var (first, second) = (new Work(), new Work());
        first.Start(app, "First");
        var task = second.Start(app, "Second");
        app.Advance(TimeSpan.FromSeconds(2));
        Assert.IsNull(TryFind(app, Role.Status));
        Assert.AreEqual("Second", app.Find(Role.ListItem, "Second").Node.Name);
        first.Finish(app);
        second.Fail(app, "No.");
        app.Advance(TimeSpan.FromMinutes(1));
        Assert.IsNull(TryFind(app, Role.Status));
        Assert.IsNotNull(TryFind(app, Role.ListItem, "First"));

        // Without the list the error gets a message, and what is done has nothing to say any more.
        app.Run(() => app.Window.Content = new TextBlock("Other"));
        app.Turn();
        Assert.AreEqual("Second: No.", app.Find(Role.Status).Node.Name);
        Assert.AreSame(task, Read(app, () => app.Application.BackgroundTasks.Single()));

        app.Run(() => app.Window.Content = new TaskList());
        app.Turn();
        Assert.IsNull(TryFind(app, Role.Status));
        app.Find(Role.ListItem, "Second").Find(Role.Button, "Close").Click();
        Assert.IsNull(TryFind(app, Role.ListItem));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AWindowWithWork_AsksBeforeItCloses(bool stops)
    {
        using var app = Show();
        var work = new Work();
        var task = work.Start(app);
        app.Run(app.Window.RequestClose);
        Assert.IsTrue(HasText(app, "“Copy” is not done"));
        app.Find(Role.Button, stops ? "Stop and close" : "Keep open").Click();
        if (stops)
        {
            app.WaitUntil(() => !app.IsRunning);
            Assert.IsTrue(work.WasCanceled);
            return;
        }

        Assert.AreEqual(BackgroundTaskState.Running, Read(app, () => task.State));
        Assert.IsNotNull(app.Window.Application);
        work.Finish(app);
        app.Run(app.Window.RequestClose);
        app.WaitUntil(() => !app.IsRunning);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WorkThatEndsDuringTheQuestion_AnswersIt(bool fails)
    {
        using var app = Show();
        var work = new Work();
        work.Start(app);
        app.Run(app.Window.RequestClose);
        if (fails)
        {
            // The user hears of the error first.
            work.Fail(app, "The disk is full.");
            app.WaitUntil(() => !HasText(app, "“Copy” is not done"));
            Assert.IsNotNull(app.Window.Application);
            Assert.IsTrue(HasText(app, "The disk is full."));
        }
        else
        {
            work.Complete();
            app.WaitUntil(() => !app.IsRunning);
        }
    }

    [TestMethod]
    public void WorkThatDoesNotListen_DoesNotHoldTheWindow()
    {
        using var app = Show();
        var work = new Work { ListensToCancel = false };
        work.Start(app);
        app.Run(app.Window.RequestClose);
        app.Find(Role.Button, "Stop and close").Click();
        app.Advance(TimeSpan.FromSeconds(4.9));
        Assert.IsNotNull(app.Window.Application);

        // It ends while the app waits for it, as nothing else could.
        work.Complete();
        app.WaitUntil(() => !app.IsRunning);
    }

    [TestMethod]
    public void AWindowThatTheAppCloses_CancelsItsWork()
    {
        using var app = Show();
        var other = new Window("Other") { Width = 200, Height = 100, Content = new TaskList() };
        app.Run(() => app.Application.Show(other));
        var (here, there) = (new Work(), new Work());
        var task = here.Start(app);
        var second = Read(app, () => BackgroundTask.Start(other, "Other", there.RunAsync));
        app.WaitUntil(() => there.Starts == 1);
        app.Run(other.Close);
        app.WaitUntil(() => second.State == BackgroundTaskState.Canceled);
        Assert.AreEqual(BackgroundTaskState.Running, Read(app, () => task.State));
        Assert.AreSame(task, Read(app, () => app.Application.BackgroundTasks.Single()));
        here.Finish(app);
    }

    [TestMethod]
    public void TheTaskBar_ShowsWhatIsDone()
    {
        using var app = Show();
        var (first, second) = (new Work(), new Work());
        var task = first.Start(app);
        Assert.AreEqual(new WindowProgress(WindowProgressKind.Unknown, 0), GetProgress());
        task.Report(.5);
        app.Turn();
        Assert.AreEqual(new WindowProgress(WindowProgressKind.Known, .5), GetProgress());
        second.Start(app);
        Assert.AreEqual(new WindowProgress(WindowProgressKind.Known, .25), GetProgress());
        first.Finish(app);
        Assert.AreEqual(new WindowProgress(WindowProgressKind.Unknown, 0), GetProgress());
        second.Fail(app, "No.");
        Assert.AreEqual(new WindowProgress(WindowProgressKind.Failed, 1), GetProgress());
        app.Find(Role.Button, "Close").Click();
        Assert.AreEqual(default, GetProgress());

        WindowProgress GetProgress() => app.FindWindow(app.Window.Title).Progress;
    }

    [TestMethod]
    public void AReport_AfterTheEnd_ChangesNothing()
    {
        using var app = Show(new TaskList());
        var work = new Work();
        var task = work.Start(app);
        task.Report(.5, "a.txt");
        work.Finish(app);
        task.Report(.7, "b.txt");
        app.Turn();
        Assert.AreEqual((1.0, null), Read(app, () => (task.Progress, task.Detail)));
    }

    [TestMethod]
    [DoNotParallelize]
    public void AReport_AllocatesNothing()
    {
        using var app = Show();
        var work = new Work();
        var task = work.Start(app);
        app.Advance(TimeSpan.FromSeconds(1.1));
        for (var i = 0; i < 100; i++)
        {
            task.Report(i / 1e6, "a.txt");
        }

        var next = 100;
        Assert.AreEqual(0, SteadyAllocations.Measure(() =>
        {
            for (var i = 0; i < 1000; i++)
            {
                task.Report(next++ / 1e6, "a.txt");
            }
        }));
        work.Finish(app);
    }

    [TestMethod]
    public void TheTimeLeft_ComesFromTheLastTenSeconds()
    {
        var time = new RemainingTime();
        for (var i = 0; i <= 3; i++)
        {
            time.Add(TimeSpan.FromSeconds(i * .5), i * .01);
            Assert.IsNull(time.Left);
        }

        time.Add(TimeSpan.FromSeconds(2), .04);
        Assert.AreEqual(48, time.Left!.Value.TotalSeconds, .001);

        // Then it goes ten times as fast, and after ten seconds nothing of the start counts.
        for (var i = 1; i <= 30; i++)
        {
            time.Add(TimeSpan.FromSeconds(2 + (i * .1)), .04 + (i * .02));
        }

        Assert.IsTrue(time.Left!.Value.TotalSeconds < 4, $"{time.Left}");
        for (var i = 1; i <= 30; i++)
        {
            time.Add(TimeSpan.FromSeconds(5 + (i * .5)), .64);
        }

        Assert.IsNull(time.Left);

        // It has found more to do, so it begins anew.
        time.Add(TimeSpan.FromSeconds(21), .3);
        time.Add(TimeSpan.FromSeconds(23), .5);
        Assert.AreEqual(5, time.Left!.Value.TotalSeconds, .001);
        time.Add(TimeSpan.FromSeconds(23.1), null);
        Assert.IsNull(time.Left);
    }

    [TestMethod]
    [DataRow(3, "A few seconds left")]
    [DataRow(31, "About 35 seconds left")]
    [DataRow(57, "About 1 minute left")]
    [DataRow(100, "About 2 minutes left")]
    [DataRow(9000, "About 2 hours left")]
    public void TheTimeLeft_IsWrittenAsRoughlyAsItIsKnown(int seconds, string expected) => Assert.AreEqual(expected, UIStrings.English.GetTimeLeft(TimeSpan.FromSeconds(seconds)));

    [TestMethod]
    public void WhatCannotStart_SaysWhy()
    {
        using var app = Show();
        app.Run(() =>
        {
            Assert.Throws<InvalidOperationException>(() => BackgroundTask.Start(new TextBlock("Alone"), "Copy", static _ => Task.CompletedTask));
            Assert.Throws<ArgumentException>(() => BackgroundTask.Start(app.Window, "", static _ => Task.CompletedTask));
        });
    }

    [TestMethod]
    [DataRow("running")]
    [DataRow("failed")]
    [DataRow("list")]
    public void ThePicture(string kind)
    {
        using var app = new TestApplication(() => new Window("Test") { Width = 420, Height = 300, Content = kind == "list" ? new TaskList { Margin = new InsetsF64(16) } : new TextBlock("Files") }, new TestOptions { Scale = 2 });
        var start = app.Application.TimeProvider.GetUtcNow();
        var work = new Work();
        var task = work.Start(app, "Copy 300 files");
        task.Report(0, "holiday.jpg");
        app.Advance(TimeSpan.FromSeconds(1.1));
        task.Report(.1, "holiday.jpg");
        app.Advance(TimeSpan.FromSeconds(1.1));
        task.Report(.2, "a very long name of a picture that has no room.jpg");
        app.Turn();
        if (kind != "running")
        {
            work.Fail(app, "There is not enough space on the disk “Backup”.");
        }

        if (kind == "list")
        {
            var (done, canceled, unknown) = (new Work(), new Work(), new Work());
            done.Start(app, "Empty the cache");
            done.Finish(app);
            var stopped = canceled.Start(app, "Read the folder");
            app.Run(stopped.Cancel);
            app.WaitUntil(() => stopped.State == BackgroundTaskState.Canceled);
            unknown.Start(app, "Search");
        }

        // When the other thread is late, the last state comes with the next frame, and the bar that waits is further. So the picture is of a time and not of a frame.
        app.FinishMotion();
        app.Advance(start + TimeSpan.FromSeconds(2.5) - app.Application.TimeProvider.GetUtcNow());
        app.Capture().Verify(kind);
    }

    [TestMethod]
    public void TheList_KeepsTheContract() => ControlContract.Verify(static () => new TaskList());

    [TestMethod]
    public void TheList_LooksLikeTimbre() => StateSheet.Capture(static () => new WithWork { Width = 240 }).Verify();

    private static TestApplication Show(Visual? content = null) => new(() => new Window("Test") { Width = 480, Height = 320, Content = content ?? new TextBlock("Files") });

    private static Visual? FindPanel(TestApplication app) => TryFind(app, Role.ProgressBar) is not null ? app.Window : HasText(app, "Done") || HasText(app, "The disk is full.") ? app.Window : null;

    private static T Read<T>(TestApplication app, Func<T> read)
    {
        T? value = default;
        app.Run(() => value = read());
        return value!;
    }

    private static TestNode? TryFind(TestApplication app, Role role) => app.FindAll(role).FirstOrDefault();

    private static TestNode? TryFind(TestApplication app, Role role, string name) => app.FindAll(role, name).FirstOrDefault();

    private static bool HasText(TestApplication app, string text) => TryFind(app, Role.Text, text) is not null;

    /// <summary>Work that ends when the test says so.</summary>
    /// <summary>A list, and work that ends only with its window.</summary>
    private sealed class WithWork : Visual
    {
        private bool _hasStarted;

        public WithWork() => SetOnlyChild(new TaskList());

        protected override void OnAttached()
        {
            if (!_hasStarted)
            {
                _hasStarted = true;
                BackgroundTask.Start(this, "Copy 3 files", static task => Task.Delay(Timeout.Infinite, task.CancellationToken)).Report(1, 3, "a.txt");
            }
        }
    }

    private sealed class Work
    {
        private readonly Lock _lock = new();

        // What waits for it goes on at once, and not in the pool: many tests at the same time can use all threads of that.
        private TaskCompletionSource _end = new();
        private BackgroundTask? _task;
        private int _starts;

        public bool ListensToCancel { get; init; } = true;

        public int Starts => Volatile.Read(ref _starts);

        public bool WasCanceled { get; private set; }

        public BackgroundTask Start(TestApplication app, string name = "Copy")
        {
            Read(app, () => _task = BackgroundTask.Start(app.Window, name, RunAsync));

            // It waits for the end of this run, and not for the next one.
            app.WaitUntil(() => Starts == 1);
            app.Turn();
            return _task!;
        }

        public async Task RunAsync(BackgroundTask task)
        {
            Task end;
            lock (_lock)
            {
                end = _end.Task;
            }

            Interlocked.Increment(ref _starts);

            // The test sleeps until something is posted, and this is a thread of its own.
            task.Window.Application!.Dispatcher.Post(static () => { });
            try
            {
                await end.WaitAsync(ListensToCancel ? task.CancellationToken : CancellationToken.None);
            }
            catch (OperationCanceledException)
            {
                WasCanceled = true;
                throw;
            }
        }

        public void Complete() => End().SetResult();

        public void Finish(TestApplication app) => Wait(app, Complete);

        public void Fail(TestApplication app, string message) => Wait(app, () => End().SetException(new IOException(message)));

        private void Wait(TestApplication app, Action end)
        {
            var completion = _task!.Completion;
            end();
            app.WaitUntil(() => completion.IsCompleted);
            app.Turn();
        }

        private TaskCompletionSource End()
        {
            lock (_lock)
            {
                var end = _end;
                _end = new TaskCompletionSource();
                return end;
            }
        }
    }
}

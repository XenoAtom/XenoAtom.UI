// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Tasks;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What waits for a task hears of its end, also when the application ends first, and nobody waits twice for work that does not listen.</summary>
[TestClass]
public sealed class BackgroundTaskEndTests
{
    [TestMethod]
    public void WorkThatEndsWithTheApplication_CompletesItsTask()
    {
        BackgroundTask task;
        using (var app = Show())
        {
            task = Start(app, static task => Task.Delay(Timeout.Infinite, task.CancellationToken));
        }

        Assert.IsTrue(task.Completion.Wait(TimeSpan.FromSeconds(30)));
        Assert.AreEqual(BackgroundTaskState.Canceled, task.Completion.Result);
    }

    [TestMethod]
    public void WorkThatOutlivesTheApplication_CompletesItsTask()
    {
        var end = new TaskCompletionSource();
        var task = CloseWithDeafWork(end.Task, out _);
        Assert.IsFalse(task.Completion.IsCompleted);
        end.SetResult();
        Assert.IsTrue(task.Completion.Wait(TimeSpan.FromSeconds(30)));
    }

    [TestMethod]
    public void TheApplication_DoesNotWaitAgainForWorkThatHadItsTime()
    {
        // A second wait takes this long each time, and a busy computer only sometimes.
        var least = TimeSpan.MaxValue;
        for (var i = 0; i < 3 && least >= TaskBoard.Patience; i++)
        {
            var end = new TaskCompletionSource();
            CloseWithDeafWork(end.Task, out var time);
            end.SetResult();
            least = time < least ? time : least;
        }

        Assert.IsLessThan(TaskBoard.Patience, least);
    }

    /// <summary>One task holds the window for its whole time. The other one begins again meanwhile, and has not had this time.</summary>
    [TestMethod]
    public void ATaskThatBeginsAgain_HasItsOwnTime()
    {
        var end = new TaskCompletionSource();
        BackgroundTask deaf, other;
        var second = new Window("Second") { Width = 600, Height = 400, Content = new TextBlock("Content") };
        using var app = Show();
        app.Run(() => app.Application.Show(second));
        deaf = Start(app, _ => end.Task);
        other = Start(app, static task => Task.Delay(Timeout.Infinite, task.CancellationToken));
        app.Run(app.Window.RequestClose);
        app.Find(Role.Button, "Stop and close").Click();
        app.WaitUntil(() => other.Completion.IsCompleted);
        app.Run(other.TryAgain);
        app.Advance(TimeSpan.FromSeconds(6));
        app.WaitUntil(() => app.Window.Application is null);
        Assert.IsTrue(deaf.HadItsTime);
        Assert.IsFalse(other.HadItsTime);
        end.SetResult();
    }

    /// <summary>Closes the window of work that does not listen, which ends the application.</summary>
    private static BackgroundTask CloseWithDeafWork(Task end, out TimeSpan time)
    {
        BackgroundTask task;
        long start;
        using (var app = Show())
        {
            task = Start(app, _ => end);
            app.Run(app.Window.RequestClose);
            app.Find(Role.Button, "Stop and close").Click();
            start = Stopwatch.GetTimestamp();
            app.Advance(TimeSpan.FromSeconds(6));
            app.WaitUntil(() => !app.IsRunning);
        }

        time = Stopwatch.GetElapsedTime(start);
        return task;
    }

    [TestMethod]
    public void ATaskThatWasRemoved_ShowsItsMessageAgain()
    {
        using var app = Show();
        var count = 0;
        var task = Start(app, task => ++count == 1 ? Task.FromException(new IOException("Broken")) : Task.Delay(Timeout.Infinite, task.CancellationToken));
        app.WaitUntil(() => task.Completion.IsCompleted);
        app.Turn();
        Assert.IsNotNull(FindPanel(app));
        app.Run(() =>
        {
            task.Remove();
            task.TryAgain();
        });
        app.Advance(TimeSpan.FromSeconds(3));
        Assert.IsNotNull(FindPanel(app));
    }

    [TestMethod]
    public void TheTimeLeft_ForgetsWhatIsOlderThanTenSeconds()
    {
        var time = new RemainingTime();
        time.Add(TimeSpan.Zero, 0);
        time.Add(TimeSpan.FromSeconds(60), .5);
        Assert.AreEqual(60, time.Left!.Value.TotalSeconds, .001, "Work that says something once in a minute has an estimate too.");
        time.Add(TimeSpan.FromSeconds(70), .5);
        time.Add(TimeSpan.FromSeconds(75), .5);
        Assert.IsNull(time.Left);

        // Nothing here is too long for the type.
        time.Clear();
        time.Add(TimeSpan.Zero, 0);
        time.Add(TimeSpan.FromDays(30_000), 1e-9);
        Assert.IsGreaterThan(TimeSpan.FromDays(30_000), time.Left!.Value);
    }

    private static TestApplication Show() => new(static () => new Window("Test") { Width = 600, Height = 400, Content = new TextBlock("Content") });

    private static BackgroundTask Start(TestApplication app, Func<BackgroundTask, Task> work)
    {
        BackgroundTask? task = null;
        app.Run(() => task = BackgroundTask.Start(app.Window, "Copy", work));
        return task!;
    }

    private static TaskPanel? FindPanel(TestApplication app) => app.Window.Layers.SelectMany(static layer => Around(layer)).OfType<TaskPanel>().FirstOrDefault();

    private static IEnumerable<Visual> Around(Visual visual) => visual.Children.ToArray().SelectMany(Around).Prepend(visual);
}

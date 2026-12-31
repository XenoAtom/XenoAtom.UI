// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Work that begins while its window closes, as when a field loses the keyboard and the app writes what is in it.</summary>
[TestClass]
public class BackgroundTaskClosingTests
{
    [TestMethod]
    public void WorkThatBeginsWhileItsWindowCloses_GoesOn_AndDoesNotKeepTheWindow()
    {
        using var app = TestApplication.Show("Text");
        var end = new TaskCompletionSource();
        var wasCanceled = false;
        var window = CloseWithWork(app, async task =>
        {
            await end.Task;
            wasCanceled = task.CancellationToken.IsCancellationRequested;
        });
        Assert.HasCount(1, app.Application.BackgroundTasks);
        app.Run(end.SetResult);
        app.WaitUntil(() => app.Application.BackgroundTasks.Count == 0);
        Assert.IsFalse(wasCanceled);
        app.ExpectCollected(window);
    }

    [TestMethod]
    public void AWindowThatCannotOpen_IsNotKeptByItsWork()
    {
        using var app = TestApplication.Show("Text");
        var window = FailToOpen(app);
        app.WaitUntil(() => app.Application.BackgroundTasks.Count == 0);
        app.ExpectCollected(window);
    }

    [TestMethod]
    public void WorkOfAWindowThatHasClosed_IsNoneOfTheSameWindowOpenedAgain()
    {
        using var app = TestApplication.Show("Text");
        var end = new TaskCompletionSource();
        var window = new Window("Other") { Width = 200, Height = 100, Content = new Leaving(_ => end.Task) };
        app.Run(() => app.Application.Show(window));
        app.Run(window.Close);
        var rename = app.Application.BackgroundTasks.Single();
        app.Run(() =>
        {
            window.Content = new TextBlock("New");
            app.Application.Show(window);
        });
        app.Advance(TimeSpan.FromSeconds(2));
        Assert.DoesNotContain("Rename", app.GetTree());

        // The new work is one of the window, so it asks about this one, and leaves the other one alone.
        app.Run(() => BackgroundTask.Start(window, "Copy", task => Task.Delay(Timeout.Infinite, task.CancellationToken)));
        app.Run(window.RequestClose);
        Assert.Contains("Copy", app.GetTree());
        Assert.DoesNotContain("Rename", app.GetTree());
        app.Run(window.Close);
        Assert.IsFalse(rename.CancellationToken.IsCancellationRequested);
        app.Run(end.SetResult);
        app.WaitUntil(() => app.Application.BackgroundTasks.Count == 0);
        Assert.AreEqual(BackgroundTaskState.Done, rename.State);
    }

    [TestMethod]
    public void TheErrorOfWorkBegunAtTheEnd_IsInTheListOfAnotherWindow()
    {
        using var app = TestApplication.Show(new TaskList());
        var end = new TaskCompletionSource();
        _ = CloseWithWork(app, _ => end.Task);
        Assert.Contains("Rename", app.GetTree());
        app.Run(() => end.SetException(new IOException("The disk is full.")));
        app.WaitUntil(() => app.FindAll<TextBlock>().Any(static text => text.Visual.Text == "The disk is full."));

        // Who does not see the text hears it.
        Assert.AreEqual("The disk is full.", app.Find(Role.ListItem, "Rename").Error);

        // Nobody can start it again without its window.
        Assert.IsFalse(app.Exists(Role.Button, "Try again"));
        app.FindAll(Role.Button).Single(static button => button.Name == "Close").Click();
        Assert.DoesNotContain("Rename", app.GetTree());
    }

    [TestMethod]
    public void AnOldQuestion_IsNotAskedInTheWindowOpenedAgain()
    {
        using var app = TestApplication.Show("Text");
        var end = new TaskCompletionSource();
        var window = new Window("Other") { Width = 600, Height = 400, Content = new TextBlock("Old") };
        app.Run(() => app.Application.Show(window));
        app.Run(() => BackgroundTask.Start(window, "Old work", _ => end.Task));
        var old = app.Application.BackgroundTasks.Single();
        app.Run(window.RequestClose);
        app.Find(Role.Button, "Stop and close").Click();
        app.WaitUntil(() => old.CancellationToken.IsCancellationRequested);
        app.Run(() =>
        {
            window.Close();
            window.Content = new TextBlock("New");
            app.Application.Show(window);
            BackgroundTask.Start(window, "New work", static task => Task.Delay(Timeout.Infinite, task.CancellationToken));
        });
        app.Run(end.SetResult);
        app.WaitUntil(() => old.Completion.IsCompleted);
        app.Advance(TimeSpan.FromMilliseconds(100));
        Assert.IsFalse(app.Exists(Role.Dialog), app.GetTree());
    }

    [TestMethod]
    public void AWindowThatIsReplacedByNewCode_IsNotKeptByItsWork()
    {
        using var app = new TestApplication(static () => new Window("Test") { Content = new Leaving(static _ => Task.CompletedTask) });
        var window = Replace(app);
        app.WaitUntil(() => app.Application.BackgroundTasks.Count == 0);
        app.ExpectCollected(window);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference Replace(TestApplication app)
    {
        // The test application itself keeps its first window.
        app.Run(() => Assert.IsTrue(HotReload.Reload(app.Application)));
        var window = app.Application.Windows[0];
        app.Run(() => Assert.IsTrue(HotReload.Reload(app.Application)));
        Assert.AreNotSame(window, app.Application.Windows[0]);
        return new WeakReference(window);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference FailToOpen(TestApplication app)
    {
        var window = new Window("Other") { Content = new Leaving(static _ => Task.CompletedTask) { Fails = true } };
        app.Run(() => Assert.ThrowsExactly<FormatException>(() => app.Application.Show(window)));
        return new WeakReference(window);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CloseWithWork(TestApplication app, Func<BackgroundTask, Task> work)
    {
        var window = new Window("Other") { Width = 200, Height = 100, Content = new Leaving(work) };
        app.Run(() => app.Application.Show(window));

        // The window has a task already, as one in which somebody has worked.
        app.Run(() => BackgroundTask.Start(window, "First", static _ => Task.CompletedTask));
        app.Run(window.Close);
        return new WeakReference(window);
    }

    private sealed class Leaving(Func<BackgroundTask, Task> work) : Component
    {
        public bool Fails { get; init; }

        protected override Visual Build() => new TextBlock("Name");

        protected override void OnAttached()
        {
            base.OnAttached();
            if (Fails)
            {
                throw new FormatException("It cannot open.");
            }
        }

        protected override void OnDetached()
        {
            BackgroundTask.Start(this, "Rename", work);
            base.OnDetached();
        }
    }
}

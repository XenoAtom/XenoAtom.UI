// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Controls;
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
        protected override Visual Build() => new TextBlock("Name");

        protected override void OnDetached()
        {
            BackgroundTask.Start(this, "Rename", work);
            base.OnDetached();
        }
    }
}

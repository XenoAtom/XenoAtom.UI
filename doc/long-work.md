# Long work

<!-- given:
FileList files = null!;
Task CopyAsync(FileGrant file, CancellationToken cancellationToken) => Task.CompletedTask;
TestApplication app = null!;
BackgroundTask copy = null!;
-->

A copy of 300 files takes a minute. The window goes on meanwhile, and the user sees how far the copy is and can stop it. `BackgroundTask` does this.

<!-- in: abstract class FilesView : Component -->
```csharp
var copy = BackgroundTask.Start(this, "Copy 300 files", async task =>
{
    for (var i = 0; i < files.Count; i++)
    {
        task.Report(i, files.Count, files[i].Name);
        await CopyAsync(files[i], task.CancellationToken);
    }
});
```

The first argument is the window, or a visual in it. The work belongs to the window and goes on when the visual goes away.

## The work

- **It begins on a thread of its own,** and goes on in the pool after an `await`. So a loop that never waits is fine, and the work touches no visual. What a visual shows comes from a [`LiveState`](live-values.md), or after `await copy.Completion`.
- **`Report`** says how far it is, from any thread and as often as you like. The app hears of it once in a frame. `Report(double.NaN)` says that nobody knows.
- **Give `CancellationToken` to all that you call.** The user cancels with it, and so does a window that closes.
- **An exception** is the error that the user reads. Its message has to make sense to them.

`Completion` ends with the state, `Done`, `Canceled` or `Failed`, and never throws. `Error` has the exception. `State`, `Progress`, `Detail` and `TimeLeft` are values for the UI thread, and a function that reads them follows them. `TimeLeft` comes from the last ten seconds, and is `null` in the first two.

## What the user sees

- **A message in the corner of the window,** after one second. Shorter work shows nothing. It has the name, a bar, the detail, the time that is left and "Cancel".
- **After the end** the message says so and goes by itself. That of canceled work goes at once.
- **An error stays,** with "Try again", which starts the same work once more. It comes back when the user has closed the message before.
- **`TaskList`** shows all work of the app, for a panel or a page. While one is in a window, there are no messages. What has ended stays in it until the user takes it out.
- **The button of the window in the task bar** shows how far its work is, on Windows, and on Linux with a desktop that knows `com.canonical.Unity.LauncherEntry`. On macOS it shows nothing.

A screen reader says the beginning and the end, and not each step.

## When the window closes

The window asks whether to stop the work or to keep the window open. The question goes when the work ends meanwhile, and the window closes. When the work fails meanwhile, the window stays, because the user has to read the error.

After "Stop and close" the window waits for the work, at most five seconds. `Window.Close` does not ask: it cancels the work and closes at once.

Work that begins while the window closes, for example in `OnDetached`, goes on to its end, and nobody asks about it. Its error is in a `TaskList` of another window. Without one no message shows it, and your app has to look at `Completion`.

At the end of the app, nobody is asked. All work is canceled, and `Application.Run` waits for it, at most five seconds. So work that must not be cut in the middle, such as writing a file, writes another file first and takes its name at the end. The app does not wait again for work whose window has done so already. `Completion` ends in each case, when the work does.

`Application.BackgroundTasks` has all work that has not ended, and what a `TaskList` still shows.

## In a test

The message comes with the clock of the test, and the work runs on real threads. So end it with a `TaskCompletionSource`, and wait for what you mean:

```csharp
var end = new TaskCompletionSource();
app.Run(() => copy = BackgroundTask.Start(app.Window, "Copy", _ => end.Task));
app.Advance(TimeSpan.FromSeconds(1.1));
app.Find(Role.ProgressBar, "Copy");                    // Fails when there is none
end.SetResult();
app.WaitUntil(() => copy.State == BackgroundTaskState.Done);
```

`app.FindWindow("Editor").Progress` has what the task bar shows.

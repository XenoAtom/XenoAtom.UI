# Async work, threads, errors

Your code and all state belong to the UI thread. Windows scroll, move and draw on threads of their own, so they stay smooth, but input waits while your handler runs: keep handlers below some milliseconds.

| You have | Use |
| :--- | :--- |
| A method that returns a `Task` | `await` in the handler. It comes back to the UI thread |
| A long calculation | `await Task.Run(() => Analyze(input))`. Values in, result out, no state in it |
| A page that shows something that loads | `AsyncState<T>` |
| Work with progress and Cancel | `BackgroundTask.Start` |
| A call from another thread | `dispatcher.Post(() => …)` |
| Values many times per second from another thread | `LiveState<T>`, skill `xenoatom-ui-data` |

## Load

```csharp
var report = new AsyncState<Report>(static cancel => Reports.LoadAsync("sales.csv", cancel));
window.Closed += (_, _) => report.Dispose();          // a load does not stop by itself
window.Content = new VStack(
    new ComputedVisual(() => report.Value switch
    {
        Loading => new Spinner(),
        Exception error => new TextBlock(error.Message).Color(ThemeColor.FaultInk),
        Report loaded => new TextBlock(loaded.Title),
    }),
    new Button("Reload").Click(report.Reload).IsEnabled(() => !report.IsLoading)).Spacing(12);
```

It starts when something first reads it. `Reload` cancels a running load, and keeps the old result until the new one is there. The function may read state: read it before the first `await`.

## An action

```csharp
var problem = new State<string>("");
var save = new Command("Save", async () =>
{
    try
    {
        await WriteAsync();
        problem.Value = "";
    }
    catch (Exception error) when (error is IOException or UnauthorizedAccessException)
    {
        problem.Value = $"Not saved. {error.Message}";
    }
});
new HStack(new Button(save), new TextBlock(() => problem.Value).Color(ThemeColor.FaultInk)).Spacing(8);
```

A command with a `Task` is off while it runs. With `.Click(async () => …)` you have to turn the button off yourself.

## Work with progress

```csharp
var copy = BackgroundTask.Start(window, "Copy photos", async task =>
{
    for (var i = 0; i < photos.Length; i++)
    {
        task.Report(i, photos.Length, photos[i]);             // or task.Report(double.NaN): unknown
        await CopyAsync(photos[i], task.CancellationToken);
    }
});
if (await copy.Completion == BackgroundTaskState.Done)        // never throws
{
    ShowPhotos();
}
```

- The function runs on another thread: no state, no visuals in it.
- After a second, a message with progress, time left and Cancel appears by itself. A failure stays there with "Try again". Build none of it. `new TaskList()` shows all work in a page instead.
- When the window closes, it asks, and waits up to five seconds. So write to a second file and rename it.

## From another thread

```csharp
var dispatcher = Application.Current.Dispatcher;      // take it on the UI thread
watcher.Changed += (_, _) => dispatcher.Post(() => changes.Value++);
window.Closed += (_, _) => watcher.Dispose();         // Post throws after the end of the app
```

Setting a `State<T>` on a wrong thread throws, with the name of the value.

## Exceptions

| Where | What happens |
| :--- | :--- |
| In a handler, command or function, not caught | `Application.Current.Failed` gets it, and the app goes on. Without a handler there, the app ends |
| While something in a `Component` is built, laid out or drawn | The component shows the error in its place, `Failed` gets it too, the app goes on |
| In a task that nobody awaits | It is lost. Await it, or use `BackgroundTask` |
| In `AsyncState<T>` | It is the value |

Set `Failed` once, where the first window is built: log it and show a `Toast`. Catch the errors that you expect where they happen, and say what did not work and what the user can do.

More: <https://xenoatom.github.io/ui/docs/threads.md>, <https://xenoatom.github.io/ui/docs/long-work.md>, <https://xenoatom.github.io/ui/docs/errors.md>

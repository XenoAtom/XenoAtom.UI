---
title: Async and background threads
---

# Async and background threads

Use `await` in a handler. When the work is done, you are back on the UI thread and can set your values.

<!-- given:
sealed record Report(string Title, int Lines);
static class Reports { public static Task<Report> LoadAsync(string path, CancellationToken cancel = default) => Task.FromResult(new Report(path, 1)); }
Report Analyze(string path) => new(path, 1);
Window window = null!;
-->

```csharp
var status = new State<string>("No report");
var isBusy = new State<bool>(false);

var open = new Button("Open").IsEnabled(() => !isBusy.Value);
open.Clicked += async (_, _) =>
{
    isBusy.Value = true;
    try
    {
        var report = await Reports.LoadAsync("sales.csv");
        status.Value = $"{report.Title}, {report.Lines} lines";
    }
    finally
    {
        isBusy.Value = false;
    }
};
```

The window stays responsive while the file loads, and the button is off until it is done.

## Which way do I use?

| You have | Use |
| :--- | :--- |
| A method that returns a `Task` | `await` |
| A long calculation | `await Task.Run(…)` |
| A page that shows something that has to load | `AsyncState<T>` |
| A value that another thread writes often | `LiveState<T>` |
| Code of another thread that has to change the window | `Dispatcher.Post` |
| Work with progress that the user can stop | [`BackgroundTask`](long-work.md) |

## A long calculation

An `await` alone does not move your own code to another thread. `Task.Run` does:

```csharp
var result = new State<string>("");
var analyze = new Button("Analyze");
analyze.Clicked += async (_, _) =>
{
    var report = await Task.Run(() => Analyze("sales.csv"));
    result.Value = report.Title;
};
```

Pass values into the function, and return the result. Do not read or set a `State<T>` in it, because it belongs to the UI thread.

## A page that loads

`AsyncState<T>` starts to load when something reads it for the first time. Its value is `Loading`, the result, or an exception:

```csharp
var report = new AsyncState<Report>(
    static cancel => Reports.LoadAsync("sales.csv", cancel));

var page = new VStack(
    new ComputedVisual(() => report.Value switch
    {
        Loading => new Spinner(),
        Exception error => new TextBlock(error.Message).Color(ThemeColor.FaultInk),
        Report loaded => new TextBlock($"{loaded.Title}, {loaded.Lines} lines"),
    }),
    new Button("Reload").Click(report.Reload).IsEnabled(() => !report.IsLoading))
    .Spacing(12);
```

![The text sales.csv, 1204 lines, and a Reload button](../img/shots/threads-light.webp)

`Reload` keeps the old result on the screen until the new one is there. If a load is already running, it is canceled.

The load does not stop when the page is closed. Stop it yourself:

<!-- given:
AsyncState<Report> loading = null!;
-->

```csharp
window.Closed += (_, _) => loading.Dispose();
```

## From a thread of your own

A library may call you on its own thread. Then post to the UI thread:

```csharp
var dispatcher = Application.Current.Dispatcher;
var changes = new State<int>(0);

var watcher = new FileSystemWatcher(Path.GetTempPath());
watcher.Changed += (_, _) => dispatcher.Post(() => changes.Value++);
watcher.EnableRaisingEvents = true;
window.Closed += (_, _) => watcher.Dispose();
```

Read `Application.Current` on the UI thread and keep the dispatcher, as here. Stop the watcher together with the window: after the end of the app, `Post` throws.

For values that arrive many times per second, use a [`LiveState<T>`](live-values.md). It only shows the latest value, so a fast sender cannot flood your app.

## Two mistakes

- **`.Result` or `.Wait()` on the UI thread.** The task wants to come back to the UI thread, which is waiting for the task. Neither goes on. Use `await`.
- **`ConfigureAwait(false)` in a handler.** After it, you are on another thread, and setting a value throws. Use it in libraries, not in the code of your window.

## Next step

If the work takes more than a second or two, [show its progress](long-work.md).

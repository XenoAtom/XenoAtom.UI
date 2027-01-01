---
title: Progress and cancellation
---

# Progress and cancellation

`BackgroundTask` runs your work on another thread, shows how far it is, and lets the user stop it.

<!-- given:
string[] photos = ["beach.jpg", "forest.jpg"];
Task CopyAsync(string file, CancellationToken cancel) => Task.CompletedTask;
Visual view = new TextBlock("Photos");
BackgroundTask copy = null!;
void ShowPhotos() { }
-->

```csharp
var copy = BackgroundTask.Start(view, "Copy photos", async task =>
{
    for (var i = 0; i < photos.Length; i++)
    {
        task.Report(i, photos.Length, photos[i]);
        await CopyAsync(photos[i], task.CancellationToken);
    }
});
```

![A message in the corner: Copy photos, a progress bar, the name of the file, the time left and Cancel](../img/shots/long-work-light.webp)

You do not build any of this. After one second, a message appears in the corner of the window, with the progress, the time left and a "Cancel" button. If the work is shorter, the user sees nothing.

The app's button in the task bar shows the progress too, on Windows and on some Linux desktops. On macOS, the Dock shows nothing.

The first argument is a window, or a visual in it. The work belongs to that window.

## In the work

- **It runs on another thread**, so do not touch visuals or values in it.
- **`Report`** can be called as often as you like. If you do not know how far it is, call `task.Report(double.NaN)`.
- **Pass on `CancellationToken`** to everything you call. In a loop without an `await`, call `task.CancellationToken.ThrowIfCancellationRequested()`. Otherwise "Cancel" has no effect.

## When it is done

```csharp
switch (await copy.Completion)
{
    case BackgroundTaskState.Done:
        ShowPhotos();
        break;
    case BackgroundTaskState.Failed:
        Console.Error.WriteLine(copy.Error);
        break;
}
```

`Completion` never throws. If the work fails, the message stays with the text of the exception and a "Try again" button. So write exceptions that a user can understand.

## All work in one place

```csharp
var tasks = new TaskList();
```

![A list of two tasks: one with a progress bar, one that is done](../img/shots/long-work-list-light.webp)

A `TaskList` shows all the work of the app, for a side bar or a page. While one is in a window, the messages in the corner do not appear.

To show the progress somewhere else, read it in a function:

```csharp
var bar = new ProgressBar { Name = "Copy photos" }.Value(() => copy.Progress);
```

## When the user closes the window

The window asks whether to stop the work or to stay open. If the user stops it, the window waits for the work to end, for at most five seconds.

When the app ends, nobody is asked: the work is canceled, and the app waits up to five seconds for it. So never leave a file half written. Write to a second file, and rename it at the end.

## Without the message

Sometimes a small spinner beside a button is enough. Then use [`await` with a value of your own](threads.md) instead of a `BackgroundTask`.

## Next step

Files are missing and servers do not answer. See [what happens when something fails](errors.md).

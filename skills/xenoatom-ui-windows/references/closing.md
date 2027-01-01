# Closing and unsaved work

```csharp
window.Closing += async e =>
{
    if (!isChanged.Value)
    {
        return;
    }

    var answer = await Dialog.AskAsync(window, "Save the changes?", "They are lost otherwise.",
        DialogButton.Save, DialogButton.Discard, DialogButton.Cancel);
    e.IsCanceled = answer == DialogButton.Cancel
        || (answer == DialogButton.Save && !await TrySaveAsync());
};
window.Closed += (_, _) => timer.Stop();
```

- `TrySaveAsync` returns `false` when saving fails or the user cancels the file dialog, and shows why. It catches its exceptions: one that leaves `Closing` goes to `Application.Failed`, and the window stays open. Without a handler there the app ends.
- `Closing` is a `Func<WindowClosingEvent, ValueTask>`: an `async` lambda, or `return ValueTask.CompletedTask`.
- `e.Reason` is `User`, `Dismissed` or `System` (the computer shuts down).
- `Closed` always comes, and it is too late to save there.

| Call | Raises `Closing` |
| :--- | :--- |
| The user closes, Alt+F4, ⌘Q, `window.RequestClose()` | Yes |
| `window.Close()` | No |
| `Application.Current.Shutdown()` | No. All windows close |
| `tab.RequestClose()`, the user closes a tab or pane | `Closing` of the tab or the `DockView` |
| The window closes with tabs or panes in it | Only that of the window: ask there for all documents |

Quit, with the question of each window:

```csharp
new Command("Quit", () =>
{
    foreach (var open in Application.Current.Windows.ToArray())
    {
        open.RequestClose();
    }
})
{
    Gesture = KeyGesture.Primary(Key.Q),
};
```

Running work: a `BackgroundTask` of the window asks by itself whether to stop. Save at each change, and there is no question at all: skill `xenoatom-ui`, app data.

A test closes as the user does: `app.RequestClose()`.

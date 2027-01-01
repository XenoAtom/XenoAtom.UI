---
name: xenoatom-ui-windows
description: Work with windows in a XenoAtom.UI app, such as more windows, dialogs, toasts, popups, tooltips, asking before closing with unsaved work, title bar with tabs or search, docking like an IDE, windows inside a window, full screen, tray-like tools, differences of Windows, macOS, X11 and Wayland.
---

# Windows in XenoAtom.UI

The basics (state, layout, commands) are in the skill `xenoatom-ui`.

| You want to | Use |
| :--- | :--- |
| Ask a question with a few buttons | `await Dialog.AskAsync(owner, question, buttons)` |
| Ask for some values | `new Dialog(title, form, buttons).ShowAsync(owner)` |
| Say that something is done, offer Undo | `Toast.Show(visual, text, command)` |
| Show controls beside a button | `Popup` |
| Explain a control | `.Tooltip("…")` |
| Open a document or tool in its own window | `Application.Current.Show(new Window(…))` |
| Keep windows inside the main window | `WindowArea` |
| Let the user arrange documents and tools | `DockView` |

```csharp
var answer = await Dialog.AskAsync(window, "Save the changes?",
    DialogButton.Save, DialogButton.Discard, DialogButton.Cancel);
if (answer == DialogButton.Save)
{
    await SaveAsync();
}
```

## Rules that are broken most often

1. **The title bar is there by itself,** with the title and the buttons of the window, and in its `Height`. Put controls into it with `window.TitleBar = new TitleBar { Content = … }`. Never build one in the content.
2. **The first window is returned to `Application.Run`.** All others: `Application.Current.Show(window)`. The app ends with the last one.
3. **Nothing blocks.** A dialog and `ShowAsync` are awaited.
4. **`Closing` asks, `Closed` cleans up.** To keep a window open, set `e.IsCanceled = true`, also after an `await`, and also when saving fails.
5. **`RequestClose()` raises `Closing`.** `Close()` and `Application.Shutdown()` do not, and lose unsaved work.
6. **Position:** code neither knows nor sets where a window is on the screen. `PlacementKey` brings it back.
7. **Stop timers, loads and watchers in `Closed`.**
8. **Undo instead of a question:** do it and offer Undo in a toast. Ask only for what cannot be undone.
9. **The first argument of `Dialog`, `Toast` and `FileDialog`** is a window, or any visual in it.

## References

| You want to | Read |
| :--- | :--- |
| Create, show, size, full screen, tool windows, no frame, several windows | [windows](references/windows.md) |
| Ask before closing, unsaved work, quit | [closing](references/closing.md) |
| Dialogs, forms in them, toasts, popups, tooltips | [dialogs](references/dialogs.md) |
| Controls, tabs or a menu in the title bar | [title-bar](references/title-bar.md) |
| Windows inside a window | [window-area](references/window-area.md) |
| Documents with tools around them | [docking](references/docking.md) |
| Save layouts, floating panes, badges | [docking-layouts](references/docking-layouts.md) |
| What differs on Windows, macOS, X11, Wayland | [platforms](references/platforms.md) |
| A whole editor: documents, tools, save, close | [example-documents](references/example-documents.md) |

Other skills: `xenoatom-ui-publish` for icon, signature and packages, `xenoatom-ui-design` for the look of a window.

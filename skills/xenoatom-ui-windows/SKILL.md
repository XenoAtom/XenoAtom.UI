---
name: xenoatom-ui-windows
description: Works with windows in apps with XenoAtom.UI (Window, Dialog, Toast, Popup, TitleBar, DockView, WindowArea). Use for a second window, questions and forms in dialogs, tooltips, asking before closing with unsaved work, tabs or search in the title bar, docking as in an IDE, full screen, and differences of Windows, macOS, X11 and Wayland. Menus are in xenoatom-ui.
---

# Windows in XenoAtom.UI

The basics (state, layout, commands) are in the skill `xenoatom-ui`.

```csharp
var answer = await Dialog.AskAsync(window, "Save the changes?",
    DialogButton.Save, DialogButton.Discard, DialogButton.Cancel);
if (answer == DialogButton.Save)
{
    await SaveAsync();
}
```

## Which one

| To | Use |
| :--- | :--- |
| Ask a question with a few buttons | `await Dialog.AskAsync(owner, question, buttons)` |
| Ask for some values | `new Dialog(title, form, buttons).ShowAsync(owner)` |
| Say that something is done, offer Undo | `Toast.Show(visual, text, command)` |
| Show controls beside a button | `Popup` |
| Explain a control | `.Tooltip("…")` |
| Open a document or tool in its own window | `Application.Current.Show(new Window(…))` |
| Keep windows inside the main window | `WindowArea` |
| Let the user arrange documents and tools | `DockView` |

## What goes wrong most often

- **The title bar is there by itself,** with the title and the buttons of the window, and in its `Height`. Put controls into it with `window.TitleBar = new TitleBar { Content = … }`. Never build one in the content.
- **The first window is returned to `Application.Run`.** All others: `Application.Current.Show(window)`. The app ends with the last one.
- **Nothing blocks.** A dialog and `ShowAsync` are awaited.
- **`Closing` asks, `Closed` cleans up.** To keep a window open, set `e.IsCanceled = true`, also after an `await`, and also when saving fails.
- **`RequestClose()` raises `Closing`.** `Close()` and `Application.Shutdown()` do not, and lose unsaved work.
- **Position:** code neither knows nor sets where a window is on the screen. `PlacementKey` brings it back.
- **Stop timers, loads and watchers in `Closed`.**
- **Undo instead of a question:** do it and offer Undo in a toast. Ask only for what cannot be undone.
- **The first argument of `Dialog`, `Toast` and `FileDialog`** is a window, or any visual in it.

`samples/` beside this file has views that compile, one in each file: `Create()` returns the `Visual`. The reference of a topic names its samples. Their fixed `Height` is for a page of the gallery: leave it out.

## You want to

| To | Read |
| :--- | :--- |
| Create, show, size, full screen, tool windows, no frame, several windows | [references/windows.md](references/windows.md) |
| Ask before closing, unsaved work, quit | [references/closing.md](references/closing.md) |
| Dialogs, forms in them, toasts, popups, tooltips | [references/dialogs.md](references/dialogs.md) |
| Controls, tabs or a menu in the title bar | [references/title-bar.md](references/title-bar.md) |
| Windows inside a window | [references/window-area.md](references/window-area.md) |
| Documents with tools around them | [references/docking.md](references/docking.md) |
| Save layouts, floating panes, badges | [references/docking-layouts.md](references/docking-layouts.md) |
| What differs on Windows, macOS, X11, Wayland | [references/platforms.md](references/platforms.md) |
| A whole editor: documents, tools, save, close | [references/example-documents.md](references/example-documents.md) |

Other skills: `xenoatom-ui-publish` for icon, signature and packages, `xenoatom-ui-design` for the look of a window.

---
title: Commands and shortcuts
---

# Commands and shortcuts

A `Command` is something your app can do. Create it once, then use it in a button, a menu and a shortcut.

<!-- given:
Task SaveAsync() => Task.CompletedTask;
Task ExportAsync(CancellationToken cancel) => Task.CompletedTask;
State<bool> isChanged = new(true);
Window window = null!;
Visual editor = new TextBlock("Editor");
-->

```csharp
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

var save = new Command("Save", SaveAsync)
{
    Icon = Icons.Save,
    Gesture = KeyGesture.Primary(Key.S),
    Description = "Write all changes to the disk",
    CanExecute = () => isChanged.Value,
};

window.Commands.Add(save);          // the shortcut works in this window
var button = new Button(save);      // the icon, the text and a tooltip
var item = new MenuItem(save);      // the icon, the text and the keys
```

![A Save button with its tooltip, which shows the description and the keys](../img/shots/commands-light.webp)

When nothing has changed, the button, the menu item and the shortcut are off, all together. `CanExecute` runs again when a value it has read changes.

> [!IMPORTANT]
> The keys only work once the command is in `Commands`. A button or a menu item just shows them.

## Keys

`KeyGesture.Primary` is <kbd>Ctrl</kbd> on Windows and Linux, and <kbd>⌘</kbd> on a Mac:

| Code | Windows and Linux | Mac |
| :--- | :--- | :--- |
| `KeyGesture.Primary(Key.S)` | <kbd>Ctrl</kbd>+<kbd>S</kbd> | <kbd>⌘S</kbd> |
| `KeyGesture.Primary(Key.S, KeyModifiers.Shift)` | <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>S</kbd> | <kbd>⇧⌘S</kbd> |
| `KeyGesture.Primary(Key.K).Then(new(Key.S))` | <kbd>Ctrl</kbd>+<kbd>K</kbd>, then <kbd>S</kbd> | <kbd>⌘K</kbd>, then <kbd>S</kbd> |

## Where a shortcut works

Every visual has `Commands`. When a key is pressed, the visual with the focus is asked first, then those around it, then the window, then the app:

```csharp
editor.Commands.Add(new Command("Comment the line", () => { })
{
    Gesture = KeyGesture.Primary(Key.Slash),
});
Application.Current.Commands.Add(new Command("Quit", window.RequestClose)
{
    Gesture = KeyGesture.Primary(Key.Q),
});
```

So the same keys can do different things in an editor and in a list. Behind an open dialog, no shortcut works.

> [!WARNING]
> `Application.Shutdown` closes all windows without asking, so [`Closing`](windows.md#before-and-after-closing) is not raised and unsaved work is lost. `RequestClose` on the window asks first.

## Commands that take a while

If the function returns a `Task`, the command is off until the task ends. So nobody can start it twice:

```csharp
var export = new Command("Export", context => ExportAsync(context.CancellationToken));

var start = new Button(export);
var cancel = new Button("Cancel").IsVisible(() => export.IsRunning).Click(export.Cancel);
```

If the task throws, `Application.Failed` gets the exception.

## On and off

A command can show a check mark, such as for a view option:

```csharp
var hasDetails = new State<bool>(false);
var details = new Command("Show details", () => hasDetails.Value = !hasDetails.Value)
{
    CheckedWhen = () => hasDetails.Value,
};
```

## Next step

Put your commands into [menus](menus.md), and let the user find them all in a palette.

---
title: Windows
---

# Windows

A `Window` is a visual like any other. Create one and show it.

<!-- given:
Task<bool> AskToSaveAsync() => Task.FromResult(true);
Window main = null!, editor = null!;
UITimer clock = new(TimeSpan.FromSeconds(1), static () => { });
Window CreateWindow() => new("Letters");
-->

```csharp
var letter = new Window("Dear Ada")
{
    Width = 480,
    Height = 360,
    MinWidth = 320,
    MinHeight = 200,
    Content = new TextArea { Name = "Letter" }.Stretch(),
};
Application.Current.Show(letter);
```

A text area has a size of its own. `Stretch()` lets it fill the window.

Use `Show` for every window except the first. Your function returns that one to `Application.Run`, which opens it. The app ends when the last window is closed.

## Size and place

- **`Width` and `Height`** are the size when the window opens. The user can change it, down to `MinWidth` and `MinHeight`.
- **`SizeToContent`** makes the window as large as its content, which fits a dialog.
- **`PlacementKey`** remembers the size and the place. The window opens where it was closed, if the system allows it and that display is still there.

```csharp
var editor = new Window("Letter") { Width = 640, Height = 480, PlacementKey = "editor" };
```

`PlacementKey` needs an id for your app, so that it has a [folder](app-data.md) to store this in:

```csharp
var info = new ApplicationInfo { AppId = "com.example.letters", Name = "Letters" };
Application.Run(Desktop.Default, info, CreateWindow);
```

Your code never learns where a window is on the screen, and cannot set it. Some systems do not allow this, so the framework does not promise it.

## Get an answer from a window

`ShowAsync` opens a window and waits until it is closed. A local variable holds the answer:

```csharp
int? copies = null;
var number = new State<int>(1);
var box = new NumberBox<int>(number) { Name = "Copies", Minimum = 1 };

var print = new Window("Print") { Owner = main, IsModal = true, SizeToContent = true };
print.Content = new VStack(
    box,
    new Button("Print").Primary().IsEnabled(() => box.Error is null).Click(() =>
    {
        copies = number.Value;
        print.Close();
    })).Spacing(12).Padding(16);

await Application.Current.ShowAsync(print);
```

![A small window with a number field and a Print button](../img/shots/windows-light.webp)

- **`Error`** says that the field shows something that is no valid number. `number` still has the last valid one then, so the button is off.
- **`Owner`** keeps the window above another one. It closes together with its owner.
- **`IsModal`** blocks the owner while the window is open.

For a question with a few buttons, a `Dialog` is less work.

## Before and after closing

```csharp
editor.Closing += async e => e.IsCanceled = !await AskToSaveAsync();
editor.Closed += (_, _) => clock.Stop();
```

`Closing` can keep the window open, even after an `await`. Its handler returns a `ValueTask`: write `async`, as here, or return `ValueTask.CompletedTask`. `AskToSaveAsync` is your code: it returns `false` if the user cancels, and also if saving fails. [Ask before closing](recipes.md#ask-before-closing) has it in full.

`Closed` is always raised, so use it for cleanup. It is too late to save there: if that fails, the text is gone.

`Close()` closes a window without asking. `RequestClose()` raises `Closing` first, as when the user closes it.

## The state of a window

`State` says whether a window is active, hidden, maximized or full screen. Minimized counts as hidden. A function can read it, and your code can minimize, maximize or restore the window:

```csharp
var isFull = new Button("Full screen").Click(() => main.State = WindowState.FullScreen);
```

A hidden window does no work. Its values still change, but nothing is laid out or drawn until it is visible again.

## Next step

[Tool windows, notes and windows inside a window](more-windows.md) covers the special kinds. [The title bar](title-bar.md) shows how to put controls into it.

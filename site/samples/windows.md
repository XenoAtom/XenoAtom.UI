---
title: "Windows"
layout: sample
---
## What to try

- Open *A question*. The first window waits until you answer. Press *More*, and the window grows.
- Open *A tool* and *Above this one*, and click into the first window. Both stay above it.
- Open *A note*, and drag it at its paper.
- Move the window to the edge of the display, and open *Menu*. It finds room.
- Close the app and start it again. The window is where it was, on systems that allow it.

## A question that you can wait for

`Owner` and `IsModal` make a dialog from a window, and `SizeToContent` makes it as large as what is in it. `ShowAsync` ends when it closes:

<!-- file: samples/Windows/Question.cs -->
```csharp
var window = new Window("A question")
{
    Owner = owner, IsModal = true, SizeToContent = true
};
```

<!-- file: samples/Windows/Question.cs -->
```csharp
await Application.Current.ShowAsync(window);
return answer;
```

For a plain question, [a dialog](../docs/dialogs.md) needs less code.

## A window that asks before it closes

The handler can wait for an answer before the window goes:

<!-- file: samples/Windows/MainWindow.cs -->
```csharp
window.Closing += async e => e.IsCanceled = !await Question.AskAsync(window);
```

## A window without a frame

The note has no title and no border. Its content moves it, and its round corners let you see what is behind:

<!-- file: samples/Windows/MainWindow.cs -->
```csharp
var window = new Window("A note")
{
    Width = 260, Height = 150, FrameKind = WindowFrameKind.None, TitleBar = null,
    IsMovedByContent = true, IsTransparent = true
};
```

## More on the title bar

The title bar is a control like others. It can have an icon, a second text and your own content:

<!-- file: samples/Windows/OwnTitle.cs -->
```csharp
TitleBar = new TitleBar
{
    Icon = new Icon(Icons.Star), Subtitle = "Sample", Content = menuButton
},
```

## Read more

- [Windows](../docs/windows.md)
- [Tool windows and child windows](../docs/more-windows.md)
- [Title bar](../docs/title-bar.md)

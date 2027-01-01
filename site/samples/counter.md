---
title: "Counter"
layout: sample
---
## The whole window

A value, a text that shows it, and a button that changes it:

<!-- file: samples/Counter/MainWindow.cs -->
```csharp
public static Window Create()
{
    var count = new State<int>(0);
    return new Window("Counter")
    {
        Width = 320,
        Height = 160,
        Content = new VStack(
            new TextBlock(() => $"Clicked {count.Value} times"),
            new Button("Click").Primary().Click(() => count.Value++))
            .Spacing(12).Padding(16),
    };
}
```

- **`State<int>`** keeps the number, and remembers who has read it.
- **The function of the `TextBlock`** reads it, so it runs again after each click.
- **Nothing else runs.** The window, the button and the layout around the text stay as they are.

## The start of the program

`Application.Run` opens the window and returns when it is closed. `Desktop.Vulkan` draws with the GPU:

<!-- file: samples/Counter/Program.cs -->
```csharp
Application.Run(Desktop.Vulkan, static () =>
```

In a Debug build, the sample also lets [a coding agent](../docs/agents.md) see the app, and <kbd>F12</kbd> shows what each frame costs.

It is also the smallest program to measure. [Publish](../docs/publish.md) has its size as a native app.

## Read more

- [Your first app](../docs/first-app.md)
- [State and data binding](../docs/values.md)
- [Layout](../docs/layout.md)

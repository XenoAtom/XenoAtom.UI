---
title: When something fails
---

# When something fails

Handle the errors you expect where they happen. For all others, listen to `Application.Failed`, or the app ends.

<!-- given:
Window window = null!;
Task SaveAsync() => Task.CompletedTask;
void Log(Exception error) { }
-->

```csharp
var save = new Button("Save");
save.Clicked += async (_, _) =>
{
    try
    {
        await SaveAsync();
        Toast.Show(save, "Saved");
    }
    catch (IOException error)
    {
        Toast.Show(save, $"Not saved. {error.Message}");
    }
};
```

![A Save button, and a message: Not saved. The disk is full.](../img/shots/errors-dark.webp)

Tell the user what did not work, and what they can do. The app keeps running.

## Errors you did not expect

```csharp
Application.Current.Failed += error =>
{
    Log(error);
    Toast.Show(window, "Something went wrong. Your last action may be incomplete.");
};
```

Set it once, in the function that builds your first window.

| | With a handler for `Failed` | Without one |
| :--- | :--- | :--- |
| An exception in an event handler or a command | The handler gets it, and the app goes on | The app ends, and `Application.Run` throws the exception |
| In a function that a visual reads, or while it measures or draws | The same | The same |
| The same, inside a `Component` that you wrote | The component shows the error in its place, and the handler gets it too | The component shows the error, and the app goes on |

> [!IMPORTANT]
> After an unexpected exception, your data may be only half changed. Going on is right for a viewer. For an editor, it can be better to save a copy and end.

## Contain an error

A `Component` keeps an error to itself: only its part of the window shows it, and the rest keeps working. So put parts that can fail, such as a preview or a plug-in, into a component of their own:

```csharp
sealed class Preview(State<string> path) : Component
{
    protected override Visual Build()
        => new TextBlock(() => File.ReadAllText(path.Value));
}
```

![A window in which one part shows an error with a Try again button](../img/shots/errors-component-dark.webp)

In a [test](small-app.md), such an error makes the test fail, so you do not miss it.

## Exceptions that nobody sees

An exception in a task that nobody awaits is lost. This is the same in every .NET app:

```csharp
_ = Task.Run(() => throw new InvalidOperationException());      // nobody hears of it
```

Await the task, or use a [`BackgroundTask`](long-work.md), which shows its error to the user. An [`AsyncState<T>`](threads.md) has the exception as its value.

## Errors of the user

A wrong date in a field is not an exception. [Forms and errors](forms.md) shows how to check what the user types.

## While you develop

The framework warns about mistakes that do not throw, such as two values that change each other forever. The warnings go to the debugger, and in an app from the [template](templates.md) also to the console.

Run with a debugger to stop at the first exception. A wrong thread, for example, throws right where it happens, with the name of the value.

## Next step

Your app now works, also when something goes wrong. To keep it that way, [write a test](testing.md).

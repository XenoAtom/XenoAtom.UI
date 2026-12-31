---
title: Two threads
---

# Two threads

Your code runs on one thread, and the window runs on another. So the window keeps responding while your code is busy.

<!-- given:
Task<string> LoadAsync(string path) => Task.FromResult("");
string Convert(string text) => text;
double ReadLevel() => 0;
-->

```csharp
var status = new State<string>("Ready");
var load = new Button("Load");
load.Clicked += async (_, _) =>
{
    status.Value = "Loading…";
    var text = await LoadAsync("letter.txt");
    status.Value = $"{text.Length} characters";
};
```

"Loading…" appears in the next frame, and the app stays responsive while the file loads. After the `await`, you are back on the right thread, so you can set the value.

## Who does what

| Thread | Its job |
| :--- | :--- |
| **UI thread** | Runs your code: the function that builds the window, event handlers, and functions that read values. It then passes a finished scene, everything there is to draw, to the window thread |
| **Window thread** | Receives system events, draws the scene, scrolls, and runs animations |

You never create them. `Application.Run` starts both and returns when the last window is closed.

## What happens when your code is slow

Say a handler computes something for two seconds without an `await`. Meanwhile:

- **The window still moves, scrolls and animates**, because the window thread does not need your code for that.
- **Clicks and keys wait**, and the values on the screen do not change. Your code receives the clicks when the handler returns.

That is better than a frozen window, but the user still has to wait. So run long calculations on another thread:

```csharp
var result = new State<string>("");
var convert = new Button("Convert");
convert.Clicked += async (_, _) =>
{
    result.Value = await Task.Run(() => Convert("a long text"));
};
```

## The one rule

**Visuals and the values they show belong to the UI thread.** If another thread changes them, it gets an exception right away.

In a handler, `await` is all you need. For code that runs on its own thread, there are two more ways:

```csharp
var message = new State<string>("");
var level = new LiveState<double>(0);
var dispatcher = Application.Current.Dispatcher;

var worker = new Thread(() =>
{
    level.Set(ReadLevel());                               // a value that changes often
    dispatcher.Post(() => message.Value = "Connected");   // code for the UI thread
});
```

- **`LiveState<T>`** can be set from any thread, as often as you like. The app sees the latest value, once per frame.
- **`Post`** runs a function on the UI thread shortly after.

> [!NOTE]
> Call `Application.Run` from the main thread of your program, not after an `await`. macOS only allows windows there.

## Idle means idle

When no value changes and nothing moves, both threads sleep. An app that waits for its user uses no CPU time.

## Next step

[Controls and renderers](control-parts.md) explains where a control gets its look.

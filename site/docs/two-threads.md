---
title: Two threads
---

# Two threads

Your code runs on one thread, and the window on another one. So the window goes on while your code works.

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

"Loading…" is there with the next frame, and the app reacts while the file is read. After the `await` you are on the right thread again, so you can write the value.

## Who does what

| Thread | What it does |
| :--- | :--- |
| **UI thread** | Runs your code: the function that builds the window, handlers, functions that read values. Then it gives a finished picture description, the scene, to the other one |
| **Window thread** | Takes the events of the system, shows the scenes, scrolls, and moves what moves |

You never create them. `Application.Run` starts both and returns when the last window is closed.

## What happens when your code is slow

Say a handler counts for two seconds without an `await`. Meanwhile:

- **The window still moves, scrolls and animates**, because the window thread does this alone.
- **Clicks and keys wait**, and the values on the screen stay as they are. Your code gets the clicks when it has ended.

That is better than a frozen window, but the user still waits. So give long calculations to another thread:

```csharp
var result = new State<string>("");
var convert = new Button("Convert");
convert.Clicked += async (_, _) => result.Value = await Task.Run(() => Convert("a long text"));
```

## The one rule

**Visuals and values belong to the UI thread.** Another thread that touches them gets an exception, and not a wrong picture some days later.

In a handler, `await` is all that you need. Two more ways are for code that runs on another thread by itself:

```csharp
var message = new State<string>("");
var level = new LiveState<double>(0);
var dispatcher = Application.Current.Dispatcher;

var worker = new Thread(() =>
{
    level.Set(ReadLevel());                                   // a value that changes all the time
    dispatcher.Post(() => message.Value = "Connected");       // a piece of code for the UI thread
});
```

- **`LiveState<T>`** can be written from any thread, as often as you like. The app sees the last value, once in each frame.
- **`Post`** runs a function on the UI thread, a moment later.

> [!NOTE]
> Call `Application.Run` from the main thread of your program, and not after an `await`. macOS allows windows only there.

## Nothing runs for nothing

When no value changes and nothing moves, both threads sleep. An app that waits for its user does not use the processor.

## Next step

[Controls and renderers](control-parts.md) explains where the look of a control comes from.

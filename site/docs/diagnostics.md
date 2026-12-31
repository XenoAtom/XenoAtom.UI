---
title: Why is it slow, why did it change
---

# Why is it slow, why did it change

Press a key in your app to see what each frame costs. One line of code turns it on.

```csharp
#if DEBUG
AppInspector.Get(Application.Current).OverlayKey = Key.F12;
#endif
```

![A window with a panel that lists the times of its frames](../img/shots/diagnostics-light.webp)

An app from the [template](templates.md) already has it.

## Read the panel

| Line | What it tells you |
| :--- | :--- |
| `Frame` | How long the window thread needs for a frame |
| `Late` | Frames that missed their time on the display |
| `Update` | How long your code and the layout take |
| `Last` | How many visuals the last update measured and drew again |
| `Delay` | How old an input is when its picture is ready |
| `App` | Whether the app is at rest |

You see `p50`, `p95` and `p99`. A `p99` of 9 ms means that 99 of 100 frames took 9 ms or less. A display with 60 pictures per second has 16.7 ms for each.

Press the key again, and the panel also describes the visual under the pointer: its size, its margin, and the values it reads. A third press hides everything.

## See what is drawn again

Press <kbd>Shift</kbd>+<kbd>F12</kbd>, and use the app. A frame appears around each part that was drawn again, with a counter.

If you type in one field and half of the window lights up, something reads more than it needs. Often it is one of these:

- **A `ComputedVisual` that reads too much.** It creates its content again for each change. Read only what decides [which visual](changing-content.md) to show.
- **A long list in a `ForEach`.** Use a [list control](many-items.md), which only creates the rows you see.
- **A timer that writes a value again and again.** `App` then says "at rest, but woken".

## Why did this change?

```csharp
var changes = AppInspector.Get(Application.Current).Changes;
using var listening = changes.Listen();
// Click the button now
Console.WriteLine(changes);
```

```text
Scene 4 of Window [1], 0.42 ms after the first change
  PointerReleased on Button #go [4]
    State<Int32> "count".Value: 2 → 3
      Measure of TextBlock [3], same size 99 × 18
```

Read it from top to bottom: the click, the value it changed, and what had to run because of it. Give your values a name, and you recognize them here:

```csharp
var count = new State<int>(0) { Name = "count" };
```

If you see `Again:`, something wrote a value during the layout, and the layout had to start over.

## Measure the right thing

- **Use a Release build.** A Debug build is much slower.
- **Slow in `Update`** means your code or the layout. **Slow in `Frame`** means the drawing.
- **For your own code**, use a profiler. The panel only knows the time of the whole update.

## Next step

Some mistakes are found before the app even runs, by the [warnings of the compiler](warnings.md).

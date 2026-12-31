# Diagnostics

<!-- given:
Window window = null!;
FrameLog frames = null!;
-->

Three ways to find out why an app is slow, or does something that it should not: numbers on the screen, a log of what led to a change, and the same numbers for code. All belong to `AppInspector`, which also tells [what is in the app](inspection.md). An app that does not call them does not contain them.

## The numbers on the screen

`ShowOverlay` shows the statistics of a window above everything in it. With `OverlayKey` a key from F1 to F24 does it. The sample `Counter` has it in a debug build:

```csharp
#if DEBUG
AppInspector.Get(Application.Current).OverlayKey = Key.F12;
#endif
```

| Line | Shows |
| :--- | :--- |
| `Frame` | The time of a frame on the window thread as p50, p95 and p99 of the last 2 seconds, with a bar for each of the last frames |
| `Late` | Frames that took longer than the display waits, the step that took the time, and pictures that a motion has missed. It is only there when the interval is known, and then the bars have a line for it |
| `GPU` | How long the GPU took for a frame, as p50, p95 and p99. It works while the window thread goes on, so this is not in `Frame` |
| `Pixels` | How much of the window the last frame that has drawn something has changed, and the draw calls, layers, new glyphs and new shapes. The draw calls can include some for this panel, when the image of the window is an older one. Without a GPU, each shape, image and glyph is a draw call |
| `Delay` | How old the newest input is when the window system gets its picture, which is what a hand feels while it drags something, and the same for the oldest input in the picture. p50 and p95 of the last 2 seconds. Where the driver tells when the display shows a frame, this time is in both, and `display` has it alone |
| `Input` | From the last input that changed something to its picture, step by step |
| `Update` | The time of an update on the UI thread |
| `Last` | What the last update did: rounds of layout, visuals measured, groups recorded |
| `Memory` | Managed memory for each update and for each frame, and garbage collections with their pauses |
| `Caches` | The memory that the renderer keeps for shapes and glyphs, images and layers, for all windows together |
| `Tree` | Visuals, groups and runs of the app, counted when it comes to rest |
| `Panel` | What the last picture of the overlay itself has cost on the UI thread. It is in no other line. To draw the panel is a part of the frames of the app while both change |
| `App` | Whether the app is at rest, and how many frames it has drawn. "At rest, but woken 3 × by code" is an app that does something again and again without a change on the screen |

The second press of the key also shows the innermost visual under the pointer, with a frame around it, its margin in one color and its padding in another. More lines tell its type, `Id` and number, its size and place, its margin and padding, and the values of the app that it reads. One with `(its group)` was read while the group was drawn to which the visual belongs, perhaps by another visual in it. The third press hides both. In code it is `ShowOverlay(window, OverlayContent.Statistics | OverlayContent.Visual)`.

Shift with the key shows the **redraws**, and hides them again: a frame around each group that was recorded since the app was last at rest, with how many times. The frame has a strong color when the group was recorded since the last picture. At rest it stays, so that you can look at it. The pixels that the last frame of the app has changed have a color. In code it is `OverlayContent.Redraws`.

- **It is no part of the app:** it takes no pointer and no focus, and is in no tree and in no picture of `Render`.
- **It does not count itself.** A frame in which only the overlay is new is not in the statistics.
- **It leaves the app alone:** it changes at most four times a second, once more when the app comes to rest, and then nothing runs. The next frame wakes it, also one that something draws which moves without the app, and so does code of the app that runs without a frame. When a visual fails while the overlay asks it, the panel says so and the app goes on.
- **In a popup with a window of its own** are the marks of what is in it. The panel stays in the window of the app.
- **What nobody can measure is left out:** `GPU` without a GPU that tells its time, and `Pixels` with a window system that has no `Meter`.
- **In a small window** it shows less, the most useful lines first.

## Why did this happen?

```csharp
var inspector = AppInspector.Get(Application.Current);
using var listening = inspector.Changes.Listen();
// The user presses a button
Console.WriteLine(inspector.Changes);
```

```text
Scene 4 of Window [1], 0.42 ms after the first change
  PointerReleased on Button #go [4]
    Button #go [4].IsPressed: True → False
      Record of Window [1], 5 visuals
    State<Int32> "count".Value: 2 → 3
      Measure of TextBlock [3], same size 99 × 18
        Arrange of TextBlock [3]
          TextBlock [3].Layout: "Clicked 2 times" → "Clicked 3 times", by the arrange of [3]
```

- **Read it from the scene down:** the input, what its handler has written, and what had to run again because of it. `Explain(node)` has only what led to one visual.
- **`Again:`** is before a run that comes a second time for the same scene, because something later has written a value that it reads. This is a layout that repeats, and the line above tells the value and who has written it.
- **`Record of 59 × Row, 4 visuals each: [10], [11] …`** is one line for visuals of one type that ran one after the other for the same reason and have caused nothing else. `GetEntries` has each of them.
- **`not drawn again`** after a `Record` means that its values were only checked, and the group keeps its picture.
- **Several windows:** a scene has only what led to it. A write that only another window reads is told with the scene of that one.
- **Names help:** `new State<int>(0) { Name = "count" }`.
- **`GetEntries`** has the same as values, for a tool. The log keeps the last 1,000 while somebody listens.
- **Secrets:** the value of a secret visual is not told, and neither is the one of a `State` or an object that it follows or has read, also in the text of another label, before and after the change. All that is read directly while a group with a secret in it is drawn counts too, because nobody knows which visual has read it. Two things are not known, so give a secret to nothing else that shows it: a value that the app copies out of one, and the property of a custom control that a secret in the same group reads only while it is drawn.

## What a frame costs

```csharp
var frames = AppInspector.Get(Application.Current).Frames;
using var listening = frames.Listen();
// Later, on any thread
var last = frames.GetStatistics(window, TimeSpan.FromSeconds(2));
Console.WriteLine($"{last.Frames} frames, 99 of 100 in {last.FrameTime.P99.TotalMilliseconds} ms");
if (last.LastUpdate is { } update)
{
    Console.WriteLine($"measured {update.Measured}, recorded {update.RecordedGroups} of {update.RecordedGroups + update.ReusedGroups} groups");
}
```

- **It runs while somebody listens.** The first `Listen` starts it, and the last `Dispose` ends it. An app at rest draws no frames, and that is right.
- **A scene and a frame are not the same.** The UI thread makes a scene, and the window thread draws it, sometimes more than once. `ReplacedScenes` were never drawn, because a newer one came first.
- **Late frames:** `RefreshInterval`, `LateFrames` and `MissedFrames` are `null` until the window system has told how often the display shows a frame. The log asks for it once, also without motion. `GetLateFrames` tells for each one whether the drawing, the window system or the GPU took the time. `MissedFrames` counts the pictures of the display that a motion needed and did not get, by the times of the display where the window system tells them. What moves slowly does not need each one.
- **`FramesWithoutRows`** counts the frames in which a [list](https://xenoatom.github.io/ui/docs/lists/) was scrolled further than it had rows, because the app was busy or the hand very fast. The list shows the last rows that it has until the next ones are there.
- **What was drawn:** `Drawings` adds up what the renderer did for the frames: pixels, draw calls, layers, new glyphs and new shapes. `LastDrawing` has the newest frame alone. `DrawnPixels` can be more than `ChangedPixels`: a window has two or three images that are shown in turns, and an old one also needs what has changed since it was shown. `RendererMemory` has the three caches of the renderer, which all windows share. The numbers are `null` when the window system does not tell them. Only compare those of the same renderer.
- **The time of the GPU** is in `GpuTime`, and `null` without a GPU that can measure it. The GPU works while the window thread goes on, so its time is no part of `FrameTime`, but a frame is late when one of the two takes too long. It is known two or three frames later. When the app comes to rest before that, the window asks for the time at the next refreshes of the display, without a new frame. To measure makes a frame a little slower, and it ends with the last `Dispose`.
- **A popup with a window of its own** has its frames in the log of its owner. A change in it is one more frame of the same scene.
- **From an input to its picture:** `LastInput` has the way of the last one that changed something: queue, handler, update, wait, draw, present, and `Display` where the window system tells when a frame was shown. `Gpu` is not a step of its own, because most of it is a part of `Display`. `InputTime` has the percentiles, and `DisplayTime` those of the last step for all frames. The time of the display is read with the next frame, so the last picture before a rest can be without it. While the user drags something, one picture answers many moves, and counts once. These times begin with the first of them, and `Newest` and `NewestInputTime` with the last one. A scroll that the window thread does itself has no step in the app. `Kind` is `null` for a text that was typed.
- **The slowest group** is in `SlowestGroup`, with its node and its time.
- **The log keeps the newest 1,000 frames and scenes.** `IsCut` says that there were more in this time.
- **Percentiles** come from single frames, and not from averages. `Worst` is the one that a person notices.
- **Is it quiet?** `frames.GetWakes(span)` counts how often the UI thread has run, and why: input, the window system, or code such as a timer. `Quiet` is the time since then.
- **What is there?** `AppInspector.CountTree()` counts windows, visuals, groups and runs. It visits each visual, so do not call it for each frame.
- **An app for users** can read `Frames` too. NativeAOT then keeps the log, and nothing else of the inspector.

A `Meter` of .NET can publish the numbers:

```csharp
var meter = new System.Diagnostics.Metrics.Meter("MyApp.UI");
meter.CreateObservableGauge("frame.p99", () => frames.GetStatistics(window, TimeSpan.FromSeconds(10)).FrameTime.P99.TotalMilliseconds, "ms");
```

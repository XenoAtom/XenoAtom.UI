# Inspection

`AppInspector` tells what is in a running app, and does what a person could do. Tests, agents and screen readers use it, so they all see the same. An app that does not call it does not contain it: NativeAOT removes it.

```csharp
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Inspection;

// On the UI thread
var inspector = AppInspector.Get(Application.Current);
var snapshot = inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Semantic });
Console.WriteLine(snapshot.ToString(includeNumbers: true));

foreach (var node in snapshot.Nodes)
{
    if (node is { Role: Role.Button, Name: "Click" })
    {
        inspector.Perform(node.Target, SemanticActions.Press, ActionOrigin.Agent);
    }
}
```

```text
Window "Counter" [1]
  Text "Clicked 0 times" [3]
  Button "Click" [4]
```

- **Two trees:** the semantic one has what a person perceives. The visual one has each visual, also each panel.
- **A snapshot is a value.** It can go to another thread, does not change, and keeps no visual alive.
- **Limits:** `MaxNodes` and `MaxTextLength`. `OmittedVisuals` and `CutTexts` tell what is missing.
- **A visual has a number** that is unique in the app and never used again. `NodeRef` adds a version, which changes when the visual leaves its window. So an old one finds nothing, and `Perform` returns `false`.
- **`Id` is a name for code:** `new Button("Save").Id("save")`. Nobody sees it and nobody translates it. `DuplicateIds` lists the ones that a window has twice.
- **`Perform`** does one of the actions that a node offers, and says who asks. `ActionOrigin.IsFromProgram` is true for each test and each agent. A visual gets the origin in `OnAction`.
- **`TurnEnded`** is called after each turn in which something ran, also when nothing was drawn.

## Pictures

`Render` draws the last scene of a window again with the CPU, so it needs no display and no GPU. `RenderAsync` waits until all changes are in a scene, and makes the pixels on another thread, so it holds up no handler.

```csharp
var picture = await inspector.RenderAsync(new PictureRequest { Target = target, Scale = 2 });
if (picture.IsReady)
{
    picture.Bitmap.Save("button.png");
}
```

- **What it shows:** a window, a visual with room for the mark of its focus, or a `Region` of the window. `Origin` and `Scale` tell where a pixel is in the window. `IsCut` tells that a part is outside of the window, and `CoveredBy` which popup or dialog lies over it.
- **Scale:** text and shapes are drawn again, so they are sharp with each scale.
- **`ShowNumbers`** puts a frame and the number of its visual around each node.
- **Secrets are not in it:** a plain area is in their place, because a password box can show its text for a moment. `ShowSecrets` turns this off, for a test of its look.
- **`BitmapComparison`** compares two pictures, see [Testing](testing.md).

## Details and properties

```csharp
var details = inspector.GetDetails(target)!;
Console.WriteLine($"{details.Renderer}, turned off by {details.DisabledBy}");
foreach (var property in details.Properties)
{
    Console.WriteLine($"{property.Type} {property.Name} = {property.Value}");
}

inspector.SetProperty(target, "Kind", "Primary");
```

- **`GetDetails`** tells the size that a visual wants, which visual turns it off, which popup or dialog lies over it, what draws it, which styles count and who has set them, and its properties.
- **`Origin`** tells where a value comes from, through each function up to the values that somebody has written:

  ```text
  Button.IsEnabled [21] = False
    function in SettingsWindow.cs:48 = False
      Settings.IsChanged = False
  ```

  A function that has read nothing which can change says so: its value stays as it is for ever, and most often this is an error. A function that fails has its exception in `Error`.
- **`Reads`** tells which values of the app the layout and the group of a visual have read. A change of one of them wakes them. The properties of the visuals themselves, such as `Width`, are not there, because all of them count anyway.
- **`SetProperty`** writes as code does. A property that follows a `State` writes to the `State`. One that follows a function refuses.
- **`OverrideProperty`** gives also such a property another value, until `ResetProperty` gives the function back or the app binds the property again.
- **Text** is the same in each culture. `null` is `null`, and an empty string is an empty text.
- **A secret** has no properties here, and neither has a visual in it.

## Why did this happen?

```csharp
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
- **Names help:** `new State<int>(0) { Name = "count" }`.
- **`GetEntries`** has the same as values, for a tool. The log keeps the last 1,000 while somebody listens.
- **Secrets:** the value of a secret visual is not told, and neither is the one of a `State` or an object that it follows or has read, also in the text of another label. A value that the app copies out of one is not known: give it to no `State` that something else shows.

## What a frame costs

```csharp
var frames = AppInspector.Get(app).Frames;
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
- **Late frames:** `RefreshInterval`, `LateFrames` and `MissedFrames` are `null` until the window system has told how often the display shows a frame. The log asks for it once, also without motion. `GetLateFrames` tells for each one whether the drawing or the window system took the time. `MissedFrames` counts the pictures of the display that a motion has left out.
- **From an input to its picture:** `LastInput` has the way of the last one that changed something: queue, handler, update, wait, draw, present, and `Display` where the window system tells when a frame was shown. `InputTime` has the percentiles.
- **The slowest group** is in `SlowestGroup`, with its node and its time.
- **Percentiles** come from single frames, and not from averages. `Worst` is the one that a person notices.
- **Is it quiet?** `frames.GetWakes(span)` counts how often the UI thread has run, and why: input, the window system, or code such as a timer. `Quiet` is the time since then.
- **What is there?** `AppInspector.CountTree()` counts windows, visuals, groups and runs. It visits each visual, so do not call it for each frame.
- **An app for users** can read `Frames` too. NativeAOT then keeps the log, and nothing else of the inspector.

A `Meter` of .NET can publish the numbers:

```csharp
var meter = new Meter("MyApp.UI");
meter.CreateObservableGauge("frame.p99", () => frames.GetStatistics(window, TimeSpan.FromSeconds(10)).FrameTime.P99.TotalMilliseconds, "ms");
```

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
| `Input` | From the last input that changed something to its picture, step by step |
| `Update` | The time of an update on the UI thread |
| `Last` | What the last update did: rounds of layout, visuals measured, groups recorded |
| `Memory` | Managed memory for each update and for each frame, and garbage collections with their pauses |
| `Tree` | Visuals, groups and runs of the app, counted when it comes to rest |
| `Panel` | What the last picture of the overlay itself has cost on the UI thread. It is in no other line. To draw the panel is a part of the frames of the app while both change |
| `App` | Whether the app is at rest, and how many frames it has drawn. "At rest, but woken 3 × by code" is an app that does something again and again without a change on the screen |

The second press of the key also shows the innermost visual under the pointer, with a frame around it, its margin in one color and its padding in another. More lines tell its type, `Id` and number, its size and place, its margin and padding, and the values of the app that it reads. The third press hides both. In code it is `ShowOverlay(window, OverlayContent.Statistics | OverlayContent.Visual)`.

Shift with the key shows the **redraws**, and hides them again: a frame around each group that was recorded since the app was last at rest, with how many times. The frame has a strong color when the group was recorded since the last picture. At rest it stays, so that you can look at it. In code it is `OverlayContent.Redraws`.

- **It is no part of the app:** it takes no pointer and no focus, and is in no tree and in no picture of `Render`.
- **It does not count itself.** A frame in which only the overlay is new is not in the statistics.
- **It leaves the app alone:** it changes at most four times a second, once more when the app comes to rest, and then nothing runs. The next frame wakes it, also one that something draws which moves without the app, and so does code of the app that runs without a frame. When a visual fails while the overlay asks it, the panel says so and the app goes on.
- **In a small window** it shows less, the most useful lines first.

## What a visual tells

`Describe` fills a `Semantics`: role, name, value, states and actions. It can also have a range, a position in a list, a help text, an error and the visual that is its label. With `IsSecret`, only the number of characters of the value gets out, and nothing of what is in the visual. A layer that belongs to it or stands at it, such as a list of suggestions, is as secret as the visual.

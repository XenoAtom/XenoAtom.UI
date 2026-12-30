---
title: "UI 1: inspection, one description of a running app"
status: in-progress
created: 2026-12-29
summary: What tests, agents, the inspector and screen readers read and do - a snapshot of the app as plain values, properties by name, actions, the reason of each update, and statistics of each frame. It costs nothing when nobody listens.
---

# UI 1: inspection, one description of a running app

Read [the overview](2026-12-29-ui-00-overview.md) first. This plan needs phase 0 only.

Four readers want to know what is in an app. They get one source, so what a test sees is what an agent and a screen reader see.

```mermaid
flowchart LR
    V["Visuals"] --> I["AppInspector<br/>on the UI thread"]
    I -- "values" --> T["2 · Tests"]
    I -- "values" --> A["8 · Agents"]
    I -- "values" --> S["11 · Screen readers"]
    I --> O["Overlay F12,<br/>later a window"]
```

It is in `XenoAtom.UI`, in the namespace `XenoAtom.UI.Inspection`. It is there only for who asks, and so are F12 and hot reload. A test looks into the native program.

## 1. Two trees, one number

| Tree | Shows | For |
| :--- | :--- | :--- |
| **Semantic** | What a person perceives: role, name, value, states, actions | Tests, screen readers, agents that use the app |
| **Visual** | How it is built: each panel, its type, its place | Developers, agents that change the code |

- **Each visual has a number**, unique in the app and never used again. In phase 0 it is unique in a window only.
- **From outside, a node is a `NodeRef`:** its number, with a version that changes when it leaves the tree or shows another item. So an old click never hits a row that is used again.
- **`Id` is a name for code**, such as `"save"`. Nobody sees it and nobody translates it. Tests of an app in several languages use it, and hot reload uses it to find a control again.

```csharp
new Button("Save").Id("save").Click(Save)
```

```csharp
public sealed class AppInspector
{
    public static AppInspector Get(Application application);          // One for each app, on its UI thread

    public UISnapshot Capture(in SnapshotOptions options);            // Can leave the thread
    public VisualDetails GetDetails(NodeRef target);                  // Type, layout, styles, renderer, properties
    public IReadOnlyList<CommandInfo> GetCommands(NodeRef window);    // Names, keys, can it run?
    public void SetProperty(NodeRef target, string property, PropertyEdit edit);
    public bool Perform(NodeRef target, SemanticActions action, string? value, in ActionOrigin origin);
    public PictureResult Render(in PictureRequest request);           // Bitmap, frame, origin, scale
    public Task<PictureResult> RenderAsync(PictureRequest request, CancellationToken cancellationToken = default);

    public ChangeLog Changes { get; }
    public FrameLog Frames { get; }
}

public readonly record struct UINode
{
    public NodeRef Target { get; init; }                              // The number and its version
    public int Number => Target.Number;
    public int Parent { get; init; }
    public string Type { get; init; }                                 // "Slider"
    public string? Id { get; init; }
    public Role Role { get; init; }
    public string? Name { get; init; }
    public string? Value { get; init; }
    public string? Help { get; init; }
    public string? Error { get; init; }
    public SemanticStates States { get; init; }
    public SemanticActions Actions { get; init; }
    public RectF64 Bounds { get; init; }                              // In the window
    public bool IsVisible { get; init; }                              // Not scrolled away, not covered by a dialog
}

public readonly record struct PictureRequest
{
    public NodeRef Target { get; init; }                              // A window or a visual
    public RectF64? Region { get; init; }                             // In window units, intersected with the target
    public double Padding { get; init; }                              // Room around it. By default for the focus ring
    public double Scale { get; init; }                                // Pixels for each unit. 0: as the window
    public bool ShowNumbers { get; init; }                            // The number of each node on the picture
}
```

`SemanticNode` with its reference to a `Visual` goes away: a snapshot is an array of `UINode`, parents first. A root has the parent 0.

- [x] `UINode` replaces `SemanticNode` in `GetSemanticTree`, `TestNode`, `Find` and their tests. How a visual describes itself and how names merge stays.
- [x] `NodeRef` and `Visual.Id`. Two equal ids in a window are reported in `UISnapshot.DuplicateIds`. The lookup by number knows only what is in a tree, so it keeps nothing alive.
- [x] `UISnapshot` of both trees: scene, window, focus, help and errors. It has limits, tells what it left out, and how many items a list has. `TurnEnded` is a signal after each turn in which something ran, also when nothing was drawn. It cannot know whether a value changed before XenoAtom.Reactive tells of writes, so who waits compares two snapshots.
- [x] `Perform` runs an action that the node offers. A node that is gone or disabled refuses it. `ActionOrigin` says who asks: a test, an agent or a screen reader. It can carry a number with which the window system vouches that a person has just pressed a key for it. Without this number the action is `IsFromProgram`. `Visual.OnAction` gets a `SemanticRequest` with the value and the origin, and returns whether it was done.
- [x] A node behind a modal layer refuses each action.
- [ ] The version of a `NodeRef` also changes when a visual shows another item. Needs the lists of plan 13.
- [x] **Roles, states and actions of the [catalog](2026-12-29-ui-10-controls.md)**. Plan 11 maps them to AccessKit (`Press` → `Click`).
  - Actions: `Focus`, `Press`, `Toggle`, `SetValue`, `Increase`, `Decrease`, `Expand`, `Collapse`, `Select`, `ScrollIntoView`, `ShowMenu`, `Dismiss`.
  - Values: text, a number with its range and step, a selection, a position such as "3 of 100,000".
  - Relations: the label, the help and the error of a field.
- [x] **`Render` draws a frame again, on the CPU**, so a picture shows what the window shows. It works without a display, and text is sharp at each scale.
  - From the first picture on, each window keeps a copy of its last scene, with the places of its secrets at the same moment. So a visual that was just removed is still in it, and still covered. The buffers of a scene are used again, so it never borrows them.
  - `Render` takes the frame that is there. `RenderAsync` asks both threads for a new one, and blocks no handler.
  - A hidden window gets one turn without a screen from `RenderAsync`. Without metrics the answer is "not ready".
  - Plan 3 adds the popups at their place, plan 5 a motion at its moment.
- [x] `GetDetails` answers what a developer asks first:
  - **Where is it?** Its hints, margin, padding and size, and the part of it that can be seen.
  - **Can it be used?** `IsEffectivelyEnabled`, and which visual around it is turned off.
  - **Why does it look like this?** Its renderer, the styles that hold here and who has set them, each color with its role and its value.
  - **What does it have?** Its properties, as in section 2.
- [x] A control or a region is cut out of the whole picture, with its focus ring and with what lies over it. The answer tells when a part of the control is outside of the window. Edges go outward to whole pixels. A request that is empty, not finite or too large fails before it takes memory. Only the part is drawn, so a large scale costs no memory for the rest. Because of this, single pixels can differ from the whole by one step of 255.
- [x] The answer also tells when a popup or a dialog lies over the control, and so does `GetDetails`: `CoveredBy`. A visual of the same layer that is drawn over another one is not told, because only what is recorded knows the order.
- [x] `BitmapComparison`: compare decoded sRGB RGBA bytes, ignoring RGB at zero alpha. Count unmasked pixels where any channel exceeds tolerance. Return bounds, regions and a marked image. Different sizes fail; exact by default.
- [x] `ToString`: invariant text, one line per node. Escape quotes, newlines and backslashes. Omit runtime numbers by default; agents can include them:

```text
Window "Network"
  Group "Connection"
    TextBox "Host name" #save-host = "melody" (Focused, Invalid)
    Switch "Use DHCP" = on
    Button "Save" (Disabled)
```

## 2. Properties by name

The generator already sees each `[Bindable]` property of a visual. It also writes this method:

```csharp
// Written into an app's control
public sealed partial class GainControl
{
    protected override void VisitProperties(PropertyVisitor visitor)
    {
        base.VisitProperties(visitor);
        visitor.Visit(Bind.Value);      // Binding<double>
    }
}

public abstract class PropertyVisitor
{
    public abstract void Visit<T>(Binding<T> property);
}
```

Nobody calls it but the inspector. So NativeAOT removes the method of each control, as it does with renderers. Agents, hot reload and `PropertyGrid` read the same method. Values are read with `Binding<T>.Peek()`, and the generator writes the code between value and text for each type, so there is no reflection.

| The inspector tells about a property | |
| :--- | :--- |
| Name, type, value as text | `Range`, `ValueRange`, `0..256` |
| Can it be set? | Read-only, bound to a source that can be written, free |
| Where the value comes from | A constant, `Service.Limit`, a function that reads `Service.Memory` and `Service.IsRunning` |
| Is it the default? | Where the generator knows the default. Only the others are shown at first |

- [x] The generator writes `VisitProperties`, also for controls of an app and of a library.
- [x] Text to value and back, with the invariant culture: numbers, `bool`, enums, `string`, `ThemeColor` by role, colors, sizes, insets, records with `IParsable<T>`. Another type is shown and cannot be set.
- [x] `SetProperty` writes to the source of a property, as in code. A source that can only be read, and a setter that is not public, refuse it. It takes a text. `PropertyEdit` comes with the override, because one kind of edit needs no type.
- [x] A property of the type `T?` with `where T : IParsable<T>` alone can be set to `null` by name when `T` is a class. It is known when the code runs.
- [x] "Can be set" is `false` for a source that can only be read.
- [x] `GetDetails` tells the default of a property, and whether it has it. The generator takes it from the declaration: a constant, `T.MaxValue`, `ThemeColor.Accent`, or nothing. What calls a method or makes an object is not known. `ui_get` writes the default behind each property that has another value and follows nothing.
- [x] The range of a number: `Node.Range` has the value, both ends and the step for each control with a range, and tools show it. Decision: no second way for single properties, because the ends are properties themselves, and can change.
- [x] A popup that belongs to a secret field or stands at one, such as a list of suggestions, is as secret as the field: in both trees, in pictures, in details and in the overlay.
- [x] An override is for a property that follows a function: `OverrideProperty` and `ResetProperty`. It ends when the app binds the property again. A visual that leaves and comes back keeps it, as it keeps all its properties, and can be reset under its new number. A type `PropertyEdit` was not needed.
- [x] XenoAtom.Reactive tells which values a run has read, since 0.2.0, and the old value of a write, since 0.3.0. From 0.4.0 on it does not list the reads of layout properties, so `Reads` leaves them out already now.
- [x] "Where from" goes on through each `Computed`, up to the values that somebody has written. It tells a function that reads nothing which can change, and one that fails.
- [x] The same for `Command.CanExecute`, and "the command is still running". A button that is off names `Command.IsRunning = True`, or the function in `CanExecute` with what it has read. `GetCommands` tells both for each command.
- [x] `Semantics.IsSecret` marks a control such as `PasswordBox`. Only the number of its characters is told. Its properties and children are never read or set by name, and no log, snapshot or picture has the text. Input to it works. A picture covers it, unless the caller asks with `ShowSecrets`.
- [x] What had to do with a secret and fades out (plan 5) is in no picture for a tool. Decision: the copy of each scene remembers the visuals in and around a secret, because nobody can ask a visual that has left. So the answer comes from the time of the picture, also when the secret leaves some turns before its panel. When nobody has looked before, such as in the first picture, all that fades is left out. The window itself asks nothing when 1,000 rows leave, and on the screen everything fades.

## 3. Why did this happen?

XenoAtom.Reactive only tells of a loop today (`RunQueue.LoopDetected`). It gets events for each write and each run that it wakes. The log keeps the last 1,000 while somebody listens:

```text
Frame 812 · input to scene 0.4 ms
  PointerPressed on Button "Click" #14
  State count: 2 → 3, written by the handler of #14
    Text of #15 → "Clicked 3 times", same size
    Record of the group of #9 (12 visuals), 84 × 20 pixels drawn
```

- [x] `ChangeLog`: a ring of structs with numbers and texts, without references to visuals or sources. Without a listener the app only has a null check at five places. Median of 10,000 changes on an Apple M4 Pro with .NET 11: another color 1.1 µs without and 1.5 µs with the log, another text 2.2 and 6.2 µs. A hover allocates nothing with it.
- [x] A message when layout repeats in a frame: which property, written by whom, read by whom. It is a line in the log.
- [x] Functions have names that a developer recognizes: the file and line. They come from the debug information, and not from `CallerFilePath`: this would put file names into each app, also into a released one, and change each constructor that takes a function.

## 4. Statistics

Terminal.UI shows them with F12, and gives them to code with `GetFrameDiagnostics()`: frames per second, the time of each step, layout passes, calls and reused results. A desktop app needs more. Two threads and a GPU work on a frame, motion draws frames without the app, and a person notices the one late frame, not the average.

| Question | Numbers | Plan |
| :--- | :--- | :--- |
| **Is it smooth?** | Refresh rate, frames shown, missed frames with the step that was late. The time of a frame as p50, p95, p99 and worst | 3 |
| **Does it answer at once?** | From an input to its picture on the display, step by step: queue, handler, update, measure, arrange, record, wait, draw, GPU, display | 1, 3 |
| **What was done?** | Rounds of layout. Visuals measured, arranged and reused. Groups recorded and reused, the slowest ones, and what woke them | 1 |
| **What was drawn?** | Share of the pixels, draw calls, layers, new glyphs and shapes, limits that were reached, scrolls that came to the end of what is recorded | 3, 5 |
| **What does it use?** | Bytes allocated by each thread, garbage collections and their pauses, GPU memory, caches and their budgets | 1, 3 |
| **Is it quiet?** | Wakes and frames of the last second with their reason, or "nothing for 12 s" | 1, 3 |
| **What is there?** | Windows, visuals, groups, runs, parts that move | 1, 5 |

Frames per second are not the headline: an app at rest draws none, and that is right.

```csharp
using var listening = inspector.Frames.Listen();        // The first listener starts the log, the last one ends it

FrameStatistics last = inspector.Frames.GetStatistics(window, TimeSpan.FromSeconds(2));
TimeSpan p99 = last.FrameTime.P99;                      // Also P50, P95 and Worst
int missed = last.MissedFrames;
```

The overlay, tests, agents and the inspector window read the same log, so they never show different numbers.

- [x] `FrameLog` has two rings of structs, one for each thread, with the last 1,000 entries of a window. The UI thread writes one entry for each scene, the window thread one for each frame, with the number of its scene. They are separate because motion draws one scene many times, and a newer scene can replace one that was never drawn.
- [x] `GetStatistics` calculates from the entries when somebody reads. Percentiles come from single frames, never from averages.
- [x] Measure, arrange and record are timed as a whole. The clock is read only when the step changes.
- [x] A group is timed when it is recorded, and `SlowestGroup` has the name of the slowest one. The time of each visual is only measured on request, because the clock then costs more than the work.
- [x] The refresh rate also without motion, the step that made a frame late, missed frames of a motion, and an input until its picture. The log asks for one `FrameDue` when somebody listens, and again after another size, because only its answer has the interval.
- [x] What each frame drew, and the time of the GPU, with XenoAtom.Drawing 0.4.0: changed and drawn pixels, draw calls, layers, new glyphs and shapes, the memory of the three caches. Decisions:
  - A window has one `Render` for each picture today. One that is made again because its picture was not shown is a drawing of its own, and all of them are added up.
  - Each window of the system has a meter (`IPlatformWindow.Meter`). It is on only while somebody listens. Software drawing and tests have one too, without a time of the GPU.
  - The time of the GPU comes some frames later. It is fetched at the next frame, or at the `FrameDue` that the log asks for, at most ten times. There is no timer.
  - Where the GPU cannot be measured, the time is `null` and the line is left out.
- [x] The frames of a popup with a window of its own are in the log of its owner.
- [x] "Is it quiet?" and "What is there?" of the table: `GetWakes` with the reasons, and `CountTree`. A turn of the overlay is no wake.
- [x] An app that its users run can read `Frames` too. It then contains the log, but nothing else of the inspector. The docs show how to give the numbers to a `Meter` of .NET.

## 5. The overlay

F12 in a development build shows the statistics of the window. F12 again adds the control under the pointer: its bounds, margin and padding, its type and number, and what it reads. The third time closes both. The numbers here are an example:

```text
120 Hz           p50 1.9 · p95 2.6 · p99 4.1 of 8.3 ms · 1 of 240 frames missed (draw 9.1 ms)
                 ▁▁▂▁▁▁▁█▁▁▂▁▁▁▁▁▂▁▁▁▁▁▁▁
Click to image   11.2 ms = queue 0.1 + app 0.3 + wait 4.6 + draw 0.4 + GPU 0.9 + display 4.9
Last update      1 round · measured 3 of 214 visuals · recorded 1 of 38 groups · 4 % of the pixels
Memory           0 bytes for each frame · GPU 38 MB · shapes 6 of 64 MB
At rest          0 wakes in 5 s
```

It follows `inspector`, `meter` and `scope` in Timbre. The framework draws it without controls, and it is the first user of this plan. The window with a tree, all properties and a time line comes with plan 15, which has the controls for it.

- [x] `AppInspector.ShowOverlay`, and a key that the app chooses with `OverlayKey`. The overlay is a picture at the end of the scene and no visual, so it changes nothing below it. `samples/Counter` has F12 in a debug build.
- [x] F12 again adds the control under the pointer: its type, id and number, its bounds, margin and padding. The third time closes both.
- [x] What the control under the pointer reads: the values of the app, and not its own dozen properties. A secret has no value there.
- [x] From an input to its picture, what there is, and code that wakes an app at rest.
- [x] The lines `GPU`, `Pixels` and `Caches`. A line without a measured number is left out.
- [x] The own cost of the overlay, shown apart: time and memory of its last picture on the UI thread.
- [x] A frame without a scene, such as one of the motion of plan 5, wakes the overlay. It says "at rest" only when neither the app nor the window has done something.
- [x] A review of the overlay by two models, on 2026-12-30: 22 and 17 findings, many of them the same. Not taken, with the reason:
  - The visual under the pointer is the last child at this place. When a control draws its children in another order, it can be the wrong one: only what is recorded knows the order.
  - A change of the content comes at once, and so does not count for "four times a second". Somebody has just pressed a key for it.
- [x] **It does not count itself.** Its numbers change at most four times a second and once more when the app comes to rest, so it does not keep the app awake.
- [x] `OverlayContent.Redraws` outlines each group that was recorded, with a count, so needless work is seen without reading a number. Shift with the key of the overlay switches it. Decisions:
  - It is a part of the overlay and no property `ShowRedraws`, so it follows the same rules: four times a second, not counted, nothing at rest.
  - It counts from the last rest of the app, and stays at rest. A color that goes after a moment would be over before somebody has looked.
- [x] It colors the pixels that the last frame of the app has changed, with the redraws. Not all that was drawn: a window has several images, an older one gets the changes of the frames between again, and these can be the pixels of the overlay itself.
- [x] F12 twice, Shift+F12 and a click in `samples/Counter` with Vulkan on macOS, driven through the MCP tool: no key reaches the app, the numbers do not count the overlay, and the app comes to rest.
- [x] The visual under the pointer and the redraws in a real window: seen on 2026-12-30 on Linux with Lavapipe at scale 1 and 2, in Xvfb with `eng/windows/check-x11.sh`. The text is sharp and in its place, the marks are around the right visuals, and F12 takes all away. In these pictures the mark did not go to another visual, because the window stood still in `Present` for seconds (task `6tkj`).
- [x] The new lines, the colored pixels, and the marks in the window of a popup: seen on 2026-12-30 on Linux with Lavapipe, in the dark and the light look, at scale 1 and 2. The first frame of a popup takes seconds there, because Mesa compiles its shaders on the CPU, and the overlay says so. Found in these pictures: `Pixels` told as drawn what the panel had changed itself, and `Reads` told values of the whole group as those of one visual. On Ubuntu 24.04 for arm64, with Mesa 25.2.8, an app ends in Lavapipe at its first frame, also without this plan. With Mesa 26.2.4 it runs.
- [ ] A person looks at the same on macOS, and with a GPU. The user has seen the first part there. macOS gives no picture of a window while the screen is locked.
- [x] Marks and outlines are also in a popup with a window of its own. The panel stays in the window of the owner.

## 6. Hot reload

`dotnet watch` changes the code of a running app. Then the app runs the function that creates its window again, and gives the new visuals what the user had done in the old ones: focus, scroll offsets, and each property that was changed by input. It finds a visual by `Id`, else by its place in the tree. State that must survive belongs outside of the function that creates the window, and the docs say so.

- [x] `MetadataUpdateHandler` in development only: `MetadataUpdater.IsSupported` guards it, and the native check looks for it. The new `Window` object takes the place of the old one on the same window of the system, so code that has the window in a variable is right, and nothing flashes. It is laid out before the old one goes, and when anything fails, the old one stays and the console has the error.
- [x] The focus finds its visual by `Id`, else by its type and its place among the visuals of this type. The overlay and the frame log go on.
- [x] Tried on 2026-12-30 with `dotnet watch` and a copy of `samples/Counter` in a window with Vulkan on macOS, driven through the MCP tool: another text, another title, a new visual, code that throws, a compile error, a click and F12 after it. Found on the way: MinVer gave a debug build another version than the design-time build, so Roslyn refused each change in this repository. A debug build has no MinVer now. Tried again the same day with the fixes of the review and a list that was scrolled: the focus and the scroll offset stay, and new code that throws leaves the old window. Tried again after the fixes of both reviews: focus and scroll offset stay, a `ScrollViewer` with another `Id` begins at 0, and code that throws at once or while it is laid out leaves the old window as it was, also when the new one wanted to be hidden.
- [x] The offset of a `ScrollViewer`. A control says with `Visual.OnReloaded` what it takes over.
- [x] The other properties that input changes: text (except a secret), choices, switches, sliders, splitters. `ControlContract` works with each control and compares it before and after a reload, so a new control cannot forget it. Not kept, on purpose: the selection in a text that can only be read. It also goes when the keyboard leaves the text.
- [x] A popup closes with the old visuals, also one with a window of its own.
- [ ] Not tried: Visual Studio, Rider, Windows and Linux.

## Tests

- [x] After 1,000 tree edits numbers stay stable. An old action fails after detach and reattach.
- [x] Round-trip supported properties. Test invalid input and write-through, also from another assembly.
- [x] Test the reset of an override, and the replacement of its source.
- [x] Compare a crop to the same window pixels at scale 1.25. Change one pixel, then mask it. Reuse scene buffers and check the old capture has not changed.
- [x] Statistics with a clock that the test moves: 100 frames with known times give known percentiles. A click that changes one label of the same size records one group and arranges nothing. A scene that is replaced before it is drawn has no frame.
- [x] **Inside the binary:** the native `Counter` has no `VisitProperties`, no `AppInspector` and no log. With code that reads only `Frames` it has the log, and still no `VisitProperties`. CI looks into the map file with `eng/native/check.sh` and fails with the name of what came in.
- [x] Hover with and without a listener of `FrameLog`: 0 bytes on both threads. Median of 60 rounds with 2,000 frames each, one process, on a busy Apple M4 Pro with .NET 11: 16.2 µs for a frame without, 16.5 µs with one. `GetStatistics` of 1,000 scenes and 1,000 frames takes 32 µs.
- [ ] Compare p99 with phase 0 on the same machine, at rest.
- [ ] The cause of 8,216 bytes that `FrameLogTests.Listener_AllocatesNothing` found once, on a busy computer. It is the size of one array of 8,192 bytes from the shared `ArrayPool`, which `GetStatistics` rents through `PooledBuffer` for up to 1,000 times of 8 bytes. The pool lets its arrays go when memory is short, so this is the likely cause, but nobody has made it happen on purpose. Collections of other threads do not change the count: 5 million reads showed no difference. The test takes the smallest of five reads since then, so it still fails when each read allocates.

- [x] A review of sections 3 to 6 by two models, on 2026-12-30: 33 and 20 findings, many of them the same. Most were secrets in the log and in "where from", a hot reload whose new code fails or closes the window, and numbers when several things come together. What is right is fixed with a test. Not taken, with the reason:
  - A write allocates while somebody listens to the change log: it keeps the values and what woke each run. It is a tool, without a listener there is nothing, and a hover stays at 0 bytes also with one.
  - An override that the app has ended by binding again is kept until its visual goes or somebody resets it. This needs a tool, and is one small object.
- [x] A second review, of the fixes after this one, by the same two models: 22 and 13 findings, 5 of them the same. Again most were secrets in the log, in ways that need several steps, and hot reload in the middle of something else. What is right is fixed with a test, except two races of `FrameLog` with a writer that overtakes the reader: they were only read, and no test can force them. Not taken, with the reason:
  - `GetDetails` tells the name of a label that shows a secret openly, although its property `Text` is hidden. The tree and the picture show this text too, because the window shows it to everybody. An app that does not want this makes the label a secret.
  - A property of a custom control that a secret in the same group reads only while it is drawn. Nobody knows which of the two has read it, and to hide it would hide the user name beside each password. The docs say so.
  - A popup beside its owner that is cut off in a picture: `main` had the fix already.
- [x] A third review on 2026-12-30, of the numbers of the renderer and the GPU, the defaults and the signals. By two models, 16 and 14 findings, 8 of them the same. What is right is fixed with a test: a default that came from code of the app could tell a password, a new picture of the overlay made a secret visible that was fading in a picture of a test, a signal did not end an app that hangs, and numbers of frames with popups, overlays and reloads. Not taken, with the reason:
  - An override with a `[DefaultValue]` of its own tells the default of the base class, because the base class visits the property. Nothing in this repository does it.
  - `CountWork` without a listener before it does not know how an image looked that the action has changed in place. The docs say so.
  - A frame of the app that also has a new panel of the overlay counts with the pixels of both. Nobody can tell them apart, so `LastDrawing` leaves it out, and the docs of `Drawings` say so.
  - A popup that was shown before its owner, which had to wait: the time until the last of the two is right, and the drawing of the popup is in `Wait`.
  - A second signal while `Closing` still asks whether to save does not end the app. The one who asks waits for a person, and the work would be lost. SIGKILL ends it.
  - Some controls set `HorizontalAlignment` in their constructor, so it is told as changed: `Stretch, default Auto`. That is the default of `Visual`, and only a new attribute for each such control could say more.
- [x] The cost of the numbers, on a busy Apple M4 Pro. A frame of 200 buttons without a renderer, in instructions: 3.541 million without a listener, 3.544 with one, 3.558 with the overlay, and the same before this part, within 0.1 %. With Vulkan, the window thread needs 27 µs of CPU time for a small frame, and 36 µs while somebody listens. An app that nobody watches pays nothing of it.

## Ends when

An opt-in `Counter` build prints its two trees, the properties of its button, and the reason and the cost of a hover. The normal native `Counter` is not larger than before by more than 16 KB.

- [x] Done on 2026-12-30 on macOS, in a native program of 6.4 MB. The hover: `PointerMoved` on the button, `IsHovered` from `False` to `True`, one group recorded, nothing measured or arranged, 12 µs. The native `Counter` has 12,181,832 bytes with this plan and on `main` before the merge, so its last parts add nothing. The fixes of the second review add 384 bytes of code, and the file is one page larger for it: 12,381,192 bytes, and 12,364,680 on `main`.
- [x] The numbers of the renderer, the defaults and the signals, on 2026-12-30: 12,447,512 bytes, and 12,430,936 before. The map file has 14,180 bytes more. About 13 KB of them are `PosixSignalRegistration` of .NET, with which an app at rest ends on SIGTERM, and about 600 bytes are the statistics.

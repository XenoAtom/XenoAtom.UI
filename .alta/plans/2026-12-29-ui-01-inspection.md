---
title: "UI 1: inspection, one description of a running app"
status: draft
created: 2026-12-29
summary: What tests, agents, the inspector and screen readers read and do - a snapshot of the app as plain values, properties by name, actions, and the reason of each update. It costs nothing when nobody listens.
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

It is in `XenoAtom.UI`, in the namespace `XenoAtom.UI.Inspection`. A program that does not use it does not contain it: this is a test, not a hope.

## 1. Two trees, one number

| Tree | Shows | For |
| :--- | :--- | :--- |
| **Semantic** | What a person perceives: role, name, value, states, actions | Tests, screen readers, agents that use the app |
| **Visual** | How it is built: each panel, its type, its place | Developers, agents that change the code |

- **Each visual has a number** that stays the same as long as it lives, unique in the app. Phase 0 gives numbers per window, so this changes. The scene uses the same number for the pointer.
- **`Id` is a name for code**, such as `"save"`. Nobody sees it and nobody translates it. Tests of an app in several languages use it, and hot reload uses it to find a control again.

```csharp
new Button("Save").Id("save").Click(Save)
```

```csharp
public sealed class AppInspector
{
    public static AppInspector Get(Application application);          // One for each app, on its UI thread

    public UISnapshot Capture(in SnapshotOptions options);            // Can leave the thread
    public VisualDetails GetDetails(int number);                      // Type, layout, renderer, properties
    public void SetProperty(int number, string property, string value);
    public bool Perform(int number, SemanticActions action, string? value);
    public Bitmap Render(in PictureRequest request);                  // A window, a visual or a region, drawn by the CPU

    public ChangeLog Changes { get; }
    public FrameLog Frames { get; }
}

public readonly record struct UINode
{
    public int Number { get; init; }
    public int Parent { get; init; }
    public string Type { get; init; }                                 // "Slider"
    public string? Id { get; init; }
    public Role Role { get; init; }
    public string? Name { get; init; }
    public string? Value { get; init; }
    public SemanticStates States { get; init; }
    public SemanticActions Actions { get; init; }
    public RectF64 Bounds { get; init; }                              // In the window
    public bool IsVisible { get; init; }                              // Not scrolled away, not covered by a dialog
}

public readonly record struct PictureRequest
{
    public int Number { get; init; }                                  // A window, or a visual with the space for its focus ring
    public RectF64? Region { get; init; }                             // Only this part of it
    public double Scale { get; init; }                                // Pixels for each unit. 0: as the window
    public bool ShowNumbers { get; init; }                            // The number of each node on the picture
}
```

`SemanticNode` with its reference to a `Visual` goes away: a snapshot is an array of `UINode`, parents first.

- [ ] `Visual.Id`, numbers for the whole app, and a lookup by number that does not keep a visual alive.
- [ ] `UISnapshot` of both trees, with limits for depth and count. A list tells how many items it has, also those without a visual. A snapshot lays out a hidden window first, so that it is never old.
- [ ] **All roles, states and actions of the [catalog](2026-12-29-ui-10-controls.md)**, named as in AccessKit, so that plan 11 is a table and not a translation.
  - Actions: `Focus`, `Press`, `Toggle`, `SetValue`, `Increase`, `Decrease`, `Expand`, `Collapse`, `Select`, `ScrollIntoView`, `ShowMenu`, `Dismiss`.
  - Values: text, a number with its range and step, a selection, a position such as "3 of 100,000".
  - Relations: the label, the help and the error of a field.
- [ ] **`Render` draws the last frame again**, so a picture shows what the window shows: what covers a control, the popups at their place, a motion at its moment. It works without a display and for a hidden window, and text is sharp at each scale.
- [ ] `BitmapComparison`: how many pixels differ by more than a tolerance, in which areas, and a picture that marks them. Tests and agents share it.
- [ ] `ToString` of a snapshot is a short text, one line for each node. It is the format of tests, agents and messages, so it is decided once:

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
// Written into Slider
protected internal override void VisitProperties(PropertyVisitor visitor)
{
    base.VisitProperties(visitor);
    visitor.Visit(Bind.Value);          // Binding<double>: the object, the name, the getter and the setter
    visitor.Visit(Bind.Range);
}

public abstract class PropertyVisitor
{
    public abstract void Visit<T>(Binding<T> property);
}
```

Nobody calls it but the inspector. So NativeAOT removes the method of each control, as it does with renderers, and there is no reflection. The same method feeds agents, hot reload, `PropertyGrid` and a designer one day.

| The inspector tells about a property | |
| :--- | :--- |
| Name, type, value as text | `Range`, `ValueRange`, `0..256` |
| Can it be set? | Read-only, bound to a source that can be written, free |
| Where the value comes from | A constant, `Service.Limit`, a function that reads `Service.Memory` and `Service.IsRunning` |
| Is it the default? | Only the others are shown at first |

- [ ] The generator writes `VisitProperties`, also for controls of an app and of a library.
- [ ] Text to value and back, with the invariant culture: numbers, `bool`, enums, `string`, `ThemeColor` by role, colors, sizes, insets, records with `IParsable<T>`. Another type is shown and cannot be set.
- [ ] Setting a property that follows a source writes to the source, as in code. One that follows a function is taken off it, and the inspector remembers the function to give it back.
- [ ] XenoAtom.Reactive tells which values a run has read. It has the links already, but no public way to list them. Add it there, with a test that it changes nothing for others.
- [ ] `[Bindable]` gets no option for secrets. `Semantics.IsSecret` marks a control such as `PasswordBox`: its value and the properties that hold it are never in a snapshot.

## 3. Why did this happen?

XenoAtom.Reactive tells for each update which value changed and which run wrote it. The log keeps the last 1,000 updates while somebody listens:

```text
Frame 812 · input to scene 0.4 ms
  PointerPressed on Button "Click" #14
  State count: 2 → 3, written by the handler of #14
    Text of #15 → "Clicked 3 times", same size
    Record of the group of #9 (12 visuals), 84 × 20 pixels drawn
```

- [ ] `ChangeLog`: a ring of structs. Without a listener an update pays one comparison with `null`. A test and a benchmark prove it.
- [ ] `FrameLog`: the time of input, layout, recording and drawing, rounds, groups recorded, pixels drawn, frames missed.
- [ ] A message when layout repeats in a frame: which property, written by whom, read by whom.
- [ ] Names of functions that a developer recognizes: file and line of the lambda from the debug information, when it is there.

## 4. The overlay

F12 in a development build shows the control under the pointer: its bounds, margin and padding, its type and number, what it reads, and the time of the last frames. The recipe is `inspector` in Timbre. It is drawn by the framework, without controls, and is the first user of this plan. The window with a tree and all properties comes with plan 15, which has the controls for it.

- [ ] `AppInspector.ShowOverlay`, and a key that the app chooses. The overlay is a layer of its own, so it changes nothing below it.

## 5. Hot reload

`dotnet watch` changes the code of a running app. Then the app runs the function that creates its window again, and gives the new visuals what the user had done in the old ones: focus, scroll offsets, and each property that was changed by input. It finds a visual by `Id`, else by its place in the tree. State that must survive belongs outside of the function that creates the window, and the docs say so.

- [ ] `MetadataUpdateHandler` in the library. A NativeAOT program does not contain it.
- [ ] A test applies an update by hand: text in a field, a scroll offset and the focus are the same after it.

## Tests

- [ ] The number of a visual is the same after 1,000 random changes around it.
- [ ] Each property of each control: text → value → text gives the same.
- [ ] **Inside the binary:** the native `Counter` has no `VisitProperties`, no `AppInspector` and no change log. CI looks into the map file and fails with the name of what came in.
- [ ] A hover with a listener, and without one: 0 bytes, and the same time as before this plan.

## Ends when

`Counter` prints its two trees, the properties of its button and the reason of a hover. The native `Counter` is not larger than before by more than 16 KB.

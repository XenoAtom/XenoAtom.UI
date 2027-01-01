---
title: Performance
---

# Performance

The framework creates no objects while it scrolls, animates or redraws. A few habits keep your own code just as quiet.

<!-- given:
State<int> count = new(0);
State<string> query = new("");
sealed record Song(string Title);
BindableList<Song> songs = [];
TestApplication app = null!;
TestNode button = null!;
-->

```csharp
// Good: only this text is measured and drawn again
new TextBlock(() => $"{count.Value} songs");

// Slow: creates everything in it again for each change
new ComputedVisual(() => new VStack(
    new TextBlock($"{count.Value} songs"),
    new Button("Play")));
```

A function in a text is the cheapest way to show a value. It does not even create a string.

## Where the speed comes from

XenoAtom.UI is powered by [XenoAtom.Drawing](https://xenoatom.github.io/drawing/), a 2D engine for .NET. The two share the work:

| | What it saves |
| :--- | :--- |
| **XenoAtom.UI** | Runs only the functions whose values have changed, and records only those controls again |
| **XenoAtom.Drawing** | [Draws only the area that has changed](https://xenoatom.github.io/drawing/docs/redraw/), and keeps shapes, letters and images on the GPU |

Both allocate nothing in the steady state: after the first frames, when the caches are warm. The [benchmarks](https://xenoatom.github.io/drawing/docs/benchmarks/) of XenoAtom.Drawing compare it with Skia in 23 scenes, also those where it is slower.

## Compute something once

Several places need the same result? Put it into a `Computed<T>`:

```csharp
var found = new Computed<Song[]>(() =>
    [.. songs.Where(song => song.Title.Contains(query.Value))]);

var number = new TextBlock(() => $"{found.Value.Length} found");
var isEmpty = new If(() => found.Value.Length == 0, static () => new TextBlock("No songs"));
```

It only runs again when `songs` or `query` has changed, no matter how many places read it.

## Five habits

| Instead of | Do this |
| :--- | :--- |
| A `ForEach` with thousands of items | Use a [list control](many-items.md) |
| A `State<T>` that another thread sets very often | Use a [`LiveState<T>`](live-values.md) |
| Setting many values one by one from another thread | Set them together in one `Post` |
| A timer that checks whether something has changed | Let the change set a value |
| `Clock.Seconds` for a small animation | Use [`Animate` or `Transition`](motion.md) |

## In your own drawing

`OnRender` can run up to once per frame, so it should not create objects. The warning [`XUI003`](warnings.md) finds the common cases:

- **LINQ and lambdas that capture something.** Use a loop, or a `static` lambda.
- **Strings.** Let a `TextBlock` show the text, or write it with `UIText`.
- **Paths and other large objects.** Create them once, and keep them in a field.

What a shape, a layer or a blur costs is in [Speed and memory](https://xenoatom.github.io/drawing/docs/performance/) of XenoAtom.Drawing.

## Check it in a test

A test can count the bytes. It must run in Release:

```csharp
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

using var app = new TestApplication(static () => new Window("Player")
{
    Content = new Button("Play"),
});
var button = app.Find(Role.Button, "Play");
button.Hover();
app.LeavePointer();
var bytes = app.Allocations(() =>
{
    button.Hover();
    app.LeavePointer();
});
```

It can also count the work, and that number is the same on every computer:

```csharp
var work = app.CountWork(button.Hover);
Console.WriteLine($"{work.RecordedGroups} parts drawn again");
```

## Measure first

Do not change code because it might be slow. Look at [the panel](diagnostics.md) first: if `Update` is low, your code is not the problem.

## Next step

You know the framework from the inside now. For the last bit, see how it [talks to the system](window-system.md).

---
title: "Motion"
layout: sample
---
## What to try

- Press *Work for 2 seconds*, and scroll at once. The list still moves.
- Press *Reverse* twice, quickly. Each button turns around where it is.
- Press *Details*. What comes in makes room for itself.
- Turn on "reduce motion" in your system. Nothing glides any more.

## One word for a movement

`Animate` says that a visual glides to its new place and size. The app changes only the value:

<!-- file: samples/Motion/MainWindow.cs -->
```csharp
new ForEach<string, string>(
    () => names.Value,
    static name => name,
    static name => new Button(name.Value).Stretch())
    .Transition(Transition.Fade, Motion.Eighth)
    .Animate(Motion.Eighth)
```

*Reverse* puts another array into `names`. Each button finds its new place by its key, the name.

## What comes and goes

`Transition` is for what was not there before, or goes away. Two of them can work together:

<!-- file: samples/Motion/MainWindow.cs -->
```csharp
new If(
    () => hasDetails.Value,
    static () => new Plate(
        new TextBlock("What comes and goes, and the rest makes room."))
        .IsQuiet(true).Padding(12))
    .Transition(Transition.Fade.And(Transition.Slide(0, -8)), Motion.Eighth),
```

## It moves while the app is busy

This button puts the thread of the app to sleep. The window has a thread of its own, which goes on to scroll and to draw:

<!-- file: samples/Motion/MainWindow.cs -->
```csharp
new Button("Work for 2 seconds").Primary().Click(static () => Thread.Sleep(2000)),
```

The three lamps do not stop either. They are drawn once, with a pulse that the window repeats:

<!-- file: samples/Motion/MainWindow.cs -->
```csharp
using (context.Pulsing(Pulse.Step(Motion.Quarter, i / 3d, (i + 1) / 3d, .25)))
{
    context.Fill(place, Diameter / 2, ThemeColor.Signal);
}
```

This is for a handler that is slow by mistake. For real work, use [a task](../docs/long-work.md).

## Read more

- [Motion](../docs/motion.md)
- [The threading model](../docs/two-threads.md)
- [Scrolling](../docs/scrolling.md)

# Motion

Controls move by themselves. For your own visuals say what may move, then only change the value. The value changes at once, and the picture follows.

```csharp
new VStack(
    new If(() => isOpen.Value, () => new Plate("Last run 5 minutes ago").Padding(12))
        .Transition(Transition.Fade.And(Transition.Slide(0, -8)), Motion.Eighth),
    new TextBlock("What is below").Animate(Motion.Eighth)).Spacing(8);
sidebar.Width(() => isWide.Value ? 300 : 120).Animate(Motion.Eighth);
status.Opacity(() => isOld.Value ? .5 : 1);
```

| You want | Use |
| :--- | :--- |
| Something appears and disappears | `.Transition(…)` on an `If` or `ForEach`. `Transition.Fade`, `Slide(x, y)`, `Grow(scale)`, `.And(…)` |
| Something glides to its new place or size | `.Animate(motion)` on the visual that moves |
| Rows glide | `.Animate(motion)` on a `ForEach`, `RowMotion` of a list |
| Something is paler | `.Opacity(() => …)` |
| Something goes on forever | `.Opacity(() => .7 + .3 * Math.Sin(Clock.Seconds * 4))`. Rarely: it draws in each frame |

| `Motion` | Time | For |
| :--- | ---: | :--- |
| `Grace` | 62 ms | A press |
| `Sixteenth` | 125 ms | A small part, a menu |
| `DottedSixteenth` | 188 ms | A dialog, a pane |
| `Eighth` | 250 ms | A row, a side bar |
| `Quarter` | 500 ms | A whole page |

- No timer and no loop that changes a value to animate it.
- What the user drags, types or scrolls follows the hand without motion.
- Reduced motion of the system is respected by itself. For a video or a game of your own read `Application.Current.HasReducedMotion`.
- For the whole app: `app.Motions = app.Motions with { Speed = 1.5 }`, `{ Scroll = Motion.Eighth }` for a smooth wheel, or `MotionSettings.None`.
- In a test nothing moves, unless `TestOptions.HasMotion` is set.

In your own drawing: [motion-in-drawing](motion-in-drawing.md). More: <https://xenoatom.github.io/ui/docs/motion.md>

Whole code, in the folder of this skill: `samples/MotionSample.cs`.

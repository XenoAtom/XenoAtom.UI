---
title: Animations
---

# Animations

Controls move by themselves. For your own visuals, say what may move, and then only change the value.

<!-- given:
Visual sidebar = new Plate(new TextBlock("Side bar"));
Visual status = new TextBlock("Saved");
State<bool> isWide = new(true), isOld = new(false);
sealed record Track(int Id, string Name);
BindableList<Track> tracks = [new Track(1, "Drums"), new Track(2, "Bass")];
-->

```csharp
var isOpen = new State<bool>(true);

var view = new VStack(
    new Button("Details").Click(() => isOpen.Value = !isOpen.Value),
    new If(() => isOpen.Value, () => new Plate("Last run 5 minutes ago").Padding(12))
        .Transition(Transition.Fade.And(Transition.Slide(0, -8)), Motion.Eighth),
    new TextBlock("What is below").Animate(Motion.Eighth)).Spacing(8);
```

![The details halfway through fading in, with the text below on its way down](../img/shots/motion-light.webp)

The value changes at once, and only the picture takes time. A test or a screen reader never waits for an animation.

## Which one do I use?

| You want | Use |
| :--- | :--- |
| Something appears and disappears | `Transition` on an `If` or a `ForEach` |
| Something glides to its new place | `Animate` on the visual that moves |
| Something becomes pale | `Opacity` |
| Rows glide when items change | `Animate` on a `ForEach`, or [`RowMotion`](lists.md#good-to-know) of a `ListView` |

```csharp
sidebar.Width(() => isWide.Value ? 300 : 120).Animate(Motion.Eighth);
status.Opacity(() => isOld.Value ? .5 : 1);
new ForEach<Track, int>(tracks, static t => t.Id,
        static t => new TextBlock(() => t.Value.Name))
    .Transition(Transition.Fade, Motion.Eighth)
    .Animate(Motion.Eighth);
```

If the user changes their mind halfway, the visual turns around from where it is.

## How long

A `Motion` is a duration. The five that come with the library have the names of notes:

| Motion | Time | For |
| :--- | ---: | :--- |
| `Motion.Grace` | 62.5 ms | A press |
| `Motion.Sixteenth` | 125 ms | A small part, a menu |
| `Motion.DottedSixteenth` | 187.5 ms | A dialog, a pane |
| `Motion.Eighth` | 250 ms | A row that moves |
| `Motion.Quarter` | 500 ms | A whole page |

`new Motion(TimeSpan.FromMilliseconds(300), bounce: .2)` creates your own.

## What controls do

A menu opens from its button, the thumb of a switch glides, and a hover fades when the pointer leaves. What the user drags or types is never animated, because it follows the hand. Scrolling is not animated either, unless you turn it on.

Change this for the whole app:

```csharp
var app = Application.Current;
app.Motions = app.Motions with { Speed = 1.5 };             // 1.5 times as fast
app.Motions = app.Motions with { Scroll = Motion.Eighth };  // the wheel scrolls smoothly
app.Motions = MotionSettings.None;                          // controls do not move
```

## Something that never stops

```csharp
new Icon(Icons.Warning).Opacity(() => .7 + .3 * Math.Sin(Clock.Seconds * 4));
```

A function that reads `Clock.Seconds` runs in each frame. It stops while nobody can see the visual. Use it rarely, because an app without it draws nothing when nothing changes.

## Less motion

Some people get dizzy from motion, and turn it off in the system. The framework respects that: visuals are at their new place at once, and what appears only fades. You do not have to check it. [Contrast, text size and reduced motion](readable.md) has more.

## Next step

That is all about the look. The next part makes the app [work for everybody](screen-readers.md).

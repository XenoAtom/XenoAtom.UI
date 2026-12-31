# Motion

<!-- given:
Application app = null!;
Visual pane = null!, details = null!, status = null!;
State<bool> isWide = new(true), isOld = new(false), isOpen = new(true);
sealed record Row(int Id);
sealed class RowView(State<Row> row) : Component { protected override Visual Build() => new TextBlock(() => $"{row.Value.Id}"); }
BindableList<Row> rows = null!;
TimeSpan now = default;
-->

> What the user does is there in the next frame. Something moves only when the app asks for it.

By default no control moves, fades or glides by itself: a hover ends at once, a step of the wheel jumps, and a menu is simply there. An app asks for motion in two ways:

- **For one visual**, with a `Motion`, as in the examples below. This is always done.
- **For all controls**, with one property of the theme:

```csharp
app.Use(app.Theme with { AnimatesControls = true });
```

| With `AnimatesControls` | It takes |
| :--- | :--- |
| The look of a state that ends, such as hover, fades | A sixteenth |
| The thumb of a switch and the mark of segments glide | A sixteenth |
| A step of the wheel, a page of a bar, a key and `ScrollIntoView()` have a way | An eighth |
| Menus, lists of a `Select`, popups and hints fade | A sixteenth, and a grace to close |
| A dialog grows from its owner, and a toast fades | An eighth |
| Another theme or skin fades, over the whole window | A sixteenth |

An app that follows the light and dark colors of the system says it for both themes, because one theme alone ends that:

```csharp
app.Use(Theme.Aubade with { AnimatesControls = true }, Theme.Nocturne with { AnimatesControls = true });
```

A part of a window can have a theme of its own, and so its own answer. Only the fade to another theme or skin needs the theme of the window too, because it covers everything in it.

When an app turns it off, the next action is there at once. What is on its way at this moment still arrives, in less than a second.

**Some things move in any case:** what repeats because it says something (a spinner, progress without an end, a caret), the progress that the machine tells in steps, and what a finger has thrown or pulled beyond an end.

`Application.ReducesMotion` is another question. It is for people whom motion disturbs, follows the system, and counts for everything, also for what the app asks for.

## What the app asks for

The value changes at once. Only the picture takes time.

```csharp
new HStack(pane.Width(() => isWide.Value ? 300 : 120), details.Animate(Motion.Eighth));  // Glides to each new place
new Plate(status).Opacity(() => isOld.Value ? .5 : 1);                                   // Fades as one picture
new If(() => isOpen.Value, () => new Plate(details))
    .Transition(Transition.Fade.And(Transition.Slide(0, 4)), Motion.Sixteenth);          // Comes and goes
new ForEach<Row, int>(rows, static r => r.Id, static r => new RowView(r)).Animate(Motion.Eighth);
```

- **`Animate`** makes a visual glide when the layout gives it another place. Its `Position` is the new one at once. A new target on the way starts from the place and the speed that the user sees. On a `ForEach`, each row glides too.
- **A visual that grows** shows more and more of its new picture, so a text never stretches. One that shrinks is small at once.
- **`Opacity`** says how visible a visual with all that is in it is. A change records nothing again.
- **The pointer finds what is seen**, not the target. A visual that glides away from under a resting pointer is not hovered any more. The inspector and pictures use the same places.
- **The hand wins:** when the size of the window changes, its content is at the new place at once.
- **Nobody saw it, so nothing moves:** what has changed in a hidden window, before the first frame, or for a visual that was not there, is at its place at once.
- **Less motion:** when the system asks for it, everything is at its place at once, what comes and goes only fades, and what repeats stands still.
- **A visual without effects costs nothing.** One with effects is recorded at its own corner, and then only its place changes.

## What comes and goes

`Transition` belongs to what decides about its content while the app runs, such as `If` and `ForEach`. `Fade`, `Slide(x, y)` and `Grow(scale)` can be combined with `And`, and coming and leaving can take different times.

- **What leaves is gone at once** for the app, the pointer, the keyboard and a screen reader, and the others take its room. Only its last picture stays until the end, below the rest.
- **What comes back** on the way goes on from where it is seen.
- **A secret** fades on the screen like the rest. A [picture for a tool](inspection.md#pictures) never has it.
- **What is there when the structure itself appears** comes without a transition. Otherwise a new page would come in pieces.

## In a renderer

A renderer draws one state and never asks for `AnimatesControls`. The framework makes the change smooth when an app wants it.

<!-- in: sealed class SwitchLook : ControlRenderer<Switch> { public override void Render(Switch control, DrawContext context) -->
```csharp
using (context.Moving(part: 1, new PointF64(control.IsOn ? 16 : 0, 0), Motion.Sixteenth))
{
    context.Fill(RectF64.FromSize(2, 2, 14, 14), 3, ThemeColor.Ink);     // The thumb of a switch
}
```

- **States are there at once**, and so is their end. With `AnimatesControls`, the old look fades on top of the new one in a sixteenth when a state ends. A control says with `FadingStates` which states do this, one bit for each. A renderer that shows no such state is not called for it.
- **`context.Moving(part, offset, motion)`** lets a part of a control glide, with `AnimatesControls`. The number says which part it is in the next drawing.
- **`context.Pulsing(pulse)`** repeats without the app: `Pulse.Blink` for a caret, `Pulse.Step` for one lamp of a spinner, `Pulse.Breathe` for a soft one. Blinks and steps draw a frame only when they change. One that nobody sees, such as in a part that is scrolled away, draws nothing.
- **`context.Looping(from, to, period)`** goes the same way again and again, always with the same speed: the piece of a progress bar that waits. It draws in each refresh of the display while somebody can see it. With reduced motion it stands in the middle of its way.
- **`context.Following(part, offset, longest)`** follows a value that the machine tells in steps. It goes evenly, and takes a little longer than the steps are apart, so it does not stop between them and does not lag behind a value that comes often. After a pause the first step takes the longest time, and steps that come meanwhile arrive with it. When the control gets another size, flow direction or renderer, it is at its new place at once. What answers the hand of the user is a `Moving`. `Theme.AnimatesControls` does not count for what repeats or follows, because the user has not asked for it.
- **`context.Passing(way)`** passes through places, each at its moment on the clock of the app: the curve of a scope, which moves with the time. It draws only while the way goes on and somebody can see it. One that is slow leaves out refreshes of the display, as long as a step is not longer than six tenths of a pixel and there are 60 frames a second. A very slow one draws only when it has moved an eighth of a pixel. When something else needs a frame, all ways come along in it. Two places with the same moment are a step, which costs one frame. With reduced motion it stays at each place until it is time for the next one.
- **`context.Sweeping(part, center, radius, start, end, longest)`** shows only a sector of what is drawn in it, and its two sides follow a value as with `Following`: the lit arc of a gauge. The angles are in radians, clockwise from the right.
- **`context.Turning(part, center, radius, angle, longest)`** turns what is drawn in it, and the angle follows a value: a needle. There can be no visual and no other part in it.
- **`context.Clipping(rect)`** cuts off what moves in it, and `Clipping(rect, lean)` does so with sides that lean.

<!-- in: sealed class WaitingLook : ControlRenderer<ProgressBar> { public override void Render(ProgressBar control, DrawContext context) -->
```csharp
using (context.Clipping(context.Bounds))
using (context.Looping(new PointF64(-40, 0), new PointF64(context.Bounds.Width, 0), Motion.Quarter))
{
    context.Fill(RectF64.FromSize(0, 0, 40, 4), ThemeColor.Signal);      // Comes in at one side and goes out at the other
}
```

## Each frame in the app

```csharp
new TextBlock("live").Opacity(() => .7 + .3 * Math.Sin(Clock.Seconds * 4));
```

A function that reads `Clock.Seconds` runs again in each frame, on the UI thread. It stops when nobody reads it, when its visual is scrolled away, when the visual or the window is hidden, and when the user wants less motion. A color is an exception: some visuals next to each other share a picture, and it goes on while any part of this can be seen. It stands still while a handler works, so use a `Pulse` for what must never stop.

## Time in note values

A `Motion` says how long something takes, and whether it bounces. All times are note values, so they fit each other. They follow `Theme.Tempo`: with 144 beats per minute everything is faster. These are the times with 120 beats:

| Motion | Time | For |
| :--- | ---: | :--- |
| `Motion.Grace` | 62.5 ms | A press, a menu that closes |
| `Motion.Sixteenth` | 125 ms | A pointer that leaves, the thumb of a switch, a menu that opens |
| `Motion.Eighth` | 250 ms | A pane that opens, a row that moves |
| `Motion.Quarter` | 500 ms | A page, a large plate |

`new Motion(duration, bounce)` makes another one, and `Motion.None` takes no time.

## The formula

`MotionCurve` is the way of one number to its target, as a formula of the time. Nobody counts frames, so a missed one changes nothing. It knows no visual, and a compositor or a game can use it too.

```csharp
var way = MotionCurve.Spring(from: 0, target: 200, speed: 0, start: now, TimeSpan.FromMilliseconds(250), bounce: 0, tolerance: .05);
var (place, speed) = way.GetPoint(now + TimeSpan.FromMilliseconds(100));

// Another target on the way: it goes on from there with the same speed.
way = MotionCurve.Spring(place, target: 80, speed, now + TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(250), bounce: 0, tolerance: .05);
```

| | For | On a new target |
| :--- | :--- | :--- |
| `Spring` | Everything that moves | Keeps its place and its speed |
| `Ease` | A way that must end at an exact time | Keeps both |
| `Linear` | A fade | Keeps its value, the speed changes at once |

- **`End`** is when it has arrived. A spring gets there when it stays within the `tolerance`, about twice its duration for a way of some hundred units. From then on it is exactly at `Target`.
- **The time** is a `TimeSpan` of any clock. The numbers are the same after a thousand years, because only the time since `Start` counts.
- **The formula of a spring** with the duration $d$, the bounce $b$, the way $y_0$ from the target and the speed $v_0$:

$$x(t) = \text{target} + e^{-\zeta\omega t}\left(y_0\cos\omega_d t + \frac{v_0 + \zeta\omega y_0}{\omega_d}\sin\omega_d t\right),\quad \omega = \frac{2\pi}{d},\ \zeta = 1 - b,\ \omega_d = \omega\sqrt{1-\zeta^2}$$

## Two threads

```mermaid
sequenceDiagram
    participant U as UI thread
    participant W as Window thread
    U->>W: Scene with the whole formula and its start
    loop until the last formula ends
        W->>W: Place at the time of this frame, draw
        W-->>U: Time of the last frame that was shown
    end
    Note over U: Sleeps, or works for a second
```

These rules are for everything that draws with `MotionCurve`, such as a compositor:

- **The scene has the whole formula with its absolute start.** The window thread only calculates it, and never makes one. So both threads know each place, and no message goes back and forth.
- **A motion starts with the first frame that is seen.** All motions of one scene are a batch. When its first frame comes late, the whole batch starts one frame before it. When drawing that frame takes long, such as the first one of a window, the next one goes on from there. So a slow frame does not eat the motion.
- **A frame that was not shown did not happen.** Its batches have not started, and the time of the last frame is that of the one before.
- **A new target starts from the last frame that was shown**, at the time of that frame. When more frames of the old scene were shown meanwhile, the new way has the same place and speed there, so nothing jumps back.
- **Nothing remembers a motion in a visual.** The window has a table for those with effects.
- **Only a [scroll](scrolling.md) belongs to the window thread.** The scene has its ends and what the app has written last, with a number. The window thread tells where the content goes, together with the number that it knows. So a place from before a write is ignored, and none comes back as a new target.
- **Each window of the system has its own time**, also a popup.

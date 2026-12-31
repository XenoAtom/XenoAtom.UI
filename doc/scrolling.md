# Scrolling

<!-- given:
Visual[] rows = [];
Visual drawing = null!, lastRow = null!;
ScrollViewer viewer = null!;
-->

```csharp
new ScrollViewer(new VStack(rows));                                       // Up and down
new ScrollViewer(drawing).Directions(ScrollDirections.Both);

new TextBlock(() => $"{viewer.Offset.Y:0} of {viewer.MaxOffset.Y:0}");    // A function can read where it is
viewer.ScrollBy(0, 200, Motion.Eighth);                                   // The app scrolls too
lastRow.ScrollIntoView();                                                 // As far as necessary, with some room around it
```

A scroll belongs to the window thread. So it follows the fingers and the wheel while a handler of the app works, at the rate of the display.

- **`Offset` is where the content goes.** A step of the wheel changes it once and at once, and the next frame shows it. With a [motion](motion.md) the picture gets there a moment later. An app that is busy hears only of the last place.
- **A visual that reads `Offset` while it is drawn** is drawn again for each step, and so is each row of a list that does this. When only a part of it counts, such as whether a row is at the edge, put this part into a `Computed`: `new Computed<bool>(() => viewer.Offset.Y > top)`. Then a visual runs again only when the answer changes. [`ui_explain`](agents.md) and the [log of changes](diagnostics.md#why-did-this-happen) tell who reads it.
- **A write of the app wins** over a scroll of the user that still rolls out. `Offset = …` is there at once. `ScrollTo` and `ScrollBy` take a [motion](motion.md).
- **An offset that the app calculates** cannot be changed by the user: the content goes back.
- **Everything in it is laid out and recorded**, so no part is missing while the app works, and a scroll records nothing again. Only what can be seen is drawn. This is right for a form or a page with some hundred rows. For more there are [lists](lists.md).

## What the user does

| With | It scrolls |
| :--- | :--- |
| A wheel | Three lines for each step, at once. Shift goes sideways |
| A touch pad | As far as the fingers go, and a little beyond the end |
| A finger on the display | The same, and it glides on. What it had pressed is canceled |
| The thumb of a bar | With the thumb. A press beside it goes one page, at once |
| Arrows, Page Up, Page Down, Home, End | When no control in it uses the key |
| Tab | To the control that gets the keyboard. A click never scrolls |

- **One in another one:** the inner one takes a gesture until its end, and keeps it. After a short pause the next gesture goes to the outer one.
- **With Ctrl, Alt or Meta** the wheel belongs to the app, for a zoom.
- **A visual that uses the wheel itself** returns `true` for `IsScrollTarget`, and sets `IsHandled` in `OnPointerScrolled`. What it does not handle scrolls what is around it, but then only when the app has time.
- **A popup goes with its control**, and closes when the control is scrolled away. One with a window of its own is at the new place at once, without the way.
- **No way by default:** after a step of the wheel, a page, a key and `ScrollIntoView()` the content is there in the next frame. An app that wants a short spring says `app.Motions = app.Motions with { Scroll = Motion.Eighth }`. What fingers do on a touch pad is there at once in any case.
- **Against a way:** a step or a finger that goes against what still glides ends it, and counts from what the user sees. A step also does not wait for what still comes back from beyond an end.
- **Less motion:** without a spring and without gliding on.
- **While it is disabled**, or behind a dialog, it does not scroll, and a finger that was on it lets go. When it is only disabled, what is around it scrolls.
- **It has the keyboard itself** only when nothing in it can have it, such as for a long text.

## Its look

The bars stand beside the content and only when something can scroll, so they never cover a control. `TimbreScrollViewer` and `TimbreScrollBar` can be [replaced](looks.md#renderers). A renderer of the bar draws the thumb in `context.Scrolling(bar)`, and then it moves without the app:

<!-- in: sealed class PlainScrollBar : ControlRenderer<ScrollBar> -->
```csharp
public override void Render(ScrollBar control, DrawContext context)
{
    using (context.Scrolling(control))
    {
        context.Fill(control.Thumb, 2, ThemeColor.InkOff);
    }
}
```

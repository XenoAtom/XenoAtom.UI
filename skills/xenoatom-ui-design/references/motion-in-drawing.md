# Motion in your own drawing

Draw the state of now. The framework takes the picture there, on another thread, so it stays smooth while your code works. All calls are on `DrawContext`, and what is drawn in the `using` moves.

```csharp
sealed class RoundSwitch : ControlRenderer<Switch>
{
    public override SizeHints Measure(Switch control, MeasureContext context) => new(new SizeF64(34, 18));

    public override void Render(Switch control, DrawContext context)
    {
        context.Surface(context.Bounds, 9, control.IsOn ? ThemeColor.Accent : ThemeColor.Well, Relief.Well);
        using (context.Moving(part: 1, new PointF64(control.IsOn ? 16 : 0, 0)))
        {
            context.Fill(RectF64.FromSize(2, 2, 14, 14), 7, control.IsOn ? ThemeColor.OnAccent : ThemeColor.Ink);
        }
    }
}
```

| Call | For |
| :--- | :--- |
| `Moving(part, offset)` | A part that glides after an action of the user, such as a thumb |
| `Following(part, offset, longest)` | A part that follows a value of the machine, which comes in steps |
| `Turning(part, center, radius, angle, longest)` | A needle. Radians, clockwise from the right |
| `Sweeping(part, center, radius, start, end, longest)` | The lit arc of a gauge |
| `Pulsing(Pulse.Breathe(Motion.Quarter, low: .4))` | A lamp. Also `Pulse.Blink`, `Pulse.Step` |
| `Looping(from, to, period)` | A piece that runs through again and again. Put `Clipping` around it |
| `Loop(picture, rect, color)` | A `LoopPicture`: marks that turn, move and fade, as in a spinner |

- What the hand drags does not glide: `control.IsPressed ? Motion.None : Motion.Eighth` as the last argument.
- `part` is a number that you choose. It says which part it is in the next drawing.
- A state fades when the control gives it a bit: `protected override int FadingStates => base.FadingStates | (IsOn ? 4 : 0)`. Hover has the 1, pressed the 2 of a `Pressable`.
- In a test nothing moves, unless `TestOptions.HasMotion` is set.
- These cost nothing in your code. `Clock.Seconds` runs your code in each frame: use it only when none of them fits.

## A spinner of your own

```csharp
var dots = new SpinnerLook(
    TimeSpan.FromSeconds(1),
    LoopMark.Dot(4).Ring(count: 8, radius: 8));
new Spinner { Look = dots };
```

More marks: `LoopMark.Arc`, `Bar`, `Tail`, `Wave`, `Icon`, with `.Turn`, `.Scale`, `.Opacity`, `.X`, `.Y`, `.Delay`, `.Row`, `.Grid`.

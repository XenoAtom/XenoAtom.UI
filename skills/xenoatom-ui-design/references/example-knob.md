# A drawn control with a renderer: a knob

A value that the user drags, with an arc and a needle, that an app can restyle from outside. The library has a `Dial` and a `Slider` already: use this for what they cannot do. Simpler: [example-control](example-control.md).

```csharp
using System.Globalization;
using XenoAtom.Drawing;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

public sealed partial class Knob : Control
{
    private static readonly KnobRenderer s_renderer = new();
    private PointF64 _hand;
    private double _dragged;

    [Bindable]
    public partial double Value { get; set; }                     // 0 to 1

    [Bindable]
    public partial bool IsPressed { get; private set; }

    protected override bool IsFocusable => true;

    protected override bool IsPointerTarget => true;

    protected override bool IsScrollTarget => IsFocused;          // otherwise the wheel scrolls the page around it

    protected override DragDirections TouchDrag => DragDirections.Vertical;     // a finger turns it, and does not scroll

    protected override ControlRenderer GetRenderer(Skin skin) => s_renderer;

    protected override void OnPointerPressed(ref PointerEvent e)
    {
        if (e.Button == PointerButton.Left)
        {
            Focus();
            (_hand, _dragged, IsPressed, e.IsHandled) = (e.GetPosition(this), Value, true, true);
        }
    }

    protected override void OnPointerMoved(ref PointerEvent e)
    {
        if (IsPressed)
        {
            var hand = e.GetPosition(this);
            var isFine = (e.Modifiers & KeyModifiers.Shift) != 0;
            _dragged = Math.Clamp(_dragged + (_hand.Y - hand.Y) / (isFine ? 2000 : 200), 0, 1);
            _hand = hand;
            Change(_dragged);
            e.IsHandled = true;
        }
    }

    protected override void OnPointerReleased(ref PointerEvent e) => IsPressed = false;

    protected override void OnPointerCanceled() => IsPressed = false;

    protected override void OnPointerScrolled(ref PointerEvent e) => e.IsHandled = IsFocused && Change(Value - e.Scroll.Y * .05);

    protected override void OnKeyDown(ref KeyEvent e)
    {
        double? value = e.Key switch
        {
            Key.Up or Key.Right => Value + .01,
            Key.Down or Key.Left => Value - .01,
            Key.Home => 0,
            Key.End => 1,
            _ => null,
        };
        if (value is { } next && e.Modifiers == KeyModifiers.None)
        {
            Change(next);
            e.IsHandled = true;
        }
    }

    protected override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.Slider;
        semantics.Value = $"{Value:P0}";
        semantics.Range = new SemanticRange(Value, Minimum: 0, Maximum: 1, Step: .01);
        semantics.Actions |= SemanticActions.Increase | SemanticActions.Decrease | SemanticActions.SetValue;
    }

    protected override bool OnAction(in SemanticRequest request) => request.Action switch
    {
        SemanticActions.Increase => Change(Value + .01),
        SemanticActions.Decrease => Change(Value - .01),
        SemanticActions.SetValue when double.TryParse(request.Value, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value) => Change(value),
        _ => base.OnAction(request),
    };

    protected override void OnReloaded(Visual old) => Bind.Value.TrySetValue(((Knob)old).Value);

    private bool Change(double value) => Bind.Value.TrySetValue(Math.Clamp(value, 0, 1));
}

public class KnobRenderer : ControlRenderer<Knob>
{
    private const double Start = .75 * Math.PI, Way = 1.5 * Math.PI;            // radians, clockwise from the right
    private readonly PathBuilder _arc = new();                                  // for one call, nothing of a control

    public override SizeHints Measure(Knob control, MeasureContext context)
    {
        var side = 48 * context.Sizes.TextScale;
        return new(context.RoundUp(new SizeF64(side, side)));
    }

    public override void Render(Knob control, DrawContext context)
    {
        var (center, radius, isOn) = (context.Bounds.Center, context.Bounds.Width / 2, control.IsEffectivelyEnabled);
        var angle = Start + control.Value * Way;
        var motion = control.IsPressed ? Motion.None : Motion.Eighth;           // never behind the hand
        var stroke = new Stroke(radius * .14) { Cap = LineCap.Butt };
        _arc.Clear();
        _arc.ArcAround(center, radius * .92, Start, Way);
        context.Recorder.Stroke(_arc, stroke, context.GetColor(isOn ? ThemeColor.LineStrong : ThemeColor.Line), context.Transform);
        using (context.Sweeping(part: 1, center, radius, Start, angle, motion))         // all is drawn, up to the angle it is seen
        {
            context.Recorder.Stroke(_arc, stroke, context.GetColor(isOn ? ThemeColor.Accent : ThemeColor.InkOff), context.Transform);
        }

        var cap = context.Bounds.Deflate(radius * .25);
        context.Surface(cap, cap.Width / 2, control.IsHovered && isOn ? ThemeColor.KeyHover : ThemeColor.Key, Relief.Key);
        using (context.Turning(part: 2, center, radius, angle, motion))                 // drawn to the right
        {
            context.Fill(RectF64.FromSize(center.X + radius * .3, center.Y - 1.5, radius * .35, 3), 1.5, isOn ? ThemeColor.Ink : ThemeColor.InkOff);
        }
    }

    protected override void DrawFocus(Knob control, DrawContext context) => context.FocusRing(context.Bounds, context.Bounds.Width / 2);
}
```

```csharp
new Knob { Name = "Gain" }.Value(gain);                       // gain is a State<double>: two-way
```

- **Motion:** `IsPressed ? Motion.None : Motion.Eighth`. A value that code sets glides, and one under the hand does not. `Eighth` takes 0.125 s, `Quarter` 0.25 s.
- **Only the user** comes through `Change`, never code that sets `Value`. So an event for a change by the user belongs there.
- **Another look:** a second `ControlRenderer<Knob>`, and `knob.Use(new LampKnob())`. What both need, such as `IsPressed`, is public in the control.
- **A screen reader** sends the value as text in the invariant culture, and as `request.Number` when it has a number.
- `TouchDrag` is needed: without it a finger scrolls the page around the knob.
- Lines are `Stroke` with `LineCap` and `LineJoin`, and `PathBuilder` has `MoveTo`, `LineTo`, `ArcAround(center, radius, start, sweep)`.
- An app with its own `Dial` and both namespaces needs `using Dial = MyApp.Dial;`.

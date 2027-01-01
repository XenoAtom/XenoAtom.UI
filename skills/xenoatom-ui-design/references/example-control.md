# A drawn control: five stars

It has a value to bind, pointer, keys, focus, a disabled look, a size that follows the text, and its meaning for screen readers.

```csharp
using XenoAtom.Drawing;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

public sealed partial class Rating : Visual
{
    [Bindable]
    public partial int Value { get; set; }

    protected override bool IsFocusable => true;

    protected override bool IsPointerTarget => true;

    private double Side => Math.Min(Size.Width / 5, Size.Height);

    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var side = 20 * context.Sizes.TextScale;
        return new(context.RoundUp(new SizeF64(5 * side, side)));
    }

    protected override void OnRender(DrawContext context)
    {
        var isOn = IsEffectivelyEnabled;
        var full = isOn ? ThemeColor.Accent : ThemeColor.InkOff;
        var empty = isOn ? ThemeColor.InkFaint : ThemeColor.Line;
        for (var i = 0; i < 5; i++)
        {
            var place = RectF64.FromSize(i * Side, 0, Side, Side);
            context.Icon(Icons.Star, place, i < Value ? full : empty);
        }

        if (IsFocused && Window is { IsFocusVisible: true })
        {
            context.FocusRing(context.Bounds, 4);
        }
    }

    protected override void OnPointerPressed(ref PointerEvent e)
    {
        if (e.Button == PointerButton.Left)
        {
            Change((int)(e.GetPosition(this).X / Side) + 1);
            e.IsHandled = true;
        }
    }

    protected override void OnKeyDown(ref KeyEvent e)
    {
        var step = e.Key switch
        {
            Key.Right or Key.Up => 1,
            Key.Left or Key.Down => -1,
            _ => 0,
        };
        if (step != 0)
        {
            Change(Value + step);
            e.IsHandled = true;
        }
    }

    protected override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.Slider;
        semantics.Value = $"{Value} of 5 stars";
        semantics.Range = new SemanticRange(Value, Minimum: 0, Maximum: 5, Step: 1);
        semantics.Actions |= SemanticActions.Increase | SemanticActions.Decrease;
    }

    protected override bool OnAction(in SemanticRequest request) => request.Action switch
    {
        SemanticActions.Increase => Change(Value + 1),
        SemanticActions.Decrease => Change(Value - 1),
        _ => base.OnAction(request),
    };

    protected override void OnReloaded(Visual old) => Change(((Rating)old).Value);

    private bool Change(int value) => Bind.Value.TrySetValue(Math.Clamp(value, 0, 5));
}
```

```csharp
new Rating { Name = "Rating" }.Value(stars);                 // stars is a State<int>: two-way
```

- `OnRender` reads `Value`, `IsFocused` and `IsEffectivelyEnabled`, so it runs again when they change.
- `IsFocusVisible` is true after a key and false after a click.
- The name comes from the app. `Describe` adds the role and the value.
- `InkOff` and `Line` are for the disabled look. `ControlContract.Verify(static () => new Rating().Name("Rating"))` finds a state that you forgot.

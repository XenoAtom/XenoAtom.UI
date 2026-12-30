# Controls

A class that derives from `Visual` measures, arranges and draws itself. Use it for something with one look, such as a chart. A class that derives from `Control` leaves this to a [renderer](looks.md#renderers).

```csharp
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

public sealed partial class Steps : Visual
{
    [Bindable]
    public partial int Count { get; set; } = 8;

    [Bindable]
    public partial int Value { get; set; }

    protected override bool IsPointerTarget => true;

    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(Count * 16 - 4, 12));

    protected override void OnRender(DrawContext context)
    {
        for (var i = 0; i < Count; i++)
        {
            context.Fill(RectF64.FromSize(i * 16, 0, 12, 12), 3, i < Value ? ThemeColor.Accent : ThemeColor.Well);
        }
    }

    protected override void OnPointerPressed(ref PointerEvent e)
    {
        Value = (int)(e.Position.X / 16) + 1;
        e.IsHandled = true;
    }

    protected override void Describe(ref Semantics semantics) => (semantics.Role, semantics.Value) = (Role.Group, $"{Value} of {Count}");
}
```

- **Properties:** write `[Bindable]` and `partial`, and make the class `partial`. The generator of XenoAtom.Reactive writes the property, and the one of XenoAtom.UI the methods, such as `new Steps().Count(16).Value(state)`.
- **Updates:** there is nothing to declare. `OnRender` reads `Value`, so a new value draws again. `OnMeasure` reads `Count`, so a new count also measures again.
- **Writes:** set properties in handlers. The methods for the phases only read.
- **Memory:** the phases run often. Do not create objects in them. The contexts are structs that live only during the call.
- **Input:** an event goes to the visual below the pointer, then to its parents until one sets `IsHandled`. Who handles a press gets all events until the button is released. Keys go to the visual with the focus, which needs `IsFocusable`. [Input](input.md) has the rest, and events of your own.
- **Inspection:** tools find the public properties by name. The generator writes `VisitProperties` for them, with a text for numbers, `bool`, enums, `string`, colors, sizes, and each type with `IParsable<T>`. Another type is shown and cannot be set. A class that writes `VisitProperties` itself keeps its own.
- **Accessibility:** `Describe` says what the visual is, for screen readers and for [tests](testing.md). `OnAction` does what they ask for, and returns whether it did. [Inspection](inspection.md) shows both from outside.

A visual with others in it calls `AddChild` and `RemoveChild`, or derives from `Panel`.

## A control with a renderer

```csharp
using XenoAtom.UI.Rendering;

public sealed partial class Lamp : Control
{
    [Bindable]
    public partial bool IsOn { get; set; }

    protected override ControlRenderer GetRenderer(Skin skin) => LampRenderer.Default;
}

public class LampRenderer : ControlRenderer<Lamp>
{
    public static LampRenderer Default { get; } = new();

    public override SizeHints Measure(Lamp control, MeasureContext context) => new(new SizeF64(12, 12));

    public override void Render(Lamp control, DrawContext context)
        => context.Fill(context.Bounds, 6, control.IsOn ? ThemeColor.Signal : ThemeColor.Well);
}
```

`Use` can now replace the renderer from outside, as for a control of the library. A control that is pressed derives from `Pressable`, which has the pointer and the keys of a button. [A new control](new-control.md) shows one with all its states.

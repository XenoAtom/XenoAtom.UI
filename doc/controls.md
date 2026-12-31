# Controls

<!-- given: Task SaveAsync() => Task.CompletedTask; -->

A class that derives from `Visual` measures, arranges and draws itself. Use it for something with one look, such as a chart. A class that derives from `Control` leaves this to a [renderer](looks.md#renderers).

```csharp
using XenoAtom.Drawing;
using XenoAtom.UI;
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
        Value = (int)(e.GetPosition(this).X / 16) + 1;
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
- **Inspection:** tools find the public properties by name. The generator writes `VisitProperties` for them, with a text for numbers, `bool`, enums, `string`, colors, sizes, and each type with `IParsable<T>`. Another type is shown and cannot be set. The value in the declaration is the default. When your constructor sets another one, state it with `[DefaultValue(…)]`. A class that writes `VisitProperties` itself keeps its own. A [`PropertyGrid`](values.md#many-values) can show them, too.
- **Accessibility:** `Describe` says what the visual is, for [screen readers](screen-readers.md) and for [tests](testing.md). `OnAction` does what they ask for, and returns whether it did. [Inspection](inspection.md) shows both from outside.

A visual with others in it calls `AddChild` and `RemoveChild`, or derives from `Panel`.

## Icons

```csharp
var save = new Command("Save", SaveAsync) { Icon = Icons.Save, Gesture = KeyGesture.Primary(Key.S) };

new Button(save);                                  // the icon and the text
Button.IconOnly(save);                             // a square, with the text in its tooltip
new MenuItem(save);                                // the icon in front of the text
new Icon(Icons.Warning).Color(ThemeColor.CautionInk);
```

`Icons` has 181 icons in the style of Timbre, each as a property, and a native application contains only those that it names. An icon has the color of the text around it, is sharp at each scale, and grows with `Theme.TextScale`. One that shows a direction, such as `Icons.ChevronRight`, is mirrored where the text goes from right to left.

- **Its name:** beside a word, a screen reader says nothing about it. Give a button with only an icon a `Name`; `Button.IconOnly` does it.
- **Its size** is 16, or 14 in a button and other labels. Set `Width` and `Height` for another one.
- **In a renderer** or a visual of your own: `context.Icon(Icons.Check, place, color)`.
- **Your own icons** are an `IconData` with a path of SVG. [The tool](../eng/icons/readme.md) writes a class like `Icons` from your SVG files.

## A control with a renderer

```csharp
using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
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

## A control with a number

This one shows a number in a ring, and the arrow keys change it. A dial, a rating and a timer begin like this.

```csharp
using System.Globalization;
using XenoAtom.Drawing;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

public sealed partial class Ring : Control
{
    [Bindable]
    public partial double Value { get; set; }

    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? Changed;

    protected override bool IsFocusable => true;

    protected override ControlRenderer GetRenderer(Skin skin) => RingRenderer.Default;

    protected override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.Slider;
        semantics.Value = $"{Value:0} %";
        semantics.Range = new SemanticRange(Value, Minimum: 0, Maximum: 100, Step: 5);
        semantics.Actions |= SemanticActions.Increase | SemanticActions.Decrease | SemanticActions.SetValue;
    }

    protected override bool OnAction(in SemanticRequest request)
    {
        double? value = request.Action switch
        {
            SemanticActions.Increase => Value + 5,
            SemanticActions.Decrease => Value - 5,
            SemanticActions.SetValue => request.Number ?? (double.TryParse(request.Value, CultureInfo.InvariantCulture, out var number) ? number : null),
            _ => null,
        };
        return value is { } next ? Change(next) : base.OnAction(request);
    }

    // After hot reload, a person finds what they have changed.
    protected override void OnReloaded(Visual old) => Bind.Value.SetByUser(((Ring)old).Value);

    protected override void OnKeyDown(ref KeyEvent e)
    {
        if (e.Modifiers == KeyModifiers.None && e.Key is Key.Up or Key.Down)
        {
            e.IsHandled = true;
            Change(Value + (e.Key == Key.Up ? 5 : -5));
        }
    }

    private bool Change(double value)
    {
        if (!double.IsFinite(value) || !Bind.Value.CanBeWritten())
        {
            return false;
        }

        Bind.Value.SetByUser(Math.Clamp(value, 0, 100));
        Raise(ChangedEvent);
        return true;
    }
}

public class RingRenderer : ControlRenderer<Ring>
{
    public static RingRenderer Default { get; } = new();

    public override SizeHints Measure(Ring control, MeasureContext context)
    {
        // The widest number, so that the size stays while the number changes.
        var side = context.MeasureText("100 %", TextKind.Numeric).Width + 24;
        return new SizeHints(context.RoundUp(new SizeF64(side, side)));
    }

    public override void Render(Ring control, DrawContext context)
    {
        var (bounds, isOn) = (context.Bounds, control.IsEffectivelyEnabled);
        var path = Keep(control, static () => new PathBuilder());
        path.Clear().ArcAround(bounds.Center, (bounds.Width / 2) - 3, -Math.PI / 2, 2 * Math.PI * control.Value / 100);
        context.Outline(bounds.Deflate(1), bounds.Width / 2, 4, isOn ? ThemeColor.Rest : ThemeColor.Line);
        context.Recorder.Stroke(path, new Stroke(4), context.GetColor(isOn ? ThemeColor.Accent : ThemeColor.InkOff), context.Transform);

        var height = context.Sizes.GetText(TextKind.Numeric).LineHeight;
        using UIText text = $"{control.Value:0} %";
        context.Text(text.Characters, new RectF64(0, (bounds.Height - height) / 2, bounds.Width, (bounds.Height + height) / 2), TextKind.Numeric, isOn ? ThemeColor.Ink : ThemeColor.InkOff, TextAlign.Center);
    }
}
```

- **Texts:** `context.Text` writes in the fonts and the sizes of the theme, and `MeasureText` says how large a text gets. `UIText` puts a number into memory that is used again, and a string would be made for each picture. For a text with several styles, or one that somebody selects, put a `TextBlock` into the control.
- **Curves:** `context.Recorder` has all that XenoAtom.Drawing can draw. Give `context.Transform` to each of its methods. `Keep` has a place in each control for what costs memory, such as the path.
- **A value that follows a function** cannot be written: `new Ring().Value(() => cpu.Load)`. `CanBeWritten` asks for this, and `SetByUser` leaves such a value as it is. A write to the property would throw.
- **`Describe` and `OnAction` belong together:** a slider with a range has `Increase`, `Decrease` and `SetValue`. A screen reader gives a number in `Number`, and a test or an agent a text in `Value`, which is in the invariant culture for what has a range.
- **What a renderer draws is in no tree,** so say it in `Describe`. A visual in the control is a thing of its own there: a `TextBlock` for the number would be read once more. Only a button and others that take their name from their content take in its texts, and the visuals of a [`ComposedRenderer`](looks.md#a-look-made-of-visuals) are in no tree.

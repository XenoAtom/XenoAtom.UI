---
title: A control of your own
---

# A control of your own

Most of the time, you combine existing controls. If that is not enough, draw your own.

<!-- given:
State<int> stars = new(3);
-->

```csharp
sealed partial class PersonCard : Component
{
    [Bindable]
    public partial string? PersonName { get; set; }

    [Bindable]
    public partial string? City { get; set; }

    protected override Visual Build() => new Plate(new VStack(
        new TextBlock(() => PersonName).Kind(TextKind.Title),
        new TextBlock(() => City).Color(ThemeColor.InkSoft))).Padding(12);
}
```

```csharp
var card = new PersonCard().PersonName("Ada").City("London");
```

![A card with the name Ada and the city London](../img/shots/own-control-light.webp)

`[Bindable]` makes a property that others can bind to, and a method with the same name for building a tree. The class and the property must be `partial`, because a source generator writes the rest.

## Which base class?

| You want to | Derive from |
| :--- | :--- |
| Combine existing controls | `Component` |
| Draw something with one look | `Visual` |
| Draw something whose look an app can replace | `Control`, with a [renderer](own-renderer.md) |
| Arrange other visuals | `Panel` |

## Draw it yourself

Five stars that can be clicked:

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
new Rating { Name = "Rating" }.Value(stars);
```

![Five stars, three of them blue](../img/shots/own-control-rating-light.webp)

- **`OnMeasure`** says how large it wants to be. With `TextScale`, it grows with the text that the user has chosen. `RoundUp` makes whole pixels, also on a display with a scale of 125 %.
- **`OnRender`** draws it. It reads `Value`, `IsFocused` and whether the control is enabled, so it runs again when one of them changes. The ring only appears for people who use the keyboard.
- **`Describe` and `OnAction`** are for [screen readers](screen-readers.md) and tests.
- **`TrySetValue`** changes the value, also the `State<int>` it is bound to.
- **`OnReloaded`** keeps what the user has chosen when hot reload creates the control again.

## An event

```csharp
public sealed partial class Turner : Visual
{
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? Turned;

    protected override void OnPointerPressed(ref PointerEvent e)
    {
        Raise(TurnedEvent);
        e.IsHandled = true;
    }
}
```

`RoutedEvent` also lets a parent listen, as with the events of the library.

## Did you think of everything?

One test checks the keyboard, screen readers, high contrast, text size and more:

```csharp
using XenoAtom.UI;
using XenoAtom.UI.Testing;

ControlContract.Verify(static () => new Rating().Name("Rating"));
```

The message lists every rule the control breaks. The first version of the stars above got this one:

```text
Rating does not do what each control must:
- Actions: The arrow up does not make its number larger.
- Looks: It looks the same when it is disabled in the skin of Timbre with Marcato
```

## Next step

`OnRender` can run in every frame. [Speed and memory](performance.md) says what that means for your code.

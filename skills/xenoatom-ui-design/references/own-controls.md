# Own controls

| You want to | Derive from |
| :--- | :--- |
| Combine ready controls | `Component` |
| Draw something | `Visual` |
| Draw something that apps can restyle | `Control` with a `ControlRenderer<T>` |
| Something that is pressed, drawn by a renderer | `Pressable` |
| Arrange other visuals | `Panel`, see [own-layout](own-layout.md) |

```csharp
public sealed partial class PersonCard : Component
{
    [Bindable]
    public partial string? PersonName { get; set; }

    protected override Visual Build() => new Plate(
        new TextBlock(() => PersonName).Kind(TextKind.Title)).Padding(12);
}
```

```csharp
new PersonCard().PersonName(() => person.Name);              // the fluent methods are generated
```

- `[Bindable]` needs `partial` on the property, the class and all classes around it.
- `Build` runs once. Read what changes in functions.
- There is no `OnXChanged`: compute from the property where it is used, or react with `.Watch(() => PersonName, name => …)` on a visual in `Build`.

Usings: `XenoAtom.Drawing`, `XenoAtom.UI`, `XenoAtom.UI.Controls`, `XenoAtom.UI.Input`, `XenoAtom.UI.Accessibility`, and `XenoAtom.UI.Rendering` for `MeasureContext`, `DrawContext` and renderers.

## Members of a drawn visual

| Override | For |
| :--- | :--- |
| `OnMeasure(MeasureContext)` | The wanted size: `new SizeHints(context.RoundUp(size))` |
| `OnRender(DrawContext)` | [Drawing](drawing.md) |
| `IsFocusable => true` | Tab reaches it, and it gets keys |
| `IsPointerTarget => true` | It gets the pointer, also where nothing is drawn |
| `IsScrollTarget => IsFocused` | It gets the wheel also in a `ScrollViewer`, here only with the focus |
| `OnPointerPressed(ref PointerEvent e)`, `…Moved`, `…Released`, `…Scrolled`, `OnPointerCanceled()` | After a handled press it gets all moves until the release |
| `OnKeyDown(ref KeyEvent e)`, `OnTextInput(in TextInputEvent e)` | Keys by name, and typed text |
| `Describe(ref Semantics)`, `OnAction(in SemanticRequest)` | Role, name, value and actions for screen readers and tests |
| `OnAttached()`, `OnDetached()` | It enters and leaves a window: start and stop what it needs |
| `OnReloaded(Visual old)` | Keep what the user has changed after hot reload |

- Set `e.IsHandled = true` for what you used. Leave Tab, Esc and unknown keys alone.
- `e.GetPosition(this)` has the place. `e.Button == PointerButton.Left`.
- Write your own value with `Bind.Value.TrySetValue(x)`: it also reaches the state that it is bound to, and returns `false` when that is read-only.
- Each thing that the pointer does needs a key or an action too.

## An event

```csharp
public sealed partial class Turner : Visual
{
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? Turned;

    protected override bool IsPointerTarget => true;              // without it the pointer goes to what is behind

    protected override void OnPointerPressed(ref PointerEvent e)
    {
        Raise(TurnedEvent);
        e.IsHandled = true;
    }
}
```

`new Turner().OnTurned(_ => count.Value++)`. Raise it for the user, not when code sets a value.

## With a renderer

```csharp
public sealed partial class Lever : Pressable
{
    [Bindable]
    public partial bool IsOn { get; set; }

    protected override ControlRenderer GetRenderer(Skin skin) => s_renderer;

    protected override void OnPress() => Bind.IsOn.TrySetValue(!IsOn);

    protected override void OnReloaded(Visual old) => Bind.IsOn.TrySetValue(((Lever)old).IsOn);

    protected override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.Switch;
        semantics.Actions |= SemanticActions.Toggle;
        semantics.Toggle = IsOn ? SemanticToggle.On : SemanticToggle.Off;
    }

    private static readonly LeverRenderer s_renderer = new();
}

public class LeverRenderer : ControlRenderer<Lever>
{
    public override SizeHints Measure(Lever control, MeasureContext context)
        => new(context.RoundUp(new SizeF64(2 * context.Sizes.Icon, context.Sizes.Icon)));

    public override void Render(Lever control, DrawContext context)
    {
        var (bounds, isEnabled) = (context.Bounds, control.IsEffectivelyEnabled);
        var radius = bounds.Height / 2;
        if (control.IsOn && isEnabled)
        {
            context.Fill(bounds, radius, ThemeColor.Accent);
        }
        else
        {
            context.Surface(bounds, radius, ThemeColor.Well, Relief.Well);
        }

        var cap = RectF64.FromSize(control.IsOn ? bounds.Right - bounds.Height : 0, 0, bounds.Height, bounds.Height).Deflate(3);
        context.Fill(cap, cap.Height / 2, !isEnabled ? ThemeColor.InkOff : control.IsOn ? ThemeColor.OnAccent : ThemeColor.Ink);
    }
}
```

- A `Control` measures and draws only in its renderer: its own `OnMeasure` and `OnRender` are sealed.
- The ring of the focus is drawn for you. Another shape: `protected override void DrawFocus(Lever control, DrawContext context)`.
- An app replaces the look with `.Use(new OtherLever())`, where `OtherLever : ControlRenderer<Lever>`.
- Dragged, turned, with a range: [example-knob](example-knob.md).

Check it: `ControlContract.Verify(() => new Lever().Name("Pump"))` and `StateSheet.Capture`, skill `xenoatom-ui-testing`. More: <https://xenoatom.github.io/ui/docs/own-control.md>

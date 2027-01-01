# Renderers, looks and skins

A control has the behavior, a renderer the drawing. Change only the part that you need:

```csharp
sealed class FlatButton : TimbreButton                        // Timbre is the default skin
{
    protected override void DrawFace(Button control, DrawContext context)
    {
        var color = control.IsPressed ? ThemeColor.KeyDown
            : control.IsHovered ? ThemeColor.KeyHover
            : ThemeColor.Key;
        context.Fill(context.Bounds, GetRadius(context), color);
    }
}
```

```csharp
toolbar.Use(new FlatButton());                                // these buttons
Application.Current.Use(new FlatButton());                    // all
```

The parts of a Timbre renderer: `DrawFace` (body), `DrawCap` (thumb), `DrawMark` (tick, line), `DrawFocus`, `GetInk` (color of text and icon).

## The whole drawing

```csharp
sealed class RailButton : ControlRenderer<Button>
{
    public override SizeHints Measure(Button control, MeasureContext context)
        => context.Content(control, new InsetsF64(12, 0), TextKind.Body)
            .AtLeast(new SizeF64(0, context.Sizes.Control));

    public override void Render(Button control, DrawContext context)
    {
        var bounds = context.Bounds;
        if (control.IsPressed)
        {
            context.Fill(bounds, ThemeColor.KeyDown);
        }

        context.Fill(new RectF64(0, 0, 3, bounds.Bottom), control.IsHovered ? ThemeColor.Accent : ThemeColor.Line);
        context.Content(control, control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
    }
}
```

- It reads `IsHovered`, `IsPressed`, `IsFocused`, `IsEffectivelyEnabled` and is drawn again when they change.
- The ring for the focus is drawn for you. Override `DrawFocus` to change it.
- It must look right when hovered, pressed, disabled, focused, in all three themes.
- An object that is expensive for one control: `Keep(control, () => …)`. Never a field.
- All calls: [drawing](drawing.md).

## Built from visuals

```csharp
sealed class BadgeButton : ComposedRenderer<Button>
{
    protected override Visual Build(Button button) => new HStack(
        new Icon(Icons.Star).Color(() => button.IsHovered ? ThemeColor.AccentInk : ThemeColor.InkSoft),
        Part(button, () => button.Content)).Spacing(6).Margin(new InsetsF64(8, 4));
}
```

`Build` runs once for each control. `Part` is the place of its content. Drawing costs less when there are hundreds.

## Ready looks

`ProgressBarLooks`, `MeterLooks` and `SpinnerLooks` have many. Change numbers: `new ProgressBarLook { Height = 12, Radius = 3 }`. Your own drawing: derive from `ProgressBarLook` (`DrawRest`, `DrawFill`, as if all were done) or `MeterLook`.

## A skin

```csharp
sealed class RailSkin : Skin
{
    private readonly RailButton _button = new();

    public override ControlRenderer<Button> GetButton(Button button) => _button;
}
```

`app.Use(new RailSkin())`. What it does not override keeps the default look. `DraftSkin` is a ready second one with thin lines.

More: <https://xenoatom.github.io/ui/docs/own-renderer.md>, <https://xenoatom.github.io/ui/docs/gauges.md>

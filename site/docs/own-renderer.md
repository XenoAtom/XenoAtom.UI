---
title: Custom renderers
---

# Custom renderers

A renderer changes how a control looks. The control still handles clicks, keys and screen readers.

<!-- given:
Command save = new("Save", static () => { }), copy = new("Copy", static () => { });
-->

```csharp
sealed class FlatButton : TimbreButton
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
var buttons = new HStack(new Button(save), new Button(copy)).Spacing(8);
buttons.Use(new FlatButton());
```

![Two flat buttons without light and shade](../img/shots/own-renderer-light.webp)

`TimbreButton` is the default renderer of a button. `FlatButton` only replaces its background, so the text, the icon and the focus ring stay.

## Start with the smallest change

| You want to change | Do this |
| :--- | :--- |
| The height or the corners of buttons | [`ButtonStyle`](own-theme.md) |
| One part of a control | Derive from its Timbre renderer, as above |
| The whole drawing | Derive from `ControlRenderer<T>` |
| What the control is made of | Derive from `ComposedRenderer<T>` |
| A progress bar, a meter or a spinner | Give it another [`Look`](gauges.md) |
| All controls | Write a [skin](themes.md) |

The Timbre renderers use the same names for the same parts: `DrawFace`, `DrawCap`, `DrawMark`, `DrawFocus` and `GetInk`.

## Draw all of it

This button looks like an entry in a side bar:

```csharp
sealed class RailButton : ControlRenderer<Button>
{
    public override SizeHints Measure(Button control, MeasureContext context)
        => context.Content(control, new InsetsF64(12, 0), TextKind.Body)
            .AtLeast(new SizeF64(0, context.Sizes.Control));

    public override void Render(Button control, DrawContext context)
    {
        var bounds = context.Bounds;
        var rail = new RectF64(bounds.Left, bounds.Top, bounds.Left + 3, bounds.Bottom);
        if (control.IsPressed)
        {
            context.Fill(bounds, ThemeColor.KeyDown);
        }

        context.Fill(rail, control.IsHovered ? ThemeColor.Accent : ThemeColor.Line);
        var ink = control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff;
        context.Content(control, ink);
    }
}
```

```csharp
var bar = new VStack(new Button("Inbox"), new Button("Archive")).Use(new RailButton());
```

![Two entries, each with a thin line at its left](../img/shots/own-renderer-rail-light.webp)

- **`Measure`** returns the size. Use `context.Sizes` instead of fixed numbers, so the density and the text size work.
- **`Render`** draws the current state. When a value that it has read changes, it runs again.
- **`context.Content`** measures and draws what the button contains.

A renderer only reads. If it sets a property, you get an exception.

## Build it from visuals

If you prefer panels and text to drawing, compose the control:

```csharp
sealed class BadgeButton : ComposedRenderer<Button>
{
    protected override Visual Build(Button button) => new HStack(
        new TextBlock(() => button.IsHovered ? "●" : "○").Color(ThemeColor.AccentInk),
        Part(button, () => button.Content)).Spacing(6).Margin(new InsetsF64(8, 4));
}
```

```csharp
new Button("Record").Use(new BadgeButton());
```

`Build` runs once for each button, so read what changes in a function. `Part` is the place for the content of the button. For a control that appears hundreds of times, drawing is cheaper.

## Before you ship it

Check these states, because each one is easy to forget:

- [ ] The pointer is over it, and it is pressed
- [ ] It is disabled
- [ ] It has the focus, after <kbd>Tab</kbd>
- [ ] Light, dark and high contrast
- [ ] The text size at 200 %

A [test](small-app.md) can draw all of them into one picture.

## Next step

You did not write any animation here, but the hover still fades. [Animations](motion.md) explains why.

---
title: Controls and renderers
---

# Controls and renderers

A control defines what it does, and a renderer defines how it looks. So you can change the look of a button without writing a new button.

<!-- given:
Command save = null!;
-->

```csharp
sealed class PillButton : ControlRenderer<Button>
{
    public override void Render(Button control, DrawContext context)
    {
        var (color, ink) = control switch
        {
            { IsEffectivelyEnabled: false } => (ThemeColor.Well, ThemeColor.InkOff),
            { IsHovered: true } => (ThemeColor.AccentHover, ThemeColor.OnAccent),
            _ => (ThemeColor.Accent, ThemeColor.OnAccent),
        };
        context.Fill(context.Bounds, context.Bounds.Height / 2, color);
        context.Content(control, ink);
    }
}
```

```csharp
var usual = new Button(save).Primary();
var round = new Button(save).Use(new PillButton());
```

![The same button twice: with the default look, and as a pill](../img/shots/control-parts-light.webp)

Both are a `Button`. They run the same command, respond to <kbd>Enter</kbd> and <kbd>Space</kbd>, and a screen reader says "Save" for both. Only the drawing is different.

## Who does what

| Part | Defines | In the example |
| :--- | :--- | :--- |
| **Control** | Its values, its name, what a click or a key does | `Button` |
| **Renderer** | Its size, and how it is drawn | `PillButton` |
| **Theme** | The colors and sizes behind the names | `ThemeColor.Accent` is blue |
| **Skin** | Which renderer each control uses | The default skin is called Timbre |

Most apps only change the theme. Some add a renderer for one control, and very few need a skin.

## Rendering follows values too

`Render` reads `control.IsHovered`, so the button is drawn again when the pointer enters or leaves. There is nothing to invalidate. It is the same rule as for a [text with a function](values.md#read-in-a-function).

One renderer object draws every button that uses it. So it must not store anything about a single button: everything it needs is in `control`.

## The nearest one wins

`Use` works on a visual, on a window and on the app:

```csharp
// All buttons of the app
Application.Current.Use(new PillButton());

// The buttons in this bar
var bar = new HStack(new Button("Cut"), new Button("Copy")).Use(new PillButton());
```

A button first looks for a renderer on itself, then on its parents, on the window, and on the app. A [skin](themes.md) can be set in the same places. Where both are set, the renderer wins, but a skin that is nearer to the button wins over a renderer further out.

## Visuals without a renderer

A `TextBlock`, an `Icon` or a panel does not need a renderer. The same goes for small things you draw yourself: derive them from `Visual` instead of `Control`.

## Next step

[Themes and skins](themes.md) shows how to change the whole app at once.

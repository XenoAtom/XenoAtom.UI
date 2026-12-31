---
title: Controls and renderers
---

# Controls and renderers

A control knows what it does, and a renderer knows how it looks. So you can change the look of a button without writing a button.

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

![The same button twice: once in the usual look, once as a pill](../img/shots/control-parts-dark.webp)

Both are the same `Button`. Both have the same command, react to <kbd>Enter</kbd> and <kbd>Space</kbd>, and say "Save" to a screen reader. Only the drawing is another one.

## Who knows what

| Part | Knows | In the example |
| :--- | :--- | :--- |
| **Control** | Its values, what a click and a key do, its name | `Button` |
| **Renderer** | How large it is, and how it is drawn | `PillButton` |
| **Theme** | The colors and sizes behind the names | `ThemeColor.Accent` is blue |
| **Skin** | Which renderer each control gets | The built-in one is called Timbre |

This order is also the order from rare to often: most apps only change the theme, some a renderer, and few write a skin.

## A renderer reads, like all functions

`Render` reads `control.IsHovered`. So the button is drawn again when the pointer comes and when it goes, and you did not have to say so. It is the same rule as for a [text with a function](values.md#read-in-a-function).

One renderer object draws all buttons that use it. So it keeps nothing about one of them: all that it needs is in `control`.

## The nearest one counts

`Use` works on a visual, on a window and on the app:

```csharp
Application.Current.Use(new PillButton());              // all buttons of the app
var bar = new HStack(new Button("Cut"), new Button("Copy")).Use(new PillButton());   // the buttons in here
```

A button asks for its renderer from the inside to the outside: first itself, then what it stands in, up to the window and the app. When nobody has one, the skin decides.

## Visuals without a renderer

A `TextBlock`, a panel or an `Image` has only one way to look, so it has no renderer. The same is true for small things that you draw yourself: they derive from `Visual`, and not from `Control`.

## Next step

[Themes and skins](themes.md) changes the look of everything at once.

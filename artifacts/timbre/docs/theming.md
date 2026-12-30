# Themes and skins

> One verb: `Use`.

A control says what it is. A renderer says how it looks. A theme says which colors, sizes and times renderers use. Each can change without the others.

| You want | You change | It takes |
|---|---|---|
| Another accent, density, tempo | The theme | One line |
| Other sizes for some buttons | A style, for a part of the window | One line |
| Another cap on a slider | One method of a renderer | A few lines |
| Another button | A renderer | A small class |
| Everything | A skin | A class with a method for each control |

```csharp
app.Use(Theme.Nocturne.WithAccent(Color.FromOklch(.74, .15, 152)));   // colors
app.Use(app.Theme with { Density = Density.Compact, Tempo = 144 });    // sizes and times
app.Use(app.Theme with { AnimatesControls = true });                   // controls glide and fade
toolbar.Use(new ButtonStyle { Height = 24, Radius = 3 });              // some buttons
pin.Use(RailButton.Default);                                           // one button
app.Use(new DraftSkin());                                              // everything
```

## A theme

- It names roles, never controls: `accent`, `well`, `ink-soft`. There is no color for the hover of a button.
- It is made from two colors: `Theme.FromSeed(accent, signal, isDark)`. The lightness of each role is fixed.
- The tokens of this system and the fields of `Theme` have the same names: `color.ink-soft` is `ThemeColor.InkSoft`, `space.md` is `Spacing.Md`.

## A renderer keeps five promises

1. Rest, hover, pressed, focus, selected, off and error look different, and one of the differences is not a color.
2. The focus is visible at a contrast of 3 : 1. The framework draws the ring, unless the renderer says that it does.
3. It takes colors by role, so it works in the three themes.
4. The area to press is at least 24 by 24.
5. It draws the state. It counts no frames.

## A skin

Draft is the test of all this. It draws the same controls with lines of one unit, like a technical drawing, and no app knows it. A control is finished only when Draft can draw it.

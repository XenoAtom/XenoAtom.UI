# Looks

Four things decide how a control looks. Each one can change without the others, and without the control.

| | What it is | Changes |
| :--- | :--- | :--- |
| `Theme` | Colors, and the sizes of a density | All controls |
| `IControlStyle` | A few numbers and colors of one type of control, such as `ButtonStyle` | One type of control |
| `ControlRenderer` | The code that measures and draws one type of control | One type of control |
| `Skin` | A renderer for each type of control | All controls |

`Use` sets them for the app, for a window, or for any visual and what is in it:

```csharp
var app = Application.Current;
app.Use(Theme.Aubade);

toolbar.Use(Theme.Nocturne with { Density = Density.Compact });
toolbar.Use(new ButtonStyle { Radius = 2 });
toolbar.Use(RailButton.Default);
```

The nearest one counts: first that of the visual itself, then those of its parents, the window and the app, and at last the renderer that the control brings. A change shows at once.

![One window in four looks](../img/looks.png)

The picture shows the sample [Looks](../samples/Looks). Its code names no color and no shape. The part at the bottom right always uses `Theme.Aubade`, and the two entries beside it have a renderer of their own.

## Themes

| Theme | |
| :--- | :--- |
| `Theme.Nocturne` | Dark, and the default |
| `Theme.Aubade` | Light |
| `Theme.Marcato` | High contrast |

`Theme.Nocturne.WithAccent(color)` changes the accent, and `Theme.FromSeed(accent, signal, isDark)` makes a theme from two colors. Both choose the lightness of each color, so that text can be read. The themes belong to [Timbre](../artifacts/timbre/DESIGN.md), the design system of the project.

Code names a color by its role, such as `ThemeColor.Accent`, and the theme gives the color. So nothing has to be written twice for a dark and a light theme.

## Fonts

The framework brings [Recursive](https://www.recursive.design), a family with a voice for text and one for numbers and code. Characters that it does not have, such as Japanese or an emoji, come from the fonts of the system. A theme can have others:

```csharp
var fonts = new ThemeFonts { Text = "Inter", Collection = FontCollection.FromFolder("fonts") };
app.Use(Theme.Nocturne with { Fonts = fonts });
```

- **`Text` and `Mono`** are the families of the two voices. A family that is not there is Recursive again, because each computer has other fonts.
- **`Collection`** has the fonts that the app brings. They are searched before those of the system, for families and for missing characters.
- **Digits** all have the same width, so a number that changes does not move. For this, a font of yours needs the feature `tnum`, as most have.
- **The first character from the system** can take some tenths of a second on a computer with many fonts, because the names of all are read then. An app that always needs one can call `FontCollection.System.GetFamilyNames()` on another thread at its start.

## Renderers

A renderer is one class with one method:

```csharp
using XenoAtom.UI.Rendering;

sealed class RailButton : ControlRenderer<Button>
{
    public static RailButton Default { get; } = new();

    public override void Render(Button control, DrawContext context)
    {
        var bounds = context.Bounds;
        context.Fill(bounds, control.IsPressed ? ThemeColor.KeyDown : ThemeColor.Plate);
        context.Fill(new RectF64(bounds.Left, bounds.Top, bounds.Left + 3, bounds.Bottom),
            control.IsHovered ? ThemeColor.Accent : ThemeColor.Line);
        context.Content(control, control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
    }
}
```

- It says nothing about updates. It reads `IsHovered`, so the button is drawn again when the pointer comes.
- One object serves all buttons, so it keeps nothing about one of them.
- `Measure`, `Arrange` and `RenderFocus` can be replaced too.
- It only reads. A write to a property is an error, so another look never changes what a control does.
- It says nothing about time. When hover ends, the old look [fades away](motion.md#in-a-renderer), and `context.Moving` lets a part glide.
- To change a part of a renderer, derive from it, for example from `TimbreButton`.

## Skins

A skin has a virtual method for each control. A control that it does not name keeps its own renderer.

```csharp
using XenoAtom.UI.Rendering;

class RailSkin : Skin
{
    public override ControlRenderer<Button> GetButton(Button button) => RailButton.Default;
}
```

## What a program contains

No list of all controls exists. A control names its renderer in code that only runs for this control, so NativeAOT removes the controls that an app does not use, together with their renderers. The sample `Counter` contains one renderer, `TimbreButton`.

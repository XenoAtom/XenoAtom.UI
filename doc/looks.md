# Looks

<!-- given:
Application app = null!;
Visual toolbar = null!;
sealed class KnobRenderer : ControlRenderer<Knob> { public static KnobRenderer Default { get; } = new(); public override void Render(Knob control, DrawContext context) { } }
sealed class RailAudioSkin : AudioSkin;
-->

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

The nearest one counts: first that of the visual itself, then those of its parents, the window and the app, and at last the renderer that the control brings. In one place, a renderer for `TextArea` comes before one for its base class `DocumentEditor`. While the app runs, a change of the theme or of the skin is there in the next frame.

![One window in four looks](../img/looks.png)

The picture shows the sample [Looks](../samples/Looks). Its code names no color and no shape. The part at the bottom right always uses `Theme.Aubade`, and the two entries beside it have a renderer of their own.

## From small to large

The page `Looks` of the [gallery](getting-started.md#the-gallery) has a switch for each way.

Take the first row that does what you want. None needs what a later one knows, and none needs another control.

| Change | Code |
| :--- | :--- |
| Another accent | `app.Use(Theme.Nocturne.WithAccent(color))` |
| Density, size of the text | `app.Use(Theme.Nocturne with { Density = Density.Compact, TextScale = 1.25 })` |
| How fast controls [glide and fade](motion.md#speed-and-times) | `app.Motions = app.Motions with { Speed = 1.5 }` |
| The numbers of one type of control | `toolbar.Use(new ButtonStyle { Height = 24 })` |
| One part of a control | `save.Use(new FlatButton())`, which overrides [`DrawFace`](#one-part-of-a-control) |
| How a control is drawn | `pin.Use(RailButton.Default)`, a [renderer](#renderers) |
| The look of a progress bar or a meter | `new ProgressBar { Look = ProgressBarLooks.Wave }`, `app.Use(MeterLooks.Solid)`, or your own [progress bar](display.md#your-own-progress-bar) or [meter](live-values.md#your-own-meter) |
| The look of a spinner | `new Spinner { Look = SpinnerLooks.Orbit }`, `app.Use(SpinnerLooks.Orbit)`, or [your own](display.md#your-own-spinner). The `Look` of the control counts first, then the nearest `Use`, then the skin |
| How a control is put together | `pin.Use(BadgeButton.Default)`, a [`ComposedRenderer`](#a-look-made-of-visuals) |
| All controls | `app.Use(new DraftSkin())`, a [skin](#skins) |

## Themes

| Theme | |
| :--- | :--- |
| `Theme.Nocturne` | Dark, and the default when the system does not say what the user wants |
| `Theme.Aubade` | Light |
| `Theme.Marcato` | High contrast |

`Theme.Nocturne.WithAccent(color)` changes the accent, and `Theme.FromSeed(accent, signal, isDark)` makes a theme from two colors. Only the hue and the strength of a color count. The theme chooses the lightness, so that each text can be read: 4.5 : 1 on every ground. *You* and *the machine* stay apart: when the accent is close to ember, the color of what the machine does becomes azure. `Theme.Marcato` keeps its colors. The themes belong to [Timbre](../artifacts/timbre/DESIGN.md), the design system of the project.

Code names a color by its role, such as `ThemeColor.Accent`, and the theme gives the color. So nothing has to be written twice for a dark and a light theme.

`TextScale` makes each text larger, up to 200 %, for people who need it. Controls and icons grow with their text, and the space around them stays.

## What the user has chosen for all apps

An app that says nothing about its theme follows the system, also while it runs: dark or light, the accent, strong contrasts, the size of texts and the density. `FollowSystem` has a flag for each:

| The app | What still follows the system |
| :--- | :--- |
| Says nothing | Everything |
| `app.Use(theme)` | Contrast, size of texts, density |
| `app.Use(light, dark)` | The same, and which of the two themes counts |
| `app.FollowSystem = SystemLook.None` | Nothing |

- **Strong contrasts** mean `Theme.Marcato`, with the density, size of texts and fonts of the theme of the app. Leave this on: who asks for it cannot read the app without it.
- **A size or a density that the app chooses** counts more than that of the system: `Theme.Nocturne with { TextScale = 1.25 }`.
- **A part with a theme of its own** keeps it.
- **Less motion** is not a part of the look. `app.ReducesMotion` is `null` by default, so the system decides. An app with a setting for it says `true` or `false`. `app.HasReducedMotion` tells what counts now.
- **Back to the system:** `app.FollowSystem = SystemLook.All`. After `app.Use(light, dark)` these two stay its themes, and `app.Use(Theme.Aubade, Theme.Nocturne)` brings back the usual ones.

What the windows of `XenoAtom.UI.Sdl` know:

| | Windows | macOS | Linux |
| :--- | :--- | :--- | :--- |
| Dark or light | Yes | Yes | Yes |
| Accent | Yes | Yes, except for "Multicolor" | From the portal of GNOME and KDE |
| Strong contrasts, less motion | Yes | Yes | Yes |
| Text size | Yes | The system has none | GNOME. On X11 it is a part of the scale of the display |
| Time of a double click, rate of the caret | Yes | Yes. The caret only when somebody has changed it | GNOME |

- **What a system does not tell** stays as it is by default. `app.SystemSettings` has what is known. In a test, `app.System` changes it.
- **On Linux** the settings come from the desktop portal, over D-Bus. When it has not answered after a tenth of a second, the window opens without them and takes them later. Without a portal the app has its own look.
- **Windows** is written by the docs of Microsoft and was not tried yet.

## Fonts

The framework brings [Recursive](https://www.recursive.design), a family with a voice for text and one for numbers and code. Characters that it does not have, such as Japanese or an emoji, come from the fonts of the system. A theme can have others:

```csharp
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Rendering;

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
using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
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
- One object serves all buttons, so it keeps nothing about one of them. For something costly, such as a path, `Keep(control, create)` has a place in each control. It is dropped with the renderer, and nothing made of a secret belongs there.
- `context.Surface(rect, radius, color, Relief.Key)` draws a color with its edges: light and shade as the theme wants them, and lines in a high contrast.
- `Measure`, `Arrange` and `DrawFocus` can be replaced too.
- It only reads. A write to a property is an error, so another look never changes what a control does.
- It says nothing about time. The framework lets a hover [fade away](motion.md#in-a-renderer), and `context.Moving` lets a part glide, with the times of the app.

### One part of a control

A renderer of the library has one method for each part, with the same names everywhere: `DrawFace`, `DrawCap`, `DrawMark`, `DrawFocus`, and `GetInk` for the color of the text. Derive from it, and the other parts stay.

```csharp
sealed class FlatButton : TimbreButton
{
    protected override void DrawFace(Button control, DrawContext context)
        => context.Fill(context.Bounds, GetRadius(context), control.IsHovered ? ThemeColor.KeyHover : ThemeColor.Key);
}
```

### A look made of visuals

A `ComposedRenderer` arranges other visuals instead of drawing. It needs no knowledge of measuring and of shapes.

```csharp
sealed class BadgeButton : ComposedRenderer<Button>
{
    public static BadgeButton Default { get; } = new();

    protected override Visual Build(Button button) => new HStack(
        new TextBlock(() => button.IsHovered ? "●" : "○"),
        Part(button, () => button.Content)) { Spacing = 6, Margin = new InsetsF64(8, 4) };
}
```

- `Build` runs once for each button. What changes later is read in a function.
- `Part` is the place of what the button has itself.
- It stays one control: for the keyboard, a screen reader and [tests](testing.md), the visuals of `Build` do not exist.
- Each button costs as much as its visuals. For hundreds of them, draw.
- `ScrollViewer` and `ScrollBar` move their parts themselves and refuse it.

## Skins

A skin has a virtual method for each control. A control that it does not name keeps its own renderer.

```csharp
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

class RailSkin : Skin
{
    public override ControlRenderer<Button> GetButton(Button button) => RailButton.Default;
}
```

A library with controls of its own asks the skin for a part, and brings a fallback. So somebody who writes a skin can draw them too:

```csharp
public class AudioSkin : SkinPart
{
    public static AudioSkin Default { get; } = new();

    public virtual ControlRenderer<Knob> GetKnob(Knob knob) => KnobRenderer.Default;
}
```

The control names this part, and an app sets it:

<!-- in: public sealed partial class Knob : Control -->
```csharp
protected override ControlRenderer GetRenderer(Skin skin) => skin.Part(AudioSkin.Default).GetKnob(this);
```

```csharp
app.Use(new RailSkin { Parts = [new RailAudioSkin()] });
```

## What a program contains

No list of all controls exists. A control names its renderer in code that only runs for this control, so NativeAOT removes the controls that an app does not use, together with their renderers. The sample `Counter` contains one renderer, `TimbreButton`.

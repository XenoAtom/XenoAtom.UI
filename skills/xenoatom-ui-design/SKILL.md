---
name: xenoatom-ui-design
description: Changes the look of apps with XenoAtom.UI and draws in them (Theme, ThemeColor, ControlRenderer, Skin, DrawContext, Canvas, SceneView). Use for a professional look, dark mode, brand colors, fonts, density, restyled or own controls, diagrams with movable nodes, animations and 3D scenes with Vulkan or Metal. Ready controls are in xenoatom-ui, charts in xenoatom-ui-data.
---

# The look of a XenoAtom.UI app

State, layout and ready controls are in the skill `xenoatom-ui`. Look for a ready control before you draw one.

```csharp
var brand = Color.Parse("#7A3FF2");
Application.Current.Use(light: Theme.Aubade.WithAccent(brand), dark: Theme.Nocturne.WithAccent(brand));

sealed class FlatButton : TimbreButton                       // all behavior stays, one part is drawn in another way
{
    protected override void DrawFace(Button control, DrawContext context) => context.Fill(
        context.Bounds, GetRadius(context), control.IsHovered ? ThemeColor.KeyHover : ThemeColor.Key);
}
```

`window.Use(new FlatButton())` is for all buttons of a window.

## The smallest way

| To change | Do |
| :--- | :--- |
| Dark or light | Nothing: the app follows the system. Or `Application.Current.Use(Theme.Nocturne)` |
| The brand color | `app.Use(light: Theme.Aubade.WithAccent(brand), dark: Theme.Nocturne.WithAccent(brand))` |
| One text or icon | `.Kind(TextKind.Title)`, `.Color(ThemeColor.InkSoft)` |
| Height and corners of buttons | `.Use(new ButtonStyle { Height = 32, Radius = 16 })` |
| A progress bar, meter, spinner | `Look = ProgressBarLooks.Stripes`, `MeterLooks.…`, `SpinnerLooks.…` |
| The drawing of one kind of control | A renderer: `.Use(new MyButton())` |
| All controls | A `Skin` |
| A new thing | `Component`, `Visual`, `Canvas` or `SceneView` |

`Use` works on a visual (for all below it), a window or the app. The nearest one wins.

## What goes wrong most often

- **Roles, not colors.** Text has a role with `Ink` in its name: `FaultInk`, not `Fault`. Text on a filled `Accent` is `OnAccent`.
- **Never test for dark or light.** A role has its color in each theme.
- **The framework redraws by itself.** What `OnRender` reads must be observable: `[Bindable] public partial`, or a `State<T>`. There is no `Invalidate`.
- **`OnRender` only reads and draws.** It sets nothing and creates no objects: no LINQ, no strings, no new paths.
- **A renderer serves all controls of its type.** It keeps nothing about one of them.
- **Sizes grow with the text:** `context.Sizes`, `TextScale`, `context.RoundUp(…)`. Not fixed numbers around text.
- **One main button,** `.Primary()`, in each pane or dialog.
- **No boxes in boxes.** A window is a few `Plate`s. Inside one, space and a `Rule` divide.
- **A state is never only a color.** Add a word or an icon.
- **Motion explains a change,** in at most 250 ms. What the hand drags, types or scrolls never glides.

`samples/` beside this file has views that compile, one in each file: `Create()` returns the `Visual`. The reference of a topic names its samples. Their fixed `Height` is for a page of the gallery: leave it out.

## You want to

| To | Read |
| :--- | :--- |
| Make an app look professional: panes, spacing, words, numbers | [references/good-look.md](references/good-look.md) |
| Themes, roles of colors, brand, fonts, density, a setting for it | [references/themes.md](references/themes.md) |
| Change how ready controls are drawn: renderers, looks, skins | [references/renderers.md](references/renderers.md) |
| Write a control: properties, events, pointer, keys, meaning | [references/own-controls.md](references/own-controls.md) |
| A whole drawn control to start from | [references/example-control.md](references/example-control.md) |
| One that is dragged, with an arc, a needle and a renderer | [references/example-knob.md](references/example-knob.md) |
| All drawing calls, text, paths, pixels, speed | [references/drawing.md](references/drawing.md) |
| A panel with its own layout | [references/own-layout.md](references/own-layout.md) |
| A diagram, floor plan, sketch: things to click, move, zoom | [references/canvas.md](references/canvas.md) |
| Animate what appears, moves or fades | [references/motion.md](references/motion.md) |
| Motion in a renderer: gliding parts, pulses, loops | [references/motion-in-drawing.md](references/motion-in-drawing.md) |
| A 3D engine in a window | [references/scenes-3d.md](references/scenes-3d.md) |

Look at the result in light, dark and high contrast: skill `xenoatom-ui-testing` renders pictures without a window, and `xenoatom-ui-inspect` shows a running app.

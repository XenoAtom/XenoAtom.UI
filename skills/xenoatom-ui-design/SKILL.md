---
name: xenoatom-ui-design
description: Design the look of a XenoAtom.UI app and draw in it, such as colors, dark and light themes, brand color, fonts, density, own renderers and skins, custom drawn controls, Canvas with nodes, diagrams, 3D scenes with Vulkan or Metal, animation and transitions, rules for a professional look.
---

# The look of a XenoAtom.UI app

State, layout and ready controls are in the skill `xenoatom-ui`. Look for a ready control before you draw one.

| You want to change | Smallest way |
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

## Rules that are broken most often

1. **Roles, not colors.** Text has a role with `Ink` in its name: `FaultInk`, not `Fault`. Text on a filled `Accent` is `OnAccent`.
2. **Never test for dark or light.** A role has its color in each theme.
3. **The framework redraws by itself.** What `OnRender` reads must be observable: `[Bindable] public partial`, or a `State<T>`. There is no `Invalidate`.
4. **`OnRender` only reads and draws.** It sets nothing and creates no objects: no LINQ, no strings, no new paths.
5. **A renderer serves all controls of its type.** It keeps nothing about one of them.
6. **Sizes grow with the text:** `context.Sizes`, `TextScale`, `context.RoundUp(…)`. Not fixed numbers around text.
7. **One main button,** `.Primary()`, in each pane or dialog.
8. **No boxes in boxes.** A window is a few `Plate`s. Inside one, space and a `Rule` divide.
9. **A state is never only a color.** Add a word or an icon.
10. **Motion explains a change,** in at most 250 ms. What the hand drags, types or scrolls never glides.

## References

| You want to | Read |
| :--- | :--- |
| Make an app look professional: panes, spacing, words, numbers | [good-look](references/good-look.md) |
| Themes, roles of colors, brand, fonts, density, a setting for it | [themes](references/themes.md) |
| Change how ready controls are drawn: renderers, looks, skins | [renderers](references/renderers.md) |
| Write a control: properties, events, pointer, keys, meaning | [own-controls](references/own-controls.md) |
| A whole drawn control to start from | [example-control](references/example-control.md) |
| All drawing calls, text, paths, pixels, speed | [drawing](references/drawing.md) |
| A panel with its own layout | [own-layout](references/own-layout.md) |
| A diagram, floor plan, sketch: things to click, move, zoom | [canvas](references/canvas.md) |
| Animate what appears, moves or fades | [motion](references/motion.md) |
| Motion in a renderer: gliding parts, pulses, loops | [motion-in-drawing](references/motion-in-drawing.md) |
| A 3D engine in a window | [scenes-3d](references/scenes-3d.md) |

Look at the result in light, dark and high contrast: skill `xenoatom-ui-testing` renders pictures without a window, and `xenoatom-ui-inspect` shows a running app.

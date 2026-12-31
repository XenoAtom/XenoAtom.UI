---
title: Themes and skins
---

# Themes and skins

A theme changes the colors and sizes of an app, and a skin changes the shapes. Each takes one line of code.

<!-- given:
Application app = null!;
Visual sidebar = null!;
sealed class PillButton : TimbreButton;
-->

```csharp
var app = Application.Current;
app.Use(Theme.Aubade);
```

![The same window with the themes Nocturne, Aubade and Marcato, and with the skin Draft](../img/shots/themes-light.webp)

## Three themes

| Theme | |
| :--- | :--- |
| `Theme.Nocturne` | Dark |
| `Theme.Aubade` | Light |
| `Theme.Marcato` | High contrast |

**If you do not choose one, the app follows the system:** dark or light, the accent color, the text size, and high contrast when the user has turned it on. It also follows changes while the app runs. To go back to this after `Use`, set `app.FollowSystem = SystemLook.All`. Not every desktop tells apps all of these. macOS, for example, has no text size.

A theme is a record. To change part of it, create a copy:

```csharp
app.Use(Theme.Nocturne.WithAccent(Color.Parse("#E85D9E")));
app.Use(Theme.Nocturne with { Density = Density.Compact, TextScale = 1.25 });
```

`WithAccent` uses the hue of your color and picks the lightness itself, so text on it stays readable.

## Use roles, not colors

Give a visual the role of a color:

```csharp
new TextBlock("3 updates").Color(ThemeColor.InkSoft);
new TextBlock("The disk is full").Color(ThemeColor.FaultInk);
```

Each theme has its own color for `FaultInk`. You write it once, and it works in dark, light and high contrast.

## A different theme for one part

`Use` also works on a window, and on any visual in it:

```csharp
sidebar.Use(Theme.Nocturne);
```

The sidebar, with everything in it, stays dark in a light app.

## Skins

A skin has a [renderer](control-parts.md) for each control. The default skin is Timbre. The library has a second one, Draft, with thin lines and flat surfaces:

```csharp
app.Use(new DraftSkin());
```

A custom skin only lists the controls it changes. All others keep their default look:

```csharp
sealed class PillSkin : Skin
{
    private readonly PillButton _button = new();

    public override ControlRenderer<Button> GetButton(Button button) => _button;
}
```

## Themes and skins are independent

A renderer asks for `ThemeColor.Accent` and gets the color of the current theme. So every skin works with every theme, including yours, and with any density and text size.

## Next step

That is all of the concepts. Next, build a window, beginning with its [layout](layout.md).

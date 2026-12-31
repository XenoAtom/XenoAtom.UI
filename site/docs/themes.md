---
title: Themes and skins
---

# Themes and skins

A theme changes the colors and sizes of an app, and a skin changes the shapes. Each is one line of code.

<!-- given:
Application app = null!;
Visual sidebar = null!;
sealed class PillButton : TimbreButton;
-->

```csharp
var app = Application.Current;
app.Use(Theme.Aubade);
```

![The same window in Nocturne, Aubade, Marcato and with the skin Draft](../img/shots/themes-dark.webp)

## Three themes

| Theme | |
| :--- | :--- |
| `Theme.Nocturne` | Dark |
| `Theme.Aubade` | Light |
| `Theme.Marcato` | High contrast |

**If you choose none, the app follows the system:** dark or light, the accent, the size of texts, and a high contrast when the user has asked for one. It changes while the app runs, when the user changes it.

A theme is a record. To change a part of it, copy it:

```csharp
app.Use(Theme.Nocturne.WithAccent(Color.Parse("#E85D9E")));
app.Use(Theme.Nocturne with { Density = Density.Compact, TextScale = 1.25 });
```

`WithAccent` takes the hue of your color and chooses how light it is. So a text on it can always be read.

## Name a role, not a color

Give a visual the name of a color:

```csharp
new TextBlock("3 updates").Color(ThemeColor.InkSoft);
new TextBlock("The disk is full").Color(ThemeColor.FaultInk);
```

The theme knows what `FaultInk` is in the dark and in the light. You write it once, and it is right in each theme.

## A part with a theme of its own

`Use` also works on a window, and on any visual in it:

```csharp
sidebar.Use(Theme.Nocturne);
```

This part stays dark in a light app, with all that is in it.

## Another skin

A skin has a [renderer](control-parts.md) for each control. The usual one is Timbre. A second one, Draft, has thin lines and no light and shade:

```csharp
app.Use(new DraftSkin());
```

A skin of your own names only the controls that it changes. All others keep the look that they have:

```csharp
sealed class PillSkin : Skin
{
    private readonly PillButton _button = new();

    public override ControlRenderer<Button> GetButton(Button button) => _button;
}
```

## Themes and skins do not know each other

A renderer asks for `ThemeColor.Accent` and gets the one of the theme. So each skin works with each theme, also with yours, and with a density and a text size that the user has chosen.

## Next step

You know the ideas now. The next part of the guide builds windows with them.

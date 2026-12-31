---
title: Your own theme
---

# Your own theme

Give the framework the color of your brand, and it creates a dark and a light theme from it.

<!-- given:
Command publish = new("Publish", static () => { });
-->

```csharp
var brand = Color.Parse("#7A3FF2");

Application.Current.Use(
    light: Theme.Aubade.WithAccent(brand),
    dark: Theme.Nocturne.WithAccent(brand));
```

![The same form in a light and a dark window, both with a violet main button](../img/shots/own-theme-dark.webp)

The system decides which of the two is used, also when the user changes it while the app runs.

## Why the color looks a little different

`WithAccent` uses the hue and the strength of your color, and picks the lightness itself. So the text on a button can be read in both themes, whatever color you start with.

If one place needs exactly the color of the logo, [set it there](colors.md).

## Round buttons

`ButtonStyle` changes the height and the corners of buttons:

```csharp
new Button(publish).Primary().Use(new ButtonStyle { Height = 32, Radius = 16 });
```

![A main button with round ends](../img/shots/own-theme-button-dark.webp)

Like a theme, it works on a button, on a panel, or on the whole app.

## Two colors

The library uses one color for what the user does, and a second one for what the machine does, such as progress. `FromSeed` sets both:

```csharp
var teal = Color.Parse("#12B5A6");
var amber = Color.Parse("#F2A63F");
var theme = Theme.FromSeed(accent: teal, signal: amber, isDark: true);
```

If you only set the accent and it is close to the color for progress, that color changes to blue. The two always stay apart.

## Your own font

```csharp
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Rendering;

var folder = Path.Combine(AppContext.BaseDirectory, "fonts");
var fonts = new ThemeFonts
{
    Text = "Inter",
    Mono = "JetBrains Mono",
    Collection = FontCollection.FromFolder(folder),
};
Application.Current.Use(Theme.Nocturne with { Fonts = fonts });
```

- **`Text`** is the font of the app, and **`Mono`** the one for code.
- **`Collection`** has the font files that you ship with your app. The folder must exist, otherwise you get an exception. Without a collection, only fonts that are installed on the computer are found.
- **If no font has the name**, the app uses its built-in font, Recursive.

## Keep it in one place

A theme is a normal object, so give it a name and use it in the app and in its tests:

```csharp
static class Brand
{
    private static readonly Color s_violet = Color.Parse("#7A3FF2");

    public static Theme Light { get; } = Theme.Aubade.WithAccent(s_violet);

    public static Theme Dark { get; } = Theme.Nocturne.WithAccent(s_violet);
}
```

## What you cannot change

You cannot set the color of a single role, such as `Plate`. Roles are calculated together, so that text can be read on each background. High contrast also stays as it is: `Theme.Marcato.WithAccent(color)` returns the same theme.

## Next step

Colors are not enough? Change the shape with [your own renderer](own-renderer.md).

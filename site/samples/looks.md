---
title: "Looks"
layout: sample
---
## What to try

- Press each button in the first row. The whole window changes, and the recorder keeps its takes.
- Look at the last plate: it is light with each theme.
- Press *Lock*, and see how each look shows a button that is turned off.

## Another look, while the app runs

A theme has the colors and the sizes, and a skin has the renderers. Two lines change both for the whole app:

<!-- file: samples/Looks/MainWindow.cs -->
```csharp
private static Button Look(string name, Theme theme, Skin skin)
    => new Button(name).Click(() =>
    {
        Application.Current.Use(theme);
        Application.Current.Use(skin);
    });
```

A theme is a value, so you can make another one from it. This one has a green accent:

<!-- file: samples/Looks/MainWindow.cs -->
```csharp
Look("Green", Theme.Nocturne.WithAccent(Color.FromOklch(.74, .15, 152)), Skin.Default),
```

## Another look for one part

The same method works on any part of a window. One plate draws its buttons in another way, and the other one is always light:

<!-- file: samples/Looks/MainWindow.cs -->
```csharp
// Another renderer for the buttons in this plate, with every look.
new Plate(new HStack(new Button("Inbox"), new Button("Archive")).Spacing(8))
    .Padding(12).Use(RailButton.Default),

// Another theme for one part of the window.
new Plate(new Button("Always light")).Padding(12).Use(Theme.Aubade)).Spacing(3))
```

## A renderer is one small class

It says how large the button is, and draws it. It names the colors of the theme, so it fits all of them:

<!-- file: samples/Looks/RailButton.cs -->
```csharp
public override void Render(Button control, DrawContext context)
{
    var bounds = context.Bounds;
    if (control.IsPressed)
    {
        context.Fill(bounds, ThemeColor.KeyDown);
    }

    context.Fill(
        new RectF64(bounds.Left, bounds.Top, bounds.Left + 3, bounds.Bottom),
        control.IsHovered ? ThemeColor.Accent : ThemeColor.Line);
    context.Content(
        control, control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
}
```

## Read more

- [Themes and skins](../docs/themes.md)
- [Make your own theme](../docs/own-theme.md)
- [Write a renderer](../docs/own-renderer.md)

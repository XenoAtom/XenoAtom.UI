---
title: Icons
---

# Icons

`Icons` has the icons of the framework, one property for each. An icon has the color and the size of the text around it.

<!-- given: void Save() { } -->

```csharp
var save = new Command("Save", Save)
{
    Icon = Icons.Save,
    Gesture = KeyGesture.Primary(Key.S),
};

new HStack(
    new Button(save),                                      // icon and text
    Button.IconOnly(save),                                 // icon only, with a tooltip
    new Icon(Icons.Warning).Color(ThemeColor.CautionInk))  // just the icon
    .Spacing(12);
```

![A button with an icon and the word Save, a button with only the icon, and a warning sign in its own color](../img/shots/icons-light.webp)

Give the icon to the [command](control-parts.md), and it appears in every button and menu that shows this command. A menu item that is checked shows the check mark in its place.

The names are plain words, such as `Icons.Plus`, `Icons.Trash` or `Icons.Search`. Your editor lists them all after `Icons.`, and the page "Icons" of the Gallery shows them. Your native program only contains the icons that you use.

## A name for an icon

An icon says nothing to someone who cannot see it. `Button.IconOnly` uses the text of the command as the name. If you build a button yourself, give it a `Name`:

```csharp
new Button(new Icon(Icons.Trash)) { Name = "Delete" }
```

## Size

An icon is 16 units wide and high, and 14 in a button. It grows with the user's text size, and a theme for touch has larger ones. For another size, set both sides:

```csharp
new Icon(Icons.Folder) { Width = 32, Height = 32 }
```

## Icons for files

`FileIcons` picks an icon from the name of a file:

```csharp
new HStack(new Icon(FileIcons.Get("holiday.jpg")), new TextBlock("holiday.jpg")).Spacing(8)
```

## Your own icons

An icon is an SVG path in a square of 16 by 16 units:

```csharp
static class AppIcons
{
    public static IconData Play { get; } = new("M4 3 L13 8 L4 13 Z");
}
```

If you have a folder of SVG files, [a tool in the repository](https://github.com/XenoAtom/XenoAtom.UI/tree/main/eng/icons) writes such a class for you.

## Next step

When the content does not fit into the window, let it [scroll](scrolling.md).

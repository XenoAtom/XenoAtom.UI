---
title: Colors, density and text size
---

# Colors, density and text size

Use the role of a color, such as `ThemeColor.FaultInk`, and let the theme pick the color itself.

<!-- given:
enum Look { System, Light, Dark }
-->

```csharp
var status = new VStack(
    new TextBlock("Backup").Kind(TextKind.Title),
    new TextBlock("Last run: today, 9:40").Color(ThemeColor.InkSoft),
    new TextBlock("2 files were skipped").Color(ThemeColor.CautionInk),
    new TextBlock("The disk is full").Color(ThemeColor.FaultInk)).Spacing(6);
```

![Four lines of text: a title, a gray line, a yellow line and a red line](../img/shots/colors-dark.webp)

The same code works in a dark theme, a light theme and with high contrast.

## Which role do I use?

| For | Role |
| :--- | :--- |
| Normal text, and text that matters less | `Ink`, `InkSoft`, `InkFaint` |
| Good, warning, error, as text | `OkInk`, `CautionInk`, `FaultInk` |
| The same as a small mark, such as a lamp | `Ok`, `Caution`, `Fault` |
| The same as a quiet background | `OkSoft`, `CautionSoft`, `FaultSoft` |
| What the user does: the main action, a selection | `Accent`, with `OnAccent` for text on it |
| What the machine does: progress, live curves | `Signal`, with `OnSignal` for text on it |
| A pane, a quieter pane, a field | `Plate`, `PlateLow`, `Well` |
| The curves of a chart | `Chart1` to `Chart6` |

Names with `Ink` are for text. `Fault` is made for a lamp, and as text it can be hard to read.

## A fixed color

A color of your data, such as the color of a label, does not depend on the theme:

```csharp
var label = Color.Parse("#E85D9E");
new Icon(Icons.Folder) { Color = label };
```

Every property for a `ThemeColor` also takes a `Color`. Set it as a property, as here, because the method `Color(…)` needs a `ThemeColor`. You then have to check yourself that it can be seen in every theme.

## Let the user choose

An app that sets no theme follows the system. Many apps also have a setting:

```csharp
var look = new State<Look>(Look.System);

var setting = new SegmentedControl<Look>(look, Look.System, Look.Light, Look.Dark)
{
    Name = "Appearance",
};
setting.OnChosen(_ =>
{
    var app = Application.Current;
    switch (look.Value)
    {
        case Look.Light: app.Use(Theme.Aubade); break;
        case Look.Dark: app.Use(Theme.Nocturne); break;
        default: app.FollowSystem = SystemLook.All; break;
    }
});
```

![Three segments: System, Light and Dark](../img/shots/colors-setting-dark.webp)

| Your app | Still follows the system for |
| :--- | :--- |
| Sets nothing | Everything |
| Calls `app.Use(theme)` | High contrast, text size, density |
| Calls `app.Use(light, dark)` | The same, and light or dark |
| Sets `app.FollowSystem = SystemLook.None` | Nothing |

Avoid the last one. A user who has turned on high contrast needs it to read your app.

## Density

The density is the height of controls and rows. It also belongs to the theme:

```csharp
var tools = new HStack(new Button("Cut"), new Button("Copy"), new Button("Paste"));
tools.Spacing(4).Use(Theme.Aubade with { Density = Density.Compact });
```

- **`Compact`** is for tools that show a lot at once.
- **`Regular`** is the default.
- **`Touch`** has larger controls for fingers.

## Text size

`TextScale` makes all text larger, and controls and icons grow with it:

```csharp
Application.Current.Use(Theme.Aubade with { TextScale = 1.25 });
```

A theme with its own `TextScale` or `Density` goes before the setting of the system. So set them only when the user has chosen them in your app.

Do not set a fixed height for something that contains text. Then it still fits at 200 %.

## Next step

To give the app the colors and the font of your brand, create [your own theme](own-theme.md).

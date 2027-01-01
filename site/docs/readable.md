---
title: Contrast, text size and reduced motion
---

# Contrast, text size and reduced motion

The app follows what the user has set in the system. Try these settings early, because a layout that breaks at 200 % is easier to fix at the start.

<!-- given:
State<bool> isOnline = new(true);
sealed class SettingsPage : Component { protected override Visual Build() => new TextBlock("Settings"); }
-->

```csharp
var app = Application.Current;

app.Use(Theme.Marcato);                             // high contrast
app.Use(Theme.Aubade with { TextScale = 2 });       // text at 200 %
app.ReducesMotion = true;                           // less motion
```

![The same page three times: normal, with high contrast, and with text at 200 %](../img/shots/readable-light.webp)

Use these lines only to try it. In a finished app, the system decides, unless you offer a setting of your own.

## Contrast

All text colors of the themes have a contrast of at least 4.5 : 1 on the backgrounds they are made for. With `WithAccent`, that stays true for your own accent. So you are safe if you use [roles](colors.md):

- **Text** uses a role with `Ink` in its name.
- **Text on a filled color** uses the role with `On`, such as `OnAccent` on `Accent`.
- **Disabled controls** use `InkOff`, which is pale on purpose. Do not use it for text that people need.

## Not only by color

Some people cannot tell red from green. Add a word or an icon to a color that means something:

```csharp
var status = new HStack(
    new Lamp().State(() => isOnline.Value ? LampState.Ok : LampState.Fault),
    new TextBlock(() => isOnline.Value ? "Online" : "Offline")).Spacing(8);
```

![A green lamp with the word Online](../img/shots/readable-status-light.webp)

## Text size

Controls, icons and rows grow with the text. Your layout does too, if you avoid three things:

| Instead of | Use |
| :--- | :--- |
| A fixed height around text | No height, or `MinHeight` |
| A fixed width for a label | A [grid or a form](panels.md), which measures its texts |
| A page that must fit | A [`ScrollViewer`](scrolling.md) around it |

## Less motion

When the user wants less motion, nothing glides any more, and what appears only fades. Animations that you made with [`Animate` and `Transition`](motion.md) follow this without any code.

If you start something yourself, such as a video, ask first:

```csharp
var startsAlone = !Application.Current.HasReducedMotion;
```

`HasReducedMotion` is `true` if the app or the system wants less motion. A function of your view that reads it runs again when that changes.

## Check it in a test

```csharp
using XenoAtom.UI;
using XenoAtom.UI.Testing;

using var app = new TestApplication(static () => new Window("Settings")
{
    Content = new SettingsPage(),
});
app.System.TextScale = 2;
app.System.IsHighContrast = true;
app.Capture().Save("settings-200.png");
```

Look at the picture once. You see at a glance what is cut off.

## Next step

Your users may not read English. Continue with [languages](languages.md).

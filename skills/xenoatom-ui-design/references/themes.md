# Themes

| Theme | |
| :--- | :--- |
| `Theme.Aubade` | Light |
| `Theme.Nocturne` | Dark |
| `Theme.Marcato` | High contrast |

Without a call the app follows the system: light or dark, accent, text size, high contrast, also while it runs.

```csharp
var app = Application.Current;                               // in the function that creates the window, or later
var brand = Color.Parse("#7A3FF2");
app.Use(light: Theme.Aubade.WithAccent(brand), dark: Theme.Nocturne.WithAccent(brand));
app.Use(Theme.Nocturne with { Density = Density.Compact });  // one theme. It follows the system only for contrast and text size
sidebar.Use(Theme.Nocturne);                                 // only this part
```

- `WithAccent` takes the hue and picks the lightness, so text on it can be read.
- `Theme.FromSeed(accent, signal, isDark: true)` sets the second color too.
- Single roles cannot be set: they are calculated together.
- After `Use`, `app.FollowSystem = SystemLook.All` goes back to the system.

## A setting for the user

```csharp
var look = new State<Look>(Look.System);
var setting = new SegmentedControl<Look>(look, Look.System, Look.Light, Look.Dark) { Name = "Appearance" };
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

enum Look { System, Light, Dark }
```

## Roles

| For | Role |
| :--- | :--- |
| Text | `Ink`, `InkSoft`, `InkFaint`, `InkOff` for disabled |
| Good, warning, error as text | `OkInk`, `CautionInk`, `FaultInk` |
| The same as a lamp or a mark | `Ok`, `Caution`, `Fault` |
| The same as a quiet ground | `OkSoft`, `CautionSoft`, `FaultSoft` |
| Main action, selection | `Accent` with `OnAccent` on it, `AccentSoft`, as text `AccentInk` |
| Work that runs, live data | `Signal` with `OnSignal`, `SignalSoft`, `SignalInk` |
| Grounds | `Chassis` (window), `Plate`, `PlateLow`, `Well` (field), `Float` (popup), `Key` (button) |
| Lines | `Line`, `LineStrong` |
| States of a ground | `Hover`, `KeyHover`, `KeyDown`, `Choice` |
| Curves | `Chart1` to `Chart6` |
| Code | `CodeName`, `CodeType` |

Where a role fits, a `Color` fits too: `new Icon(Icons.Folder).Color(Color.Parse("#E85D9E"))`. Use it only for a color that is data.

## Density and text size

`Density.Compact` (24 units for a control), `Regular` (28), `Touch` (40). `TextScale = 1.25` makes text, controls and icons larger. Both are part of the theme, and win over the system, so set them only when the user has chosen them in the app.

## Fonts

```csharp
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Rendering;

var fonts = new ThemeFonts
{
    Text = "Inter",
    Mono = "JetBrains Mono",
    Collection = FontCollection.FromFolder(Path.Combine(AppContext.BaseDirectory, "fonts")),
};
Application.Current.Use(Theme.Aubade with { Fonts = fonts });
```

The folder must exist. Without a collection only installed fonts are found, and an unknown name gives the built-in font.

More: <https://xenoatom.github.io/ui/docs/colors.md>, <https://xenoatom.github.io/ui/docs/own-theme.md>

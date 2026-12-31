---
schema: codealta-design-system/v1
title: "Timbre"
defaultMode: light
modes: [light, dark, high-contrast]
colors:
  accent: "#0369E1"
  accent-down: "#0048B0"
  accent-edge: "#4E9FF5"
  accent-hover: "#0058C9"
  accent-ink: "#0053BF"
  accent-soft: "#BBDCFB"
  accent-subtle: "#BBDCFB"
  border: "#D3D8DF"
  border-strong: "#6C798C"
  cap: "#FFFFFF"
  cap-edge: "#FFFFFF"
  cap-line: "#546075"
  cap-value: "#0369E1"
  caution: "#AA8100"
  caution-ink: "#805C00"
  caution-soft: "#F9EAB1"
fonts:
  body: "Recursive, \"Segoe UI\", system-ui, sans-serif"
  display: "Recursive, \"Segoe UI\", system-ui, sans-serif"
  mono: "\"Recursive Mono\", ui-monospace, \"SF Mono\", Menlo, Consolas, monospace"
---

# Timbre

> **An instrument, not a page.** Timbre is the look of XenoAtom.UI: desktop apps on Windows, macOS, Linux and Melody. Its rules come from mixing desks, oscilloscopes and lathes. Things have fixed places that the hand learns, much information fits on one screen, and light says what is alive.

*Timbre* is the color of a tone: the same note on another instrument. Here it is the same control in another skin.

This file is the brief for people and agents. Its numbers are the values of the tokens. The guides go deeper.

## Five ideas

1. **Plates and seams.** A window is made of plates that meet at a seam of 3 units, like machined parts. There is no background with cards on it.
2. **Azure is you, ember is the machine.** Focus, selection, the main action and a value that you set are azure. Progress, live curves and work that runs are ember. One look tells where the keyboard is and what still runs.
3. **Light is the material.** A key stands on its plate and catches light on its upper edge. A well is cut into the plate. The seam around the plate with the keyboard lights up. Only what floats throws a shadow.
4. **One font, two voices.** Recursive speaks for people with its proportional voice, and for the machine with its monospaced one: numbers, units, keys, code, engraved labels.
5. **At once below the hand.** What you hold, point at or scroll is there in the next frame. What opens, closes or changes its state moves, in at most a quarter of a second. All times are note values: a sixteenth is 125 ms.

## Surfaces

| Role | Aubade | Nocturne | Marcato | For |
|---|---|---|---|---|
| `chassis` | `#C4CAD3` | `#060911` | `#000000` | The window itself. It shows in the seams between plates. Never put text on it. |
| `plate` | `#EFF1F4` | `#141923` | `#000000` | A pane of the window. Text and controls stand on it. |
| `plate-low` | `#E3E6EC` | `#0E121B` | `#000000` | A quieter pane: navigation, title bar, status bar. |
| `key` | `#FCFDFE` | `#272F3E` | `#141A24` | A control that can be pressed. It stands above its plate. |
| `well` | `#DBE0E6` | `#05070E` | `#000000` | A field cut into the plate: a text box, the track of a slider, the screen of a scope. |
| `float` | `#F9FAFC` | `#1E2531` | `#000000` | What floats above the plates: menus, tooltips, dialogs, toasts. |

Three of them make a window: the **chassis** is seen in the seams, **plates** carry the work, **low plates** carry navigation, title and status.

## Ink

| Role | Aubade | Nocturne | Marcato | For |
|---|---|---|---|---|
| `ink` | `#141C2A` | `#EDF0F6` | `#FFFFFF` | Text that is read first, and values. |
| `ink-soft` | `#414C5F` | `#C0C9D5` | `#E6EBF3` | Text that goes with it, and icons. |
| `ink-faint` | `#546075` | `#ADB7C7` | `#CBD4E1` | Units, hints and engraved labels. It is still text: at least 4.5 : 1 and Lc 60. |
| `ink-off` | `#9099A6` | `#60697A` | `#98A3B6` | A control that cannot be used now. Not for text that somebody needs. |

## Azure and ember

| Role | Aubade | Nocturne | Marcato | For |
|---|---|---|---|---|
| `accent` | `#0369E1` | `#4BB6FF` | `#6CC4FF` | Azure: what you do. Focus, the main action, a value that you set. |
| `on-accent` | `#FFFFFF` | `#01040F` | `#000000` | Text and marks on azure. |
| `accent-soft` | `#BBDCFB` | `#163F6D` | `#003D6B` | The selection, where the keyboard is. |
| `accent-ink` | `#0053BF` | `#7ECDFF` | `#9AD7FF` | Azure as text or as a thin line: a link, the icon of the chosen place. |
| `choice` | `#C8CED7` | `#222A38` | `#2A3446` | What is chosen in a list that does not have the keyboard. |
| `signal` | `#CF5800` | `#FFA532` | `#FFB84D` | Ember: what the machine does now. Progress, live curves, an update that runs. |
| `signal-soft` | `#FADEBC` | `#55310F` | `#4D2C00` | A quiet ground for a message about work that runs. |
| `signal-ink` | `#A34300` | `#FFBC66` | `#FFCB7D` | Ember as text. |

## States

| Role | Aubade | Nocturne | Marcato | For |
|---|---|---|---|---|
| `ok` | `#048B56` | `#4BDC9B` | `#5FF0B0` | A lamp: it runs. |
| `ok-ink` | `#006D42` | `#68E3A8` | `#8CF7C8` | A good state as text. |
| `caution` | `#AA8100` | `#F0D94F` | `#FFE14D` | A lamp: somebody should look at it. |
| `caution-ink` | `#805C00` | `#F1DD60` | `#FFEA85` | A warning as text. |
| `fault` | `#D31E3D` | `#F94F64` | `#FF7A88` | A lamp: it failed. |
| `fault-ink` | `#BC082E` | `#FFA0A3` | `#FFA6AF` | An error as text. |

A state never has only a color. It has a lamp and a word, or an icon and a sentence.

Pages and decks can use general names for the same roles: `surface`, `surface-elevated`, `surface-subtle`, `surface-inset`, `ink-muted`, `ink-subtle`, `border`, `success`, `warning`, `danger`, `info`.

## Text

| Style | Voice | Size / line | Weight | For |
|---|---|---|---|---|
| `display` | Sans | 34 / 40 | 700 | The one large title of a page or of a first run. Never in a window with work in it. |
| `headline` | Sans | 26 / 32 | 650 | The title of a page in Settings, the title of a large dialog. |
| `title` | Sans | 20 / 26 | 650 | The title of a dialog. |
| `heading` | Sans | 16 / 20 | 650 | The title of a plate. |
| `subheading` | Sans | 13 / 18 | 600 | The name of a thing above its details. |
| `body-lg` | Sans | 15 / 24 | 400 | Text to read: help, release notes. |
| `body` | Sans | 13 / 18 | 400 | The text of the interface. |
| `body-sm` | Sans | 12 / 16 | 400 | The second line of a row, a help text below a field. |
| `label` | Sans | 13 / 18 | 500 | The text on a key. |
| `caption` | Mono | 11.5 / 16 | 400 | The status bar, times, small numbers. |
| `overline` | Mono | 10.5 / 16 | 500 | Engraved labels, in capitals: the name of a group or of a column. |
| `code` | Mono | 12.5 / 18 | 400 | Code, paths, names of services in a log. |
| `numeric` | Mono | 12.5 / 18 | 500 | A value in a table or in a field. All digits have one width. |
| `readout` | Mono | 20 / 24 | 600 | The number that a plate is about. |

A letter has the same width in each weight, so a row can become bold and nothing moves.

## Space, size, shape

| | Units |
|---|---|
| Grid | 4, and 2 inside a control. Tokens `space.2xs` to `space.4xl` |
| Seam | 3 |
| Radius | Window 12, plate and menu 9, control 6, chosen row of a menu 5, cap 3. A corner inside a corner has the same center: 12 - 3 = 9, and 9 - 4 = 5 |
| Slope of marks | 3 : 8, the slope of the logo |
| Focus | A line of 2, at a distance of 1.5 from a key, and on the edge of a well or a plate |

| Density | Control | Row | Text |
|---|---|---|---|
| Compact | 24 | 24 | 12 |
| **Regular** | **28** | **28** | **13** |
| Touch | 40 | 44 | 15 |

## Do, and do not

| Do | Do not |
|---|---|
| One azure key for each plate | Two main actions side by side |
| Red text on a normal key for an action that destroys | A red fill. It is louder than the main action |
| A lamp with a word | A color alone |
| A quiet unit: `14.2 MiB` | A number without its unit |
| A hairline between two groups | A box around each group, a card in a card |
| A solid piece with the slope 3 : 8 for progress, over marks for what is left | A gradient as decoration |
| A glow on what is live, in the dark | A glow on what only wants attention |
| A control that is off lies flat: no light, a hairline, `ink-off` | A control that is off and looks like a pale one that is on |

## Three themes

| Theme | Mode | Light |
|---|---|---|
| **Aubade** | `light` | It comes from above. Keys are white, wells are shaded |
| **Nocturne** | `dark` | Upper edges catch it, and what is live glows |
| **Marcato** | `high-contrast` | None. Lines of 1 and 2 units say everything. Text has 7 : 1 |

A theme from another accent keeps the lightness of each role, so text stays readable for each hue. A **skin** changes shapes too: Draft, the second one, draws every control with lines of one unit.

## Use it in a page or a deck

```text
alta artifact create <name> --type page --use theme=timbre
```

```css
@import "inputs/theme/tokens.css";
.plate { background: var(--ds-color-plate); border-radius: var(--ds-radius-plate); box-shadow: var(--ds-shadow-plate); }
.value { font: var(--ds-typography-numeric); color: var(--ds-color-ink); }
```

In an app the same system is one call, and the default: `app.Use(Theme.Nocturne)`.

## The guides

| Guide | Answers |
|---|---|
| Color | Which color, and is it readable? |
| Type | Which voice, which size? |
| Plates and density | Where does it go, and how large is it? |
| Motion | What moves, and how long? |
| Themes and skins | How do I change the look? |
| Accessibility | Can everybody use it? |
| Words | What does the key say? |
| Numbers and charts | How do I show data? |
| Controls | Which one, and how do its states look? |
| Slides | How does a deck look? |

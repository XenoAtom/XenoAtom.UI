---
title: Date, time and color pickers
---

# Date, time and color pickers

A date and a time are fields that the user can type into, with a panel that opens to choose from. A color is a button that opens such a panel.

<!-- given:
void Save(Color color) { }
-->

```csharp
var day = new State<DateOnly>(new DateOnly(2027, 1, 7));
var start = new State<TimeOnly>(new TimeOnly(9, 30));
var color = new State<Color>(Color.FromSrgb(0x4B, 0xB6, 0xFF));

var form = new Form(
    new Field("Day", new DatePicker(day)),
    new Field("Start", new TimePicker(start) { Step = TimeSpan.FromMinutes(15) }),
    new Field("Color", new ColorPicker(color)))
{
    MaxWidth = 360,
};
```

![A form with a date, a time and a color](../img/shots/pickers-light.webp)

Dates and times appear as the user's culture writes them. <kbd>Alt</kbd>+<kbd>Down</kbd> opens the panel.

## No date, and limits

```csharp
var first = new State<DateOnly>(new DateOnly(2027, 1, 7));
var last = new State<DateOnly?>(null);

var form = new Form(
    new Field("From", new DatePicker(first)),
    new Field("Until", new DatePicker(last).IsOptional(true).Minimum(() => first.Value)));
```

- **`IsOptional`** lets the user delete the date. The value is `null` then, so it needs a `State<DateOnly?>`.
- **`Minimum` and `Maximum`** disable the other days. They can follow a value, as here. If the user later moves "From" behind "Until", the date in "Until" stays, and the field shows an error.
- **`Validate`** adds a rule of your own, such as no weekends.

A `TimePicker` has the same properties. `Step` sets the distance between the times in its list, but the user can type any time between the limits.

## What the user can type

| Field | Typed | Result |
| :--- | :--- | :--- |
| Date, in English (US) | `7/1` | July 1 of this year |
| Date, everywhere | `2027-01-07` | January 7, 2027 |
| Time | `905` | 9:05 |
| Time | `9pm` | 21:00 |
| Color | `#4BF` | The color `#44BBFF` |
| Color | `rgb(75 182 255)` | The color `#4BB6FF` |

<kbd>Up</kbd> and <kbd>Down</kbd> change the part at the caret, such as the month. A text that makes no sense never changes the value. The field shows an error instead.

## Colors

```csharp
var accent = new State<Color>(Color.FromSrgb(0x4B, 0xB6, 0xFF));

var picker = new ColorPicker(accent) { Name = "Accent", HasAlpha = false }
    .OnCommitted(_ => Save(accent.Value));
```

![The open panel with an area of colors, a strip of hues, and the numbers](../img/shots/pickers-color-light.webp)

- **The value** changes while the user drags. `Committed` is raised once at the end.
- **`HasAlpha = false`** hides the transparency.
- **`Model`** selects the numbers that are shown: RGB, HSL, HSV or OKLCH.
- **`Swatches`** is a list of colors of your app that are one click away.

The panel also tells how readable black and white text is on the color. Use a `ColorPanel` to show it all the time, without the button.

## Next step

The user can now enter anything. [Commands](commands.md) do something with it.

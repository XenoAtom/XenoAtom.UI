# Dates, times and colors

<!-- given: void Save(Color color) { } -->

Controls for a value that somebody writes, or chooses from what opens below.

## A date

```csharp
var first = new State<DateOnly>(new DateOnly(2027, 1, 7));
var last = new State<DateOnly?>(null);

var form = new Form(
    new Field("From", new DatePicker(first)),
    new Field("Until", new DatePicker(last) { IsOptional = true }.Minimum(() => first.Value)));
```

- **Value:** a `DateOnly?`, where `null` is no date. A `State<DateOnly>` works too, and never gets `null`. Only with `IsOptional` can somebody delete the date.
- **Limits:** `Minimum` and `Maximum`. The other days are faint in the month and cannot be chosen.
- **Text:** the short date of the [culture](languages.md#numbers-and-dates) of the app, always with all digits of the year. The names of months and the signs of the culture can be written too, and the year in front, as in `2027-01-07`, works everywhere.
- **Short forms** count with Enter or when the keyboard goes: `7/1` is a day of this year, and a year of two digits is the one that the culture means. They change nothing before, because the text can go on.
- **A wrong text** does not change the `Value`, and `Error` shows a date that works, or the limits. A day and a month are never exchanged to make a date of a text. `Validate` adds a rule of your own, such as no weekends, and `InvalidText` has other words.
- **Steps:** Up and Down change the day, the month or the year with the caret. 31 January and a month later is 28 February, and a further month 31 March.
- **The month:** Alt+Down or a press on the icon opens it. The arrows go to another day, Page Up and Page Down to another month, with Shift to another year, Home and End to the ends of the week. Enter and Space choose, and Escape closes it.
- **Event:** `Committed` comes when a change has ended, as for a [number](values.md#a-number-that-is-written).

### Calendars

The month, its names and the first day of the week come from the calendar of the culture. The value is always the same day of the world.

| Culture | Calendar | Days |
| :--- | :--- | :--- |
| Most, such as `en-US` and `de-DE` | Gregorian | All of `DateOnly` |
| `th-TH` | Buddhist: 2027 is 2570 | All of `DateOnly` |
| `fa-IR` | Persian | From 622-03-22 |
| `ar-SA` | Umm al-Qura | From 1900-04-30 to 2077-11-16 |
| `he-IL` with the `HebrewCalendar` | Hebrew, with its leap months | From 1583-01-01 to 2239-09-29 |
| `ja-JP` with the `JapaneseCalendar` | The years of an era | From 1868-10-23 |

- **Outside of its calendar** a date from the app is shown as `1850-01-07`, with an error that says the days that work.
- **`HijriCalendar`** counts by a rule. The month that is announced can begin a day earlier or later.
- **A lunisolar calendar of East Asia** throws a `NotSupportedException`, because .NET has no names for its leap months. The cultures of .NET do not choose one by themselves.

## A time

```csharp
var start = new State<TimeOnly>(new TimeOnly(9, 30));

new TimePicker(start) { Name = "Start", Minimum = new TimeOnly(8, 0), Maximum = new TimeOnly(18, 0), Step = TimeSpan.FromMinutes(15) };
```

- **Value, limits and `IsOptional`** are as for a date.
- **Text:** with 12 or 24 hours, as the culture has it. `9`, `905`, `9:5` and `9pm` are times too with Enter or when the keyboard goes. The seconds are there when the time has some.
- **Steps:** Up and Down change the hour, the minute, the second or the half of the day with the caret. A time never goes to another day.
- **The list:** Alt+Down or a press on the icon opens it, with a time for each `Step` from the `Minimum` on. Digits go to a time. Any other time between the limits can be written.

## A color

```csharp
var accent = new State<Color>(Color.FromSrgb(0x4B, 0xB6, 0xFF));

new ColorPicker(accent) { Name = "Accent" }.OnValueCommitted(_ => Save(accent.Value));
```

It is a button with the color and its hex text, and opens a panel. `ColorPanel` is the same without the button, for a window with room. Both have the properties below.

- **Paste a web color:** Ctrl+V, or Cmd+V on a Mac, takes a color from the clipboard, also while the panel is closed, and wherever the keyboard is in the panel. Ctrl+C copies the text of the color. Both are in the menu of the right button too. A text that is no color changes nothing.
- **Text:** `#4BB6FF`, also without the first sign or with `0x`, `#4BF`, `#4BB6FF80`, `rgb(75 182 255)`, `hsl(204 100% 65%)`, `hsv(204 71% 100%)`, `oklch(0.75 0.15 242 / 0.5)`, and the names of CSS. Commas between the numbers, spaces, quotes and a semicolon around the text, and a property before it, as in `color: #4bb6ff;`, are fine. Numbers in it have a point in each culture.
- **Pipette:** a button beside the text takes a color from anywhere on the screen. macOS and most Linux desktops have a pipette. Windows has no call for it, so there is no button. The panel stays open meanwhile, and Escape puts the pipette away. The alpha becomes 100 %, or stays without `HasAlpha`. `Application.ColorSampler` is the same for an app.
- **Form of the text:** a press on its label, such as `Hex`, shows and copies it in the form of the model, and back. `TextFormat` has it.
- **Models:** `Model` is `Rgb` by default, `Hsl`, `Hsv` or `Oklch`, and the user changes it. `Models` has the ones that are offered; with only one there is no choice. Each has a fader and a number for each part. Another model never changes the color, and the numbers of the first one come back with it.
- **Area:** saturation and brightness of HSV, or chroma and lightness of OKLCH, where two colors with the same lightness look equally light. The strip beside it has the hue.
- **What the screen cannot show** has lines in OKLCH. The handle and the faders stay where somebody puts them, and `Value` is the nearest color of sRGB. A way back over such a place comes to the same color.
- **Gray, black and white have no hue.** They keep the one from before, so a color that was made gray gets it back.
- **Alpha:** `HasAlpha` is `true` by default, because a `Color` has an alpha. Turn it off where a color must be opaque. Then the alpha stays exactly as the app has set it, and a text with an alpha is taken without it.
- **The color from before** stands beside the one of now, and a press on it brings it back. It is the last one of the app, or the one from when the panel of the picker has opened.
- **Swatches:** a `BindableList<Color>` of the app, each color one press away. The control does not add to it: an app that wants the colors used last puts them in at `ValueCommitted`.
- **Contrast:** it says how well black and white text can be read on the color. From 4.5 on it can, as WCAG 2.2 has it for its level AA. `BlackTextContrast` and `WhiteTextContrast` of the panel have the numbers. For a color with an alpha it depends on what is behind.
- **Value and event:** `Value` changes with each move, and `ValueCommitted` comes once at the end. What somebody chooses has 8 bits for each part. A color of the app stays as it is until then, also one outside of sRGB, and so does a swatch or a color of the pipette. When the app makes another color of it, the event comes for this one, and when it refuses the color, there is none.
- **Keys:** Enter, Space, Up and Down open the panel. Tab goes from the text and its two buttons over the area and the faders to the numbers, one after the other. In the area an arrow goes by a hundredth, with Shift ten times as far, and Page Up and Page Down go up and down so. A fader has the same keys without Shift. Up and Down change a number. The arrows go from swatch to swatch, and Enter or Space takes one. Escape takes a drag back while the hand holds the handle, a fader or a number, and the color is exactly the one from before. Else it closes the panel, and the color stays.

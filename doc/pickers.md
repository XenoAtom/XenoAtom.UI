# Dates and times

The fields for a date and for a time. Somebody writes in them, changes a part with the arrows, or chooses from what opens below.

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

new TimePicker(start) { Name = "Start", Minimum = new TimeOnly(8, 0), Maximum = new TimeOnly(18, 0), Step = TimeSpan.FromMinutes(15) }
```

- **Value, limits and `IsOptional`** are as for a date.
- **Text:** with 12 or 24 hours, as the culture has it. `9`, `905`, `9:5` and `9pm` are times too with Enter or when the keyboard goes. The seconds are there when the time has some.
- **Steps:** Up and Down change the hour, the minute, the second or the half of the day with the caret. A time never goes to another day.
- **The list:** Alt+Down or a press on the icon opens it, with a time for each `Step` from the `Minimum` on. Digits go to a time. Any other time between the limits can be written.

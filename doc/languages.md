# Languages

<!-- given: Window window = null!; -->

An app writes its own texts. This page is about the few words that controls show by themselves, about numbers and dates, and about the direction.

## Words

`UIStrings` has the words of the framework, in English: the menu of a text box, the buttons of a dialog such as `DialogButton.Cancel`, and names for screen readers. For another language, make a class with other words:

```csharp
sealed class GermanStrings : UIStrings
{
    public override string Copy => "Kopieren";

    public override string Cancel => "Abbrechen";

    public override string GetKeyName(string name) => name switch
    {
        "Ctrl" => "Strg",
        "Shift" => "Umschalt",
        _ => name,
    };
}
```

```csharp
Application.Current.Use(new GermanStrings()); // or window.Use(...), or for a part of a window
```

- **What is not there stays English.** So an app needs only the words of the controls that it uses.
- **The words can change while the app runs.** Give another object, and everything that shows a word follows, also an open menu. The object itself does not tell of its changes.
- **From resources:** a property can read a `.resx` file, such as `Resources.Copy`.
- **A `{0}` is the place of a number**, as in `GetNewLines(count)` and `GetItemCount(count)`. The method gets the number, because a language can have several forms for it.
- **`GetKeyName`** gets the English name of a key and returns what stands on the keyboard. A Mac has signs for most keys.

A control of your own reads its words with `UIStrings.Of(this)`. In a function or in a run, it follows a change:

<!-- in: abstract class NetworkView : Component -->
```csharp
new TextBlock(() => UIStrings.Of(this).TryAgain)
```

## The language of the words

`UIStrings.Language` tells in which language the words are, also those that the app writes itself. Texts in capitals follow it, such as the title of a `Group`, and so do the letters that find an item of a menu or a `Select`. Only few languages need it: the capital of `i` is `İ` in Turkish and Azerbaijani. By default it is the invariant culture, which has the capitals of English and of most other languages.

```csharp
sealed class TurkishStrings : UIStrings
{
    public override CultureInfo Language { get; } = CultureInfo.GetCultureInfo("tr");

    public override string Copy => "Kopyala";
}
```

It does not come from the system, because only the app knows what it is written in. An app with English words shows `MOTION` on a computer in Turkey too, and its numbers are still those of the user.

## Numbers and dates

`ApplicationInfo.Culture` says how numbers, dates and times are written and read. By default it is what the user has chosen for the system. The app makes it the `CultureInfo.CurrentCulture` of the UI thread, so your own `$"{size:N1}"` and a `TextBox.For<double>()` agree.

```csharp
var info = new ApplicationInfo { Name = "Counter", Culture = CultureInfo.GetCultureInfo("de-DE") };
```

- **The calendar** comes with it: a [`DatePicker`](pickers.md#calendars) in Bangkok shows the year 2570.
- **It stays the same while the app runs.** One app has one culture, because the code of .NET knows only one for a thread.
- **`InvariantGlobalization`** in the project file makes a program smaller, and takes the cultures away: each user then reads `1,234.5`, and `CultureInfo.GetCultureInfo("tr")` fails. Without it, a program needs the library ICU on Linux, which desktops have.
- **A test** has the invariant culture on each computer. `TestOptions.Culture` gives it another one.

## Direction

`FlowDirection.RightToLeft` turns the window around, and its icons that point somewhere:

```csharp
window.FlowDirection(FlowDirection.RightToLeft);
```

An app sets it together with the words of a language that is written this way. The culture does not do it, because an app with English texts stays from left to right for a user in Cairo.

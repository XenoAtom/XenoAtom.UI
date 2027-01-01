---
title: Localization and right-to-left
---

# Localization and right-to-left

Your own texts are normal strings, so translate them as in every .NET app. The few words that controls bring along come from `UIStrings`.

<!-- given:
Window window = null!;
State<double> size = new(1234.5);
static class Texts { public static string Save => "Speichern"; public static string Files => "Dateien"; }
-->

```csharp
var page = new VStack(
    new TextBlock(Texts.Files).Kind(TextKind.Title),       // from Texts.resx
    new TextBlock(() => $"{size.Value:N1} MB"),            // 1.234,5 MB in German
    new Button(Texts.Save)).Spacing(8);
```

![A German page: the title Dateien, the size 1.234,5 MB and the button Speichern](../img/shots/languages-light.webp)

`Texts` is the class that .NET generates from a resource file, `Texts.resx`, with `Texts.de.resx` beside it for German.

## The words of the controls

A text field has a menu with "Copy" and "Paste", and a dialog has a "Cancel" button. Translate the words you use:

```csharp
sealed class GermanStrings : UIStrings
{
    public override string Copy => "Kopieren";

    public override string Paste => "Einfügen";

    public override string Cancel => "Abbrechen";
}
```

```csharp
Application.Current.Use(new GermanStrings());
```

Words that you leave out stay English. The library only contains English, so there is no list of languages to choose from.

## Numbers and dates

Numbers, dates and times follow the settings of the user, in your own texts and in controls such as `NumberBox` and `DatePicker`. To use one culture for everybody, set it at the start:

```csharp
using System.Globalization;
using XenoAtom.UI.Hosting;

var info = new ApplicationInfo
{
    Name = "Letters",
    Culture = CultureInfo.GetCultureInfo("de-DE"),
};
```

Pass it to `Application.Run`. The culture stays the same while the app runs.

This is for numbers and dates. .NET chooses the language of `Texts.resx` by the language of the system. On macOS, it only does so for the languages that the app lists in its `Info.plist`. The option `--languages en,de` of [`macos.sh`](macos.md) writes this list. For another one, set `CultureInfo.DefaultThreadCurrentUICulture` before `Application.Run`.

> [!WARNING]
> With `InvariantGlobalization` in the project file, the program is smaller, but it knows no cultures. Then every user sees `1,234.5`.

For a file or a protocol, always write numbers with `CultureInfo.InvariantCulture`. Otherwise a file from Berlin cannot be read in Boston.

## Change the language while the app runs

A new object for `Use` changes all controls at once. Your own texts follow if you read them in a function:

```csharp
var language = new State<string>("en");
string Translate(string english, string german)
    => language.Value == "de" ? german : english;

new Button(new TextBlock(() => Translate("Save", "Speichern")));
```

It is much simpler to let the user restart the app, and most apps do that.

## From right to left

Arabic and Hebrew are written from right to left, and then the whole window is mirrored:

```csharp
window.FlowDirection(FlowDirection.RightToLeft);
```

![The page from above in mirrored form, with the text at the right](../img/shots/languages-rtl-light.webp)

- **What is first in an `HStack`** is now at the right.
- **Icons with a direction**, such as an arrow back, are mirrored too.
- **It does not happen by itself.** Set it together with your translation, because an English app stays from left to right for a user in Cairo.

`Left` and `Right` in your own drawing stay as they are.

## Longer words

German and Finnish words are often much longer than English ones. Do not give buttons and labels a fixed width, and try the app once with [larger text](readable.md): it shows the same problems.

## Next step

Your app now works for many people. Next, see how it [works on other threads](threads.md) while they use it.

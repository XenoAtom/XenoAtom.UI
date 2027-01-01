# Languages

```csharp
new VStack(
    new TextBlock(Texts.Files).Kind(TextKind.Title),   // Texts.resx and Texts.de.resx, as in each .NET app
    new TextBlock(() => $"{size.Value:N1} MB"),        // 1.234,5 for a user in Germany
    new Button(Texts.Save)).Spacing(8);
```

The words that controls bring, such as Copy and Cancel, are in `UIStrings`, in English only. Translate those that you use:

```csharp
sealed class GermanStrings : UIStrings
{
    public override string Copy => "Kopieren";
    public override string Paste => "Einfügen";
    public override string Cancel => "Abbrechen";
}
```

`Application.Current.Use(new GermanStrings())`.

| What | Follows | Change it |
| :--- | :--- | :--- |
| Numbers, dates | The system of the user | `ApplicationInfo.Culture`, fixed while the app runs |
| `Texts.resx` | The language of the system. An `.app` on macOS must name its languages: `--languages en,de` of [`macos.sh`](macos.md) | `CultureInfo.DefaultThreadCurrentUICulture` before `Application.Run` |
| Words of controls | English | `Use(new …Strings())` |
| Right to left | Nothing | `window.FlowDirection(FlowDirection.RightToLeft)` |

- **A file or a protocol** uses `CultureInfo.InvariantCulture`, always.
- **A sentence is one text** with places in it, not parts that you put together.
- **No fixed widths** around words. German needs a third more. Try `TextScale = 1.5`: the same problems show.
- **Change it while the app runs** only if you must: then each text is a function that reads a `State<string>` with the language. A restart is simpler.

## Right to left

Set `FlowDirection` together with the Arabic or Hebrew texts. Panels, lists and icons with a direction are mirrored. What you draw yourself is not: read `IsRightToLeft`. A path, code or a phone number stays from left to right with its own `.FlowDirection(FlowDirection.LeftToRight)`.

More: <https://xenoatom.github.io/ui/docs/languages.md>

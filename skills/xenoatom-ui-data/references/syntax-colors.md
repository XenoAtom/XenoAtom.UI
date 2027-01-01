# Syntax colors

Two ways: a TextMate grammar with the package `XenoAtom.UI.Tint`, or a small class of your own.

```xml
<ItemGroup>
  <PackageReference Include="XenoAtom.UI.Tint" Version="*" />
  <PackageReference Include="Tint.Grammars" Version="*" />
  <PackageReference Include="Tint.Themes" Version="*" />
</ItemGroup>
```

`Tint.Themes` is only for a palette of its own. Without it the colors come from the theme of the app.

```csharp
using Tint.Grammars;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Text;
using XenoAtom.UI.Tint;

var editor = new CodeEditor(new TextDocument("print(42)")) { Name = "Code" }.SyntaxHighlighting(TintGrammars.Python);
```

Several languages, chosen by the name of the file:

```csharp
using Tint.Grammars;
using Tint.Themes;
using XenoAtom.UI.Tint;

var languages = new TintLanguages()                 // or new TintLanguages(TintThemes.DarkPlus)
    .Add(TintGrammars.CSharp)
    .Add(TintGrammars.Python)
    .Add(TintGrammars.Markdown)                     // its fences use the languages above
    .Add(TintGrammars.Makefile, "Makefile");
editor.SyntaxHighlighting(languages, "notes.md");
editor.SyntaxHighlighting(TintGrammars.CSharp, TintThemes.DarkPlus);
```

- Add all languages before the first use. One set serves many editors. A file without a match is plain text.
- When the name of the file can change, bind it: `.Colorizer(() => languages.Find(path.Value))`.
- A language in another one that you did not add stays plain: `languages.Get("text.html.markdown").GetMissingGrammars()` names them.
- Name each grammar. `TintGrammars.All` brings all of them into a native app.
- Code in a `DocumentFlow`: `new CodePart(code) { Colorizer = new TintColorizer(TintGrammars.CSharp) }`.
- It works on another thread, visible lines first. Lines over 20,000 characters stay plain.
- A fixed palette is for dark or for light: choose it with the theme, or leave it out.
- A grammar file of your own: reference `Tint` too, and add `<TintGrammar Include="My.tmLanguage.json" Name="MyGrammar" FileExtensions=".my" />`. Use `MyGrammar.Instance`.
- Ship the notices of the grammars and themes that you use.

## A colorizer of your own

For a small format no package is needed:

```csharp
sealed class IniColorizer : ITextColorizer
{
    public bool IsQuick => true;                    // fast enough for the UI thread

    public TextColorState ColorLine(ReadOnlySpan<char> line, TextColorState state, TextColorSpans colors)
    {
        if (line.StartsWith(';'))
        {
            colors.Add(0, line.Length, TextColorKind.Comment);      // start, length
        }
        else if (line.IndexOf('=') is > 0 and var end)
        {
            colors.Add(0, end, TextColorKind.Name);
        }

        return default;
    }
}
```

- It gets one line at a time. What goes over lines, such as a long comment, is in the state that you return: `new TextColorState(1)`. The next line gets it.
- Return the same state when `colors.IsRequested` is `false`.
- Kinds: `Plain`, `Keyword`, `String`, `Number`, `Comment`, `CommentTag`, `Type`, `Name`, `Sign`, `Directive`, `Error`. The theme has the colors. `colors.Add(start, length, ThemeColor.Ok)` gives one of its roles.

More: <https://xenoatom.github.io/ui/docs/code-editor.md>

---
title: Code editor
---

# Code editor

A `CodeEditor` lets the user edit code or any other text, with line numbers, several carets, search and undo.

<!-- given:
sealed record Symbol(string Name, string Type);
sealed class Compiler { public Task<Symbol[]> FindSymbolsAsync(TextSnapshot text, int start, CancellationToken cancel) => Task.FromResult<Symbol[]>([]); }
CodeEditor editor = new(new TextDocument("var count = 1;\n"));
-->

```csharp
var document = new TextDocument("; Settings of the server\nport = 8080\nname = melody\n");
var editor = new CodeEditor(document)
{
    Name = "Settings",
    Colorizer = new IniColorizer(),
    LineComment = ";",
};

var view = new EdgeLayout()
    .Bottom(new TextBlock(() => $"Line {editor.Line}, column {editor.Column}").Margin(8))
    .Center(new Plate(editor) { Padding = default });
```

![An editor with three lines: a gray comment, and two names in color](../img/shots/code-editor-light.webp)

The text belongs to the [`TextDocument`](documents.md#a-file-of-100-mb). Read, change and save it there. Only the visible lines are drawn, so a file of 100 MB is as fast as a small one.

These work without any code:

- **Several carets** with <kbd>Alt</kbd> and a click.
- **Find and replace** with <kbd>Ctrl</kbd>+<kbd>F</kbd> and <kbd>Ctrl</kbd>+<kbd>H</kbd>.
- **Brackets and quotes** that close themselves.
- **Lines** that move with <kbd>Alt</kbd> and the arrow keys.
- **Comments** with <kbd>Ctrl</kbd>+<kbd>/</kbd>, if you set `LineComment`.

On a Mac, use <kbd>⌘</kbd> instead of <kbd>Ctrl</kbd>, and <kbd>⌥⌘F</kbd> to replace.

<kbd>Tab</kbd> indents a line. To leave the editor with the keyboard, press <kbd>Esc</kbd>, then <kbd>Tab</kbd>. In a dialog, <kbd>Esc</kbd> closes the dialog, so set `AcceptsTab = false` there.

## Colors

Use a [TextMate grammar](#textmate-grammars) or write a small class that looks at one line at a time and says what each part is:

```csharp
sealed class IniColorizer : ITextColorizer
{
    public bool IsQuick => true;

    public TextColorState ColorLine(
        ReadOnlySpan<char> line, TextColorState state, TextColorSpans colors)
    {
        if (line.StartsWith(';'))
        {
            colors.Add(0, line.Length, TextColorKind.Comment);
        }
        else if (line.IndexOf('=') is > 0 and var end)
        {
            colors.Add(0, end, TextColorKind.Name);
        }

        return default;
    }
}
```

The theme decides which color a comment has. Where the color itself says something, give a color in the place of a kind: a spreadsheet writes each reference of a formula in the color of the frame around its cells.

Return the `TextColorState` for the next line, for example `new TextColorState(1)` inside a comment. A scanner can also store an immutable object in `Context`. After an edit, the editor compares states to tell when it can stop. Even if `colors.IsRequested` is false, return the same state as when painting.

The [Gallery](https://github.com/XenoAtom/XenoAtom.UI/tree/main/samples/Gallery/Code) has colorizers for C#, JSON and XML that you can copy.

## Errors and warnings

```csharp
editor.SetNotes("compiler",
[
    new EditorNote(4, 5, EditorNoteKind.Warning) { Text = "'count' is not used" },
]);
```

![A word with a wave below it, and a sign before its line](../img/shots/code-editor-notes-light.webp)

The numbers are the start and the length in characters. The text appears when the pointer rests on the word, and <kbd>F8</kbd> goes to the next problem. New notes of the same source, here "compiler", replace the old ones.

## Completions

```csharp
sealed class NameCompleter(Compiler compiler) : ITextCompleter
{
    public bool IsTrigger(char character) => character == '.';

    public async ValueTask<IReadOnlyList<TextCompletion>> CompleteAsync(
        TextCompletionRequest request, CancellationToken cancel)
    {
        var symbols = await compiler.FindSymbolsAsync(request.Text, request.Start, cancel);
        return [.. symbols.Select(s => new TextCompletion(s.Name) { Detail = s.Type })];
    }
}
```

Set it as `Completer`. The list opens while the user types, after a character of `IsTrigger`, and with <kbd>Ctrl</kbd>+<kbd>Space</kbd>. Your class is asked once for each word, and the editor filters the rest.

## Change the text from code

```csharp
editor.GoTo(line: 1, column: 5);
editor.Edit([new TextEdit(0, 0, "// "), new TextEdit(12, 1, "2")]);     // one step of undo
```

## TextMate grammars

Use `XenoAtom.UI.Tint` with `Tint.Grammars` to color code without writing a scanner. The core library needs neither package.

```csharp
using Tint.Grammars;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Text;
using XenoAtom.UI.Tint;

var view = new CodeEditor(new TextDocument("print(42)"))
    .SyntaxHighlighting(TintGrammars.Python);
```

For several languages, register the ones you want. Include languages used inside others: here a Markdown fence can contain C# or Python.

```csharp
using Tint.Grammars;
using XenoAtom.UI.Tint;

var languages = new TintLanguages()
    .Add(TintGrammars.CSharp)
    .Add(TintGrammars.Python)
    .Add(TintGrammars.Markdown)
    .Add(TintGrammars.Makefile, "Makefile");

editor.SyntaxHighlighting(languages, "notes.md");
```

Register everything before the first lookup. The file name takes priority over extensions, and the longest extension wins. A file without a match gets plain text. If a file can change its name, bind `Colorizer` to `languages.Find(name)`. You can reuse the set across editors. A grammar you leave out, such as a language of another fence, is not loaded. To see which ones a grammar uses but cannot find, call `GetMissingGrammars()` on its colorizer.

By default the renderer picks colors for the current theme. For a TextMate palette, add `Tint.Themes`:

```csharp
using Tint.Grammars;
using Tint.Themes;
using XenoAtom.UI.Tint;

editor.SyntaxHighlighting(TintGrammars.CSharp, TintThemes.DarkPlus);
```

The editor keeps its own surface, selection and marks. It adjusts fixed foregrounds for contrast on the plate. In high contrast it replaces them with the renderer's colors but keeps explicit theme roles, such as the colors of cell references. Text that the theme has no rule for keeps the color of the editor. Bold, underline and strike-through are supported. Italics use Timbre's emphasis weight. Try **Colorizer** on the **Code editor** page of the Gallery.

The editor colors visible lines first on a worker. Distant lines can show approximate colors until the scanner catches up. Bracket matching stops at a candidate on a line whose colors are not available. The editor does not color lines longer than 20,000 UTF-16 units. Tint also leaves a line plain when it takes more than two seconds. Both cases keep the previous state, so a skipped delimiter can affect the following lines. Use trusted grammars: a single search can outlast this limit.

To supply your own grammar, reference `Tint` directly for its generator. Include the file in your project and pass `MyGrammar.Instance` instead of a bundled grammar:

```xml
<ItemGroup>
  <TintGrammar Include="My.tmLanguage.json" Name="MyGrammar" FileExtensions=".my" />
</ItemGroup>
```

Name individual grammars instead of using `TintGrammars.All` to let NativeAOT drop the rest. Check the [Tint notices](https://github.com/sebastienros/tint/blob/v0.3.0/THIRD-PARTY-NOTICES.txt) before distributing grammars and themes.

## Next step

You can now show almost anything. Next, change how it looks, beginning with [colors](colors.md).

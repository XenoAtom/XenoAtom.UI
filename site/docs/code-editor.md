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

The framework knows no programming language. You write a small class that looks at one line at a time and says what each part is:

```csharp
sealed class IniColorizer : ITextColorizer
{
    public bool IsQuick => true;

    public TextColorState ColorLine(ReadOnlySpan<char> line, TextColorState state, TextColorSpans colors)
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

The theme decides which color a comment has. Return the `TextColorState` for the next line, for example `new TextColorState(1)` inside a comment. A scanner can also store an immutable object in `Context`. After an edit, the editor compares states to tell when it can stop. Even if `colors.IsRequested` is false, return the same state as when painting.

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

## Next step

You can now show almost anything. Next, change how it looks, beginning with [colors](colors.md).

# Editors

<!-- given:
FileGrant file = null!;
TextDocument document = null!;
CodeEditor editor = null!;
int start = 0, length = 0;
sealed class CSharpColorizer : ITextColorizer { public static CSharpColorizer Default { get; } = new(); public bool IsQuick => true; public int ColorLine(ReadOnlySpan<char> line, int state, TextColorSpans colors) => 0; }
sealed record Symbol(string Name, string Type);
sealed class Compiler { public Task<Symbol[]> FindSymbolsAsync(TextSnapshot text, int start, CancellationToken cancellationToken) => Task.FromResult<Symbol[]>([]); }
-->

A `CodeEditor` shows a [`TextDocument`](documents.md) of any size, and somebody writes in it. Only the lines that are seen are read and drawn, so a file of 100 MB opens at once, and a letter takes as long there as in ten lines.

```csharp
var document = TextDocument.Open(file);
var editor = new CodeEditor(document) { Name = "Code" };

new EdgeLayout()
    .Bottom(new TextBlock(() => $"Line {editor.Line}, column {editor.Column}"))
    .Center(new Plate(editor) { Padding = default });
```

- **The text is the document.** Read it, change it and save it there. The editor follows, and so does a second one that shows the same document: each has its own carets.
- **While a file is read**, its first page is there already and can be scrolled and copied. It can be written when all of it is there.
- `WrapsLines` continues a long line in the next row. Lines that nobody has seen have an estimated height, so the scroll bar can move a little; the text in view stays where it is.
- `TabSize`, `Placeholder`, `IsReadOnly`, `ShowsLineNumbers` are properties like any other.
- `SpaceMarks` shows a point for a space and a line for a tab: for those that are selected, or for all. By default there is none.
- **In a form**, for a few lines of plain text, use a [`TextArea`](text.md#a-text-of-several-lines).
- **An editor has no face of its own.** Put it on a `Plate`, or let it fill a window. It takes the room that it gets.

## Carets

There is always one caret, and there can be more. What somebody writes goes to all of them, and is one step of undo.

| Keys | |
| :--- | :--- |
| Alt + click | Adds a caret, or takes one away |
| Shift + Alt + drag | Selects a block: a part of each line |
| Esc | Goes back to one caret |
| Double click, triple click | A word, a line. A drag goes on by words or lines |
| Home | The first letter of the line, then its start. In a wrapped line first the start of the row |

The other keys are those of a [field](text.md), with the ones of the system. When as many lines are pasted as there are carets, each caret gets one.

```csharp
editor.GoTo(line: 120, column: 5);        // as in the message of a compiler: from 1
editor.SelectRange(10, 25);               // from the anchor to the caret, in characters: from 0
editor.Select([new EditorCaret(4), new EditorCaret(30, 35)], main: 1);
var text = editor.GetSelectedText();

// Several changes at once are one step of undo, and the carets go with the text.
editor.Edit([new TextEdit(0, 0, "// "), new TextEdit(40, 3, "")]);
```

## Code

What a `CodeEditor` knows about a language are a few properties:

```csharp
new CodeEditor(document) { Name = "Code", Colorizer = CSharpColorizer.Default, LineComment = "//", IndentsWithTabs = false, TabSize = 4 }
```

- **Brackets and quotes close themselves.** Who writes the closing one goes over it, Backspace between them deletes both, and with a selection they go around it. `Brackets` and `Quotes` say which ones there are.
- **Enter keeps the indent**, and adds one after an open bracket.
- **Tab indents.** Esc and then Tab leaves the editor. In a dialog Esc closes the dialog, so set `AcceptsTab = false` there, and Tab goes to the next control.

| Keys (⌘ in place of Ctrl on macOS) | |
| :--- | :--- |
| Tab, Shift + Tab | Indents the lines, or takes an indent away |
| Ctrl + / | Makes the lines a comment, or takes the comment away |
| Alt + Up, Alt + Down | Moves the lines. With Shift it copies them |
| Ctrl + Shift + K | Deletes the lines |
| Ctrl + Enter, Ctrl + Shift + Enter | Begins a new line below or above |
| Ctrl + L | Selects the lines |
| Ctrl + Alt + Up, Ctrl + Alt + Down | Adds a caret above or below |
| Ctrl + D | Selects the word, and then the next one like it |
| Ctrl + Shift + L | Selects all of them |
| Ctrl + Shift + \ | Goes to the other bracket |
| Ctrl + G | Goes to a line, such as `120`, or `120:5` for a character in it. The text is there while somebody writes the number, and Esc goes back |

### Find and replace

| Keys (⌘ in place of Ctrl on macOS) | |
| :--- | :--- |
| Ctrl + F | Opens the bar. It begins with the text that is selected |
| Ctrl + H, on macOS Alt + ⌘ + F | Opens it with the field for what comes in the place of a match |
| Enter, Shift + Enter in the bar | The next match, the one before |
| F3, Shift + F3, on macOS ⌘ + G | The same while somebody writes in the text |
| Alt + Enter in the bar | Selects all matches, with a caret at each |
| Esc in the bar | Closes it |

The bar looks for a text or for a pattern of .NET, and tells which match is selected and how many there are. A long text is searched by another thread. A pattern that takes too long ends by itself, and the bar says so.

An app can do the same without the bar, or with a bar of its own:

```csharp
editor.Search = new TextSearch(@"\bTODO\b", TextSearchOptions.Pattern);
editor.FindNext();
var found = () => editor.SearchStatus == TextSearchStatus.Running ? "…" : $"{editor.MatchNumber} of {editor.MatchCount}";
editor.ReplaceAllMatches("DONE");   // one step of undo
```

- `ShowFindBar`, `ShowReplaceBar` and `CloseBar` do what the keys do.
- `ReplaceMatch` changes the selected match and goes to the next one, and `SelectMatches` puts a caret at each.
- `EditorPartRenderer.DrawMark` draws the matches, and the two brackets at the caret.

### Colors

The library knows no language. An `ITextColorizer` gets one line at a time, with a number that says how the line before has ended, such as in a comment, and it returns this number for the next line:

```csharp
internal sealed class IniColorizer : ITextColorizer
{
    public bool IsQuick => true;

    public int ColorLine(ReadOnlySpan<char> line, int state, TextColorSpans colors)
    {
        if (line.StartsWith(';'))
        {
            colors.Add(0, line.Length, TextColorKind.Comment);
        }
        else if (line.IndexOf('=') is > 0 and var end)
        {
            colors.Add(0, end, TextColorKind.Name);
        }

        return 0;
    }
}
```

- **It says what a part is, and not how it looks.** The theme gives the colors: `ThemeColor.CodeType` for types, `CodeName` for methods and properties, and those of the texts for the rest. Text without a kind keeps the ink. `EditorPartRenderer.GetTextColor` says which kind has which color.
- **It is called by several threads**, so it keeps nothing between two calls. An error in it turns the colors off, and the application hears of it.
- `IsQuick` says that a line takes a few microseconds. Then a letter has its color in the same frame. Without it, another thread finds the colors, and they come a moment later.
- After a change, only the lines whose number is another one are read again.

The [gallery](../samples/Gallery/Code/) has colorizers for C#, JSON and XML to begin with. That for C# has no compiler, and finds types and methods by what is around a name.

## Notes

An app says something about parts of the text with `SetNotes`:

```csharp
editor.SetNotes("compiler",
[
    new EditorNote(start, length, EditorNoteKind.Error) { Text = "The name 'count' does not exist", LineText = "count does not exist" },
]);
```

| Kind | What a user sees |
| :--- | :--- |
| `Error`, `Warning`, `Information` | A wave below the text, and a sign before the line |
| `Bookmark` | A sign before the line |
| `Current` | A sign and a ground, for the line where a program stands |
| `Added`, `Changed`, `Removed` | A bar beside the lines. Each of the three has another shape |

- `Text` is shown when the pointer rests at the word or at the sign, and a screen reader says it in this line. `LineText` stands behind the end of the line at all times.
- The first argument says who speaks. New notes take the place of those from the same source, and of no others.
- The notes go with the text while somebody writes. When another thread has found them, give the snapshot on which it has worked: they go to their places of now.
- F8 goes to the next problem and says what it is, and Shift+F8 goes to the one before.
- A press on the place of a sign raises `SignPressed`, for a bookmark or a breakpoint. Give the app a command for the same.

`HintSource` tells more about the word at the pointer, such as its type. It can take its time: the notes are there at once, and its content comes to them. Ctrl+K, Ctrl+I shows the same at the caret.

## Fold lines

With a `FoldFinder`, a margin has a mark for each part that can be folded. `IndentFoldFinder` works for most languages, because it only looks at how far a line is indented:

```csharp
new CodeEditor(document) { FoldFinder = IndentFoldFinder.Default }
```

Write an `ITextFoldFinder` of your own for something else. It works on another thread, over a snapshot. With `IsQuick`, a text of some hundred lines is looked through at once, and the marks are there in the first frame.

`Fold`, `Unfold`, `FoldAll` and `UnfoldAll` do it from the app. A caret never stands where nobody sees it: a search, an undo or `GoTo` opens what is folded there, and so does a change of the text. An edit at the end of the line that is still seen does not.

## Completions

With a `Completer`, a list at the caret says how a word can go on. It opens with the first letter, after a character of `IsTrigger`, and with Ctrl+Space:

```csharp
internal sealed class NameCompleter(Compiler compiler) : ITextCompleter
{
    public bool IsTrigger(char character) => character == '.';

    public async ValueTask<IReadOnlyList<TextCompletion>> CompleteAsync(TextCompletionRequest request, CancellationToken cancellationToken)
    {
        var symbols = await compiler.FindSymbolsAsync(request.Text, request.Start, cancellationToken);
        return [.. symbols.Select(symbol => new TextCompletion(symbol.Name) { Kind = TextCompletionKind.Method, Detail = symbol.Type })];
    }
}
```

It is asked once for a word. The editor looks for the letters that come then, first at the start of a text and then inside it. The keyboard stays in the editor: the arrows go through the list, Enter and Tab write what is chosen at each caret behind the same word, and Esc closes the list.

## An editor of your own

Derive from `DocumentEditor`. It has the document, the carets, the keys, the clipboard, input methods and the view. A class of yours changes what a key means:

| Override | Called |
| :--- | :--- |
| `OnTyped` | Before a character is written, for example to write a pair of brackets |
| `OnEnter`, `OnTab` | For these keys |
| `OnPasting` | With the text of the clipboard, before it is written |
| `OnDocumentChanged` | After each change, with what has changed |
| `OnSelectionChanged` | After a caret has moved |

`Write` writes a text at each caret as a person does, and `Edit` changes any part.

What it shows can be changed too:

- **A margin of your own** stands before the text: derive from `EditorMargin`, draw the lines that `GetShownLine` tells, and add it with `AddMargin`. `FindLineAt` says which line somebody presses.
- **The letters** have the size and the font of `TextKind`. With `TextKind.Code` all have the same width.
- `DrawBehindLine` and `DrawOverLine` draw behind and above the letters of each line that is seen. A property that they read draws them again, and so does `InvalidateLines`.
- `GetPlaceOf` says where a character is in the editor, and `GetPositionAt` which one is at a point. So an app can put something of its own at a word.
- `AddBelowLine` puts any visual between two lines, such as a comment of a review. It goes with its line.
- `Commands` has all commands with their keys. Add one, or give one other keys. The editor has pairs that begin with Ctrl+K, such as the one for "Fold all". When Ctrl+K opens the `CommandPalette` of your app, add this command to `Commands` too: it takes the place of the pairs.

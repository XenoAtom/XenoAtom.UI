# Editor for code and large texts

The text is in a `TextDocument`. A `CodeEditor` shows it. For a few lines in a form use `TextArea`.

```csharp
var document = TextDocument.Open(file);                 // a FileGrant. Returns at once, loads in the background
var editor = new CodeEditor(document) { Name = "Text", WrapsLines = true, LineComment = "//" };
var replace = new DialogButton("Replace") { IsDangerous = true };
var save = new Command("Save", async () =>
{
    try
    {
        if (!await document.SaveAsync(file)             // false: the file has changed on the disk, nothing was written
            && await Dialog.AskAsync(editor, "The file has changed on the disk. Replace it?", replace, DialogButton.Cancel) == replace)
        {
            await document.SaveAsync(file, replacesChanges: true);
        }
    }
    catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
    {
        problem.Value = $"Not saved. {error.Message}";
    }
})
{
    Gesture = KeyGesture.Primary(Key.S),
    CanExecute = () => document.IsModified && !document.IsLoading,
};
new EdgeLayout()
    .Bottom(new StatusBar(new StatusItem("").Text(() => $"Line {editor.Line}, column {editor.Column}")))
    .Center(new Plate(editor) { Padding = default });
```

- `SaveAsync` writes in the encoding of the file. Latin-1 does not have all characters, and then it throws an `InvalidDataException`. `document.Format = document.Format with { Encoding = TextEncoding.Utf8 }` takes UTF-8 from then on.
- Several carets, find (Ctrl+F) and replace (Ctrl+H, on a Mac ⌘⌥F), brackets, moving lines, comments (with `LineComment`) and undo are there. 100 MB are fine.
- The document: `new TextDocument("text")`, `GetText(start, length)`, `Replace(start, length, text)`, `LineCount`, `GetLine(index)`, `Undo()`, `IsModified`, `LoadError`, `LoadProgress`. Positions are characters from 0, and `Line` and `Column` of the editor count from 1.
- All of the text: `document.GetText(0, document.Length)`. Avoid it at each change.
- For work on another thread take `document.CurrentSnapshot`: it never changes. `new TextSearch("two", TextSearchOptions.WholeWords).FindNext(snapshot, 0)` searches in it.
- Several edits as one step of undo: `editor.Edit([new TextEdit(0, 0, "// "), new TextEdit(12, 1, "2")])`.
- Go to a place: `editor.GoTo(line, column)`, `editor.SelectRange(anchor, caret)`.
- Folding: `FoldFinder = IndentFoldFinder.Default` folds by indentation. Then `Fold(line)`, `Unfold(line)`, `FoldAll()` and `UnfoldAll()` work. For other rules implement `ITextFoldFinder`: it reads only the snapshot that it gets, because it runs on another thread for a large text. It adds `new TextFold(firstLineIndex, lastLineIndex)`, with lines from 0.
- `HintSource = async (position, cancel) => …` gives the visual that the pointer shows over a character, or `null`.
- In a dialog set `AcceptsTab = false`, or Tab writes a tab.

## Another program changes the file

Nothing watches the file. Look when the user comes back to the window:

```csharp
editor.Watch(() => window.IsActive, isActive =>
{
    if (isActive)
    {
        _ = LookAtFileAsync();
    }
});

async Task LookAtFileAsync()
{
    try
    {
        if (!await document.HasFileChangedAsync() || document.IsLoading)
        {
            return;
        }

        if (document.IsModified)
        {
            problem.Value = "Another program has changed the file too. Saving asks before it replaces that.";
            return;
        }

        await document.ReloadAsync(keepsSteps: true);       // one step of undo. Carets and folds stay
    }
    catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
    {
        problem.Value = $"Not read again. {error.Message}";
    }
}
```

## Notes and completions

```csharp
editor.SetNotes("compiler", [new EditorNote(4, 5, EditorNoteKind.Warning) { Text = "'count' is not used" }]);      // start, length
editor.Completer = new WordCompleter(["port", "name"]);
```

```csharp
sealed class WordCompleter(string[] words) : ITextCompleter
{
    public bool IsTrigger(char character) => character == '.';

    public ValueTask<IReadOnlyList<TextCompletion>> CompleteAsync(TextCompletionRequest request, CancellationToken cancel)
        => new([.. words.Select(static word => new TextCompletion(word))]);
}
```

New notes of the same source replace the old ones. F8 goes to the next. The completer is asked once for a word, and the editor filters.

Colors of a language: [syntax-colors](syntax-colors.md). More: <https://xenoatom.github.io/ui/docs/code-editor.md>

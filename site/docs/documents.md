---
title: Long pages and large texts
---

# Long pages and large texts

A `DocumentFlow` shows a page to read: headings, text, code and pictures, as long as you like. For a large file that the user edits, use a `TextDocument`.

<!-- given:
FileGrant file = null!;
DocumentFlow answer = new();
FlowPart? FindChapter(Uri address) => null;
-->

```csharp
var page = new DocumentFlow
{
    Name = "Release notes",
    Parts =
    {
        new TextPart("Version 2") { Kind = TextKind.Title },
        new TextPart("It opens ", new ParagraphRun("large files") { IsStrong = true }, "."),
        new TextPart("Search in all files") { Marker = "•" },
        new TextPart("A new start page") { Marker = "•" },
        new CodePart("dotnet add package XenoAtom.UI") { Title = "Shell" },
    },
};
```

![A title, a sentence, two list items and a line of code with a copy button](../img/shots/documents-light.webp)

| Part | Shows |
| :--- | :--- |
| `TextPart` | Text with links, bold words and code. `Kind` makes it a heading, `Marker` a list item, `IsQuote` a quote |
| `CodePart` | Code with a button to copy it |
| `VisualPart` | Any visual, such as a picture, a chart or a button |

The user can select text over all parts and copy it. Only the parts near the view exist as visuals, so a page with ten thousand parts opens as fast as a short one.

There is no Markdown reader in the framework. If you have Markdown, parse it with a library and create the parts from the result.

## Text that is still being written

For an answer that arrives bit by bit, change the last part, and let the page follow:

```csharp
var last = new TextPart("");
answer.FollowsEnd = true;
answer.Parts.Add(last);

last.Runs = ["The answer is "];
last.Runs = ["The answer is 42."];
```

`FollowsEnd` keeps the end visible. When the user scrolls up, it stops, and it continues when they are back at the end.

## Links and chapters

`GoTo` scrolls to a part. A handler on the page can catch links to your own chapters:

```csharp
answer.AddHandler(Paragraph.LinkOpeningEvent, (_, e) =>
{
    if (FindChapter(e.Address) is { } chapter)
    {
        answer.GoTo(chapter);
        e.IsHandled = true;
    }
});
```

## A file of 100 MB

A `TextDocument` holds a text of any size, with undo. `Open` returns immediately, and the text arrives in the background:

```csharp
var document = TextDocument.Open(file);
var editor = new CodeEditor(document) { Name = "Text", WrapsLines = true };

var replace = new DialogButton("Replace") { IsDangerous = true };
var save = new Command("Save", async () =>
{
    if (!await document.SaveAsync(file)
        && await Dialog.AskAsync(editor, "The file has changed on the disk. Replace it?",
            replace, DialogButton.Cancel) == replace)
    {
        await document.SaveAsync(file, replacesChanges: true);
    }
})
{
    CanExecute = () => document.IsModified && !document.IsLoading,
};
```

- **`SaveAsync`** keeps the old file until the new one is complete. It returns `false` if the file on the disk has another size or time than when you opened it, and then it writes nothing. A full disk or a missing permission is an exception: [catch it](errors.md), or the app ends with the text unsaved.
- **`IsModified`** is `false` again when the user undoes everything.
- **`LoadError`** says why a file could not be read.

## Work on a text in the background

`CurrentSnapshot` is the text as it is now. It never changes, so any thread can read it:

```csharp
var document = new TextDocument("one\ntwo\n");
var snapshot = document.CurrentSnapshot;
var search = new TextSearch("two", TextSearchOptions.WholeWords);
var found = await Task.Run(() => search.FindNext(snapshot, start: 0));
```

## Next step

The [code editor](code-editor.md) adds colors, completions and notes.

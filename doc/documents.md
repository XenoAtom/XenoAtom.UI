# Large texts

<!-- given:
FileGrant file = null!;
TextDocument document = null!;
TextSnapshot snapshot = null!;
CancellationToken cancellationToken = default;
int place = 0;
-->

`TextDocument` is a text of any size, with undo, for an editor. An edit takes some microseconds in a file of 100 MB, and undo takes as long for one letter as for the whole text. For the text of one field, a `TextBox` needs none of this: see [Text](text.md).

```csharp
var document = new TextDocument("one\ntwo\n");
document.Replace(4, 3, "three");
document.Undo();

// All of it is one step of undo.
using (document.BeginStep())
{
    document.Insert(0, "// ");
    document.Insert(document.Length, "\n");
}
```

The document belongs to the UI thread as soon as something there has read it. A function that reads it runs again after a change, as with a `State<T>`: `new TextBlock(() => $"{document.LineCount} lines")`.

## Files

```csharp
var document = TextDocument.Open(file);   // a FileGrant, from a dialog for example
await document.Loading;                   // not needed to show it

if (!await document.SaveAsync(file))
{
    // Somebody else has changed the file. Nothing was written. Ask, and then:
    await document.SaveAsync(file, replacesChanges: true);
}
```

- **`Open` returns at once.** The text comes in parts from another thread. It can be read and shown meanwhile, and be changed when `IsLoading` is `false`. When the file cannot be read to its end, `LoadError` says why, and the document stays as it is: to save it would destroy the rest.
- **A file that nobody has changed stays the same, byte for byte.** `Format` has the encoding (UTF-8, UTF-16 or Latin-1), the byte order mark, and the line break for new lines. Another encoding makes the document modified, as another text does. When the line break changes in a step, undo brings the old one back. Mixed line breaks stay, and so do bytes that are no UTF-8.
- **A binary file is refused** with an `InvalidDataException`.
- **`SaveAsync` keeps the old file until the new one is complete.** It writes a new file beside the old one, which then takes its place. Only where the application may change the file and not its folder does it write into the file itself; it gives the old content back when that fails, but a computer that stops in this moment can leave a part of both. The file keeps its rights, and a link stays a link. What is changed while it writes makes `IsModified` true again, and undo comes back to the text that was saved.
- **It writes nothing over the changes of others.** This is also so through a link or another name of the file. An app that writes a `TextContent` itself gives it to `MarkSaved` afterwards.
- **Changes by others:** ask `HasFileChangedAsync` when a window becomes active, and call `ReloadAsync` or not. While it reads, `IsLoading` is `true` and nobody can write, so nothing is lost that somebody writes meanwhile. `ReloadAsync(keepsSteps: true)` makes the new text one step of undo, and carets stay where the text is the same. The one that takes a file is for a text that has none, such as one that was kept while its file was gone.
- **When the app gives a file another name**, `MoveTo` tells the document, which goes on with its text and its steps.
- `IsModified` compares with the text that was saved, so undo can make it `false` again.
- **`TakeBack` is an undo without a trace:** `Redo` does not bring the step again, but what there was before it. It is for a step of the app that has failed, such as a replacement whose file cannot be written.

`TextContent.ReadAsync` and `WriteAsync` do the same with a stream, on any thread and without an app.

## Work on another thread

`CurrentSnapshot` is the text as it is now, for ever. It is made at once, and any thread can read it.

```csharp
var snapshot = document.CurrentSnapshot;
var count = await Task.Run(() =>
{
    var count = 0;
    using var lines = snapshot.ReadLines(0);
    while (lines.MoveNext())
    {
        count += lines.Text.Contains("TODO", StringComparison.Ordinal) ? 1 : 0;
    }

    return count;
});

// What has changed meanwhile, to move a result to its new place.
if (document.TryGetChanges(snapshot.Version, out var changes))
{
    foreach (var change in changes)
    {
        place = change.Move(place, staysBefore: false);
    }
}
```

A `TextChange` has the characters and the lines that were replaced, and `Move` gives the new place of an old one. The document remembers some thousand changes. When it does not know them any more, `TryGetChanges` returns `false`, and the work begins again.

## Find

`TextSearch` finds a text or a pattern of .NET in a snapshot, on any thread:

```csharp
var search = new TextSearch("TODO", TextSearchOptions.MatchesCase | TextSearchOptions.WholeWords);
var next = search.FindNext(document.CurrentSnapshot, start: 0);          // null when there is none

var matches = new List<TextRange>();
search.FindAll(snapshot, 0, snapshot.Length, matches, maxCount: 100_000, cancellationToken);
```

A word in 100 MB takes some ten milliseconds. A pattern takes longer, so look for it on another thread. It sees one line at a time, and a line that needs more than a second ends the search with a `RegexMatchTimeoutException`.

## Limits

A text has up to 2,147,483,647 characters. All of it is in memory: one byte for a character in the parts that are Latin-1, otherwise two.

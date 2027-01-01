# Long texts to read

```csharp
var page = new DocumentFlow
{
    Name = "Release notes",
    Parts =
    {
        new TextPart("Version 2") { Kind = TextKind.Title },
        new TextPart("It opens ", new ParagraphRun("large files") { IsStrong = true }, "."),
        new TextPart("Search in all files") { Marker = "•" },
        new TextPart("Read the guide first.") { IsQuote = true },
        new CodePart("dotnet test") { Title = "Shell" },                  // with a button to copy
        new VisualPart(static () => new Image("photos/alps.jpg") { Height = 200 }),
    },
};
```

- Only the parts in view have visuals: ten thousand are fine. It scrolls itself. Text can be selected over all parts.
- `ContentWidth` is 720, so that lines stay readable.
- A run is `IsStrong`, `IsEmphasized`, `IsStruck`, `IsCode`, or has a `Link`.
- **There is no Markdown reader.** Parse it with a library and create the parts.
- `page.GoTo(part)` scrolls to a part, `TopPart` is the one at the top, for a list of chapters.
- Links to your own chapters: `page.AddHandler(Paragraph.LinkOpeningEvent, (_, e) => { if (Find(e.Address) is { } part) { page.GoTo(part); e.IsHandled = true; } })`.

## An answer that arrives bit by bit

```csharp
var answer = new DocumentFlow { Name = "Answer", FollowsEnd = true };
var last = new TextPart("");
answer.Parts.Add(last);
var text = new System.Text.StringBuilder();
await foreach (var word in words)
{
    text.Append(word);
    last.Runs = [text.ToString()];
}
```

Change only the last part, and add a part for each finished paragraph: the others are then never measured again. `FollowsEnd` stops when the user scrolls up, and goes on at the end.

A chat: a `DocumentFlow` with one or more parts for each message in the center, and a `TextArea` with `EnterCommits = true` at the bottom.

Short texts with links: `Paragraph`, skill `xenoatom-ui`. A text to edit: [editor](editor.md). More: <https://xenoatom.github.io/ui/docs/documents.md>

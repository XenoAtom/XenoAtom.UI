# Long pages

<!-- given:
Bitmap source = null!;
DocumentFlow page = null!;
FlowPart? FindChapter(Uri address) => null;
-->

A `DocumentFlow` is a page to read, as long as it may be: release notes, help, a report, an answer that is being written. It has texts, code, pictures and any other visual, one below the other, and the user selects over all of it.

```csharp
new DocumentFlow
{
    Name = "Release notes",
    Parts =
    {
        new TextPart("Release notes") { Kind = TextKind.Title },
        new TextPart("Version 2 opens ", new ParagraphRun("large files") { IsStrong = true }, "."),
        new TextPart("Search in all files") { Marker = "•" },
        new CodePart("dotnet add package XenoAtom.UI") { Title = "Shell" },
        new VisualPart(() => new Image(source)) { Text = "The new window" },
    },
}
```

For a short text in a view, a [`Paragraph`](text.md#parts-with-different-looks) and a [`TextSelectionArea`](text.md#select-over-several-texts) are simpler. Many items of the same kind belong in a [list](lists.md).

## The parts

A part is data and no visual. The flow makes a visual for it while it is near the view, so a page of ten thousand parts opens as fast as a short one.

| Part | What it is |
| :--- | :--- |
| `TextPart` | A text of the same runs as a `Paragraph`, with links and code in it. `Kind` makes a heading of it, `Marker` an item of a list, and `IsQuote` a quote |
| `CodePart` | Lines of code on a plate, with a button that copies them. `Title` says the language or the file, and `Colorizer` is one of a [`CodeEditor`](editors.md). Long lines scroll to the side, or go on in the next one with `WrapsLines` |
| `VisualPart` | Any visual: a picture, a chart, a table, a button |

- **`Indent`** moves a part to the side by some steps, such as a list in a list.
- **The room above a part** comes from the look: much above a heading, little between two items of a list. `SpaceAbove` is for one that needs another.
- **A change is a write** to a property of the part: `answer.Runs = [text]`. A part follows a value with `part.Bind.Runs.BindTo(…)`.
- **`Parts` is a `BindableList`.** Put parts into it and take them out at any time, on the UI thread. What the user reads stays where it is.

There are two forms of a `VisualPart`. With a function the visual exists only while somebody can see it, and what it has to remember is a state of the app. With a visual it is always the same one, for a field in which somebody writes.

## Where the user is

- **`TopPart`** is the part at the top of the view, and **`GoTo(part)`** brings one there. This is all that a table of contents needs. `samples/Gallery/Samples/DocumentFlowSample.cs` has one.
- **`FollowsEnd`** goes to the end and stays there while something is added. It rests when the user scrolls away or selects something, and goes on when they are at the end again.
- **`ItemFilter`** leaves parts out, such as those of a chapter that is closed.
- **`ContentWidth`** says how wide the text gets, by default 720. In a wider flow the page stands in the middle. It grows with the text size.

The height of a part is known when it has been near the view, and is an estimate before. So the scroll bar of a long page gets more exact while somebody reads.

## Selection

It works as in a [`TextSelectionArea`](text.md#select-over-several-texts), and also over parts that nobody has seen: a drag beyond the edge scrolls, a double click selects words, and the menu copies.

- **The copy** has a new line between two parts, and the marker of an item before its text.
- **A `VisualPart`** is selected whole, and copied as its `Text`: the words for a picture, or the rows of a table with tabs between the cells. Without one it leaves nothing in the copy. A control in it keeps the pointer for itself.
- **For the app** there are `GetSelectedText`, `SelectAllText` and `ClearSelection`.

| Keys | What they do |
| :--- | :--- |
| Arrows, Page Up, Page Down, Home, End | Scroll |
| Shift with them | Select, from where the pointer was or from the first text in the view |
| Ctrl+A, Ctrl+C (Cmd on a Mac) | Select all, and copy |
| Tab | Goes to the links and the controls near the view |
| Esc | Selects nothing |

## Links

A link opens as in a [`Paragraph`](text.md#parts-with-different-looks). The event goes up to the flow, so one handler is enough for all of them:

```csharp
page.AddHandler(Paragraph.LinkOpeningEvent, (_, e) =>
{
    if (FindChapter(e.Address) is { } chapter)
    {
        page.GoTo(chapter);
        e.IsHandled = true;
    }
});
```

## Looks and screen readers

`Skin.GetDocumentFlow` draws the page, and `Skin.GetFlowRow` a part. A look changes the room between the parts, the plate of code or the line of a quote with a class from [`TimbreFlowRow`](looks.md).

A screen reader hears a document, with headings, texts and links in their order. It knows the parts near the view, and scrolls to the others.

## What it does not do

- **It reads no Markdown** or HTML. An app that has such a text makes the parts from it.
- **A search in the page, footnotes, and tables whose cells can be selected** are not there.
- **Code of thousands of lines** belongs in a `CodeEditor` with a height, in a `VisualPart`.

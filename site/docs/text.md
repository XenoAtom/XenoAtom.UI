---
title: Text
---

# Text

A `TextBlock` shows plain text. A `Paragraph` adds links, bold words and code.

<!-- given:
string path = "/Users/ada/projects/engine/notes/2026/analytical-engine.txt";
Uri notes = new("https://xenoatom.github.io");
-->

```csharp
new VStack(
    new TextBlock("Backup").Kind(TextKind.Title),
    new TextBlock("Last run 5 minutes ago").Color(ThemeColor.InkSoft),
    new Paragraph("Read the ", new ParagraphRun("release notes") { Link = notes },
        " before you run ", new ParagraphRun("install") { IsCode = true }, ".")).Spacing(8)
```

![A title, a gray line, and a sentence with a link and a word of code](../img/shots/text-light.webp)

## Size and style

Choose the kind of a text instead of a font size:

| `TextKind` | For |
| :--- | :--- |
| `Display`, `Headline`, `Title`, `Heading`, `Subheading` | Titles, from large to small |
| `BodyLarge`, `Body`, `BodySmall` | Text to read. `Body` is the default |
| `Label`, `LabelStrong`, `Caption`, `Overline` | Words around controls |
| `Code`, `Numeric`, `Readout` | Code and numbers |

The theme has a size and a weight for each kind, and they grow when the user asks for larger text.

`Color` takes a role, such as `ThemeColor.InkSoft` for a less important text. [Themes](themes.md#use-roles-not-colors) explains why.

## A text that changes

```csharp
var count = new State<int>(12);
new TextBlock(() => $"{count.Value} files");
```

The function runs again when `count` changes. It does not allocate a new string each time, so a text can change in every frame.

## When there is too little space

A text wraps to more lines. To keep it short, limit the lines:

```csharp
new TextBlock(path) { MaxLines = 1, Trimming = TextTrimming.Middle }.MaxWidth(260)
```

This shows the start and the end of the path, with a `…` between them. Without `Trimming`, the `…` is at the end. Screen readers and tests still get the whole text.

`TextAlign` moves the lines inside the text block. To move the whole block, use an [alignment](layout.md#who-gets-the-space).

## Mark a part of a text

`Spans` give a part a color, a weight or the font for code:

```csharp
new TextBlock("Run dotnet test first.")
{
    Spans = [new TextSpan(4, 11) { IsMono = true, Color = ThemeColor.AccentInk }],
};
```

This fits a match in a search result, because the text itself stays as it is. To write a sentence with links and bold words, a `Paragraph` is easier. Its runs can be `IsStrong`, `IsEmphasized`, `IsStruck` or `IsCode`.

A link opens in the user's browser, or in the mail app for `mailto`. Other addresses than `http`, `https` and `mailto` do not open.

## Let the user select and copy

A text cannot be selected by default. Turn it on for one text:

```csharp
new TextBlock("Error 0x80070020").IsSelectable(true)
```

To select across several texts, as on a web page, put them into a `TextSelectionArea`:

```csharp
new TextSelectionArea(new VStack(
    new TextBlock("Version 2.4").Kind(TextKind.Heading),
    new TextBlock("Faster search, and a new icon.")).Spacing(4))
```

## Next step

Next to text come [images](images.md). For text the user can edit, see the controls for input.

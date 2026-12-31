---
title: "Document flow"
layout: control
---
```csharp
var page = new DocumentFlow
{
    Name = "Help",
    Height = 300,
    Parts =
    {
        new TextPart("Before you begin") { Kind = TextKind.Heading },
        new TextPart("Install the ", new ParagraphRun("SDK") { IsStrong = true }, "."),
        new TextPart("It takes four minutes.") { Marker = "•" },
        new CodePart("dotnet build"),
    },
};
```

- One paragraph: [Paragraph](paragraph.md)
- Items of one kind: [List](list.md)
- A text to change: [Code editor](code-editor.md)

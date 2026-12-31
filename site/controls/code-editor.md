---
title: "Code editor"
layout: control
---
```csharp
var script = new TextDocument("var count = 0;");
var editor = new CodeEditor(script)
{
    Name = "Script",
    Height = 300,
    LineComment = "//",
    FoldFinder = IndentFoldFinder.Default,
};
```

- A text of a few lines: [Text area](text-area.md)
- Code only to read, between texts: [Document flow](document-flow.md)
- The lines of a program that goes on: [Log](log.md)

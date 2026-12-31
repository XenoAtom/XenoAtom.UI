---
title: "Text area"
layout: control
---
```csharp
var text = new State<string>("");
var description = new TextArea
{
    Name = "Description",
    Placeholder = "What has to change?",
    MinRows = 3,
    MaxRows = 8, // It grows with the text until here, and then it scrolls
    MaxLength = 280,
}.Text(text);
```

- One line: [Text box](text-box.md)
- Code, or a text of many megabytes: [Code editor](code-editor.md)
- Only to read: [Paragraph](paragraph.md)

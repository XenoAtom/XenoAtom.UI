# Editors

A `CodeEditor` shows a [`TextDocument`](documents.md) of any size, and somebody writes in it. Only the lines that are seen are read and drawn, so a file of 100 MB opens at once, and a letter takes as long there as in ten lines.

```csharp
var document = TextDocument.Open(file);
var editor = new CodeEditor(document) { Name = "Code" };

new DockLayout()
    .Bottom(new TextBlock(() => $"Line {editor.Line}, column {editor.Column}"))
    .Center(new Plate(editor) { Padding = default })
```

- **The text is the document.** Read it, change it and save it there. The editor follows, and so does a second one that shows the same document: each has its own carets.
- **While a file is read**, its first page is there already and can be scrolled and copied. It can be written when all of it is there.
- `WrapsLines` continues a long line in the next row. Lines that nobody has seen have an estimated height, so the scroll bar can move a little; the text in view stays where it is.
- `TabSize`, `Placeholder`, `IsReadOnly`, `ShowsLineNumbers` are properties like any other.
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
editor.Select(10, 25);                    // from the anchor to the caret, in characters: from 0
editor.Select([new EditorCaret(4), new EditorCaret(30, 35)], main: 1);
var text = editor.GetSelectedText();

// Several changes at once are one step of undo, and the carets go with the text.
editor.Edit([new TextEdit(0, 0, "// "), new TextEdit(40, 3, "")]);
```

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

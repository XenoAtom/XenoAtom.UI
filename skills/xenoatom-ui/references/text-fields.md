# Text fields

| For | Use |
| :--- | :--- |
| One line | `TextBox` |
| Several lines | `TextArea`, from `MinRows` to `MaxRows`, then it scrolls |
| A password | `PasswordBox` |
| Something to find | `SearchBox` |
| A number, a `Guid`, a `TimeSpan` | `NumberBox<T>`, `TextBox.For<T>()` |
| A fixed pattern | `MaskedInput` |
| Any text, with suggestions | `ComboBox` without a type argument |
| Code, or a large text | `TextDocument` and `CodeEditor`, skill `xenoatom-ui-data` |

```csharp
new VStack(
    new TextBox { Name = "Host", Placeholder = "db.example.com", MaxLength = 253 }.Text(host),
    new TextArea { Name = "Notes", MinRows = 3, MaxRows = 8 }.Text(notes),
    new MaskedInput(">AAAA-AAAA-AAAA") { Name = "Serial number" }.Text(serial)).Spacing(8);
```

- `.Text(state)` is two-way, and changes with each key.
- A `Placeholder` is an example, never the label. Use `Name`, or a `Field` with a label: [forms](forms.md).
- Others: `IsReadOnly` (can still be copied), `IsClearable` (a button that empties it), `Prefix`, `Suffix` (a visual in the field).
- Undo, clipboard, context menu and input methods are there.

## Enter, and the end of an edit

| Event | When | For |
| :--- | :--- | :--- |
| `Submitted` | Only Enter | Send, add to a list, search |
| `Committed` | Enter, or leaving the field after a change | Save a setting. Never for sending |

```csharp
var draft = new State<string>("");
new TextBox { Name = "New item" }.Text(draft).OnSubmitted(_ =>
{
    if (draft.Value.Trim() is { Length: > 0 } text)
    {
        items.Add(text);
        draft.Value = "";
    }
});
```

- `Submitted` comes with an empty text too: check it.
- In a `TextArea`, Enter is a new line and Ctrl+Enter (⌘+Enter) submits. With `EnterCommits = true`, as in a chat, Enter submits and Shift+Enter is a new line.
- In a dialog, Enter also presses the main button. `e => { …; e.IsHandled = true; }` prevents it.

## Search

```csharp
var search = new SearchBox { Name = "Search" };
new TextBlock(() => search.Term.Length == 0 ? "All files" : $"Files with {search.Term}");
search.Watch(() => search.Term, term => Find(term));
```

`Text` changes with each key. `Term` follows after a short pause: filter and search with it. `ResultCount` and `TotalCount` show a number in the box.

## Password

```csharp
var password = new PasswordBox { Name = "Password" };
new Button("Sign in").Click(() =>
{
    password.Use(characters => client.SignIn(user, characters));   // a span, valid only in here
    password.Clear();
});
```

It has no `Text`, so that no string with it stays in memory. `Length` and `IsRequired` of its `Field` work, and `Validate` gets a span: `.Validate(static text => text.Length >= 8 ? null : "Use 8 characters or more.")`.

## Masks

`0` a digit, `9` a digit that can be missing, `H` a hexadecimal digit, `L` a letter, `A` a letter or digit, `>` capitals from here. All others appear by themselves, and `\` before a character takes it as it is. `IsComplete` tells whether something is missing.

Focus: `box.Focus()` in a handler, when the box is in the window. More: <https://xenoatom.github.io/ui/docs/text-fields.md>

Whole code, in the folder of this skill: `samples/TextAreaSample.cs`, `samples/MaskedSample.cs`, `samples/SearchBoxSample.cs`.

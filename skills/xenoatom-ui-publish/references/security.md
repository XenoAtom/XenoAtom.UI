# What comes from outside

```csharp
await Dialog.AskAsync(window, $"Delete {VisibleText.Of(fileName)}?", new DialogButton("Delete") { IsDangerous = true }, DialogButton.Cancel);
```

A name can have characters that turn the direction of the text, so that `.exe` looks like `.jpg`. `VisibleText.Of` shows them. `VisibleText.Of(text, 100)` also cuts a long one.

| What | The framework | You |
| :--- | :--- | :--- |
| Links in a `Link` | Opens only `http`, `https`, `mailto` | |
| `Application.Current.Launcher` | Opens all that the system knows | Pass only what the app has made or the user has chosen |
| Pictures | Refuses files that are far too large | |
| Long texts | Get slow and large in a `TextBlock` | `VisibleText.Of(text, 100)`, or a `TextArea` |
| Dropped files | | The ending of a name proves nothing. Limit sizes before you read |
| Passwords | A `PasswordBox` shows them in no log, picture or tool, and does not copy | Turn it into a string as late as possible. Keep secrets in the store of the system, not in the settings file |

- **Write files with `FileGrant.ReplaceAsync`:** the old one stays when the program stops in the middle.
- **`McpEndpoint.Start` only in `#if DEBUG`.** Each program of the same user can connect.
- **A handler for something that only a person may decide** checks `e.IsFromProgram`: true for tools and agents.
- **Regular expressions of the user** need a timeout.

More: <https://xenoatom.github.io/ui/docs/safety.md>

# Safety

<!-- given:
State<FileInfo> file = null!;
-->

What XenoAtom.UI protects, from whom, and what is left to your app. How to report a problem is in [SECURITY.md](../SECURITY.md).

## Who is trusted

| Who | What they can do |
| :--- | :--- |
| The code of the app and its packages | Everything that the user can do. The framework is no sandbox. |
| Programs of the same user, and an administrator | Everything too. They can read the memory of the app without the framework. |
| Other users of the computer | Nothing. |
| Who has made a file, a text, a link or a picture that the app shows | They choose what is seen in its place, and nothing else. |

## What comes from outside

| What | What the framework does | What is left to you |
| :--- | :--- | :--- |
| **Pictures** | An `Image` refuses a file with more than 64 million pixels, one that promises far more than its length can have, and what is no file, such as a pipe. | |
| **SVG files** | The reader opens no other file, and refuses a file that asks for too much. | [Draw one from somebody else with a limit](display.md#svg-files). |
| **Links** | A `Link` opens `http`, `https` and `mailto` only, and no mail that takes a file of the user with it. The address is never a part of a command line. | `Application.Launcher` opens everything that the system knows. Give it only what your app has made, or what the user has chosen. |
| **Names and messages** | A `CodeEditor`, the address of a `Link` and the picture beside the pointer in a drag show the characters that turn the direction of a text. | [Show a name with `VisibleText.Of`](#names-from-outside). |
| **Long texts** | The time to show a text grows with its length and not faster. A million characters in a `TextBlock` take up to a second. | Cut what nobody can read, or use a `TextArea`, which shows a part. |
| **Dropped files and the clipboard** | A path is a full one, without `..`. Linux and macOS give links, and those to other computers are left out. On Windows the path of a file on another computer is a path like others. | The ending of a name says nothing about the content. |
| **Files that the app writes** | `FileGrant.ReplaceAsync` writes a new file beside the old one, with a name that nobody can guess and the rights of the old one. It takes the place of the old one at the end. | A new file has the rights that the system gives it. Set them when only the user may read it, such as for the text of a document that was not saved. |

### Names from outside

A name can have characters that nobody sees. After U+202E the letters go from right to left, so the program `photo`, U+202E, `gpj.exe` reads as `photoexe.jpg`. A new line in a name can put a sentence into a question of your app. `VisibleText` shows them as signs, and leaves all other texts as they are:

```csharp
var question = new TextBlock(() => $"Delete {VisibleText.Of(file.Value.Name)}?");
```

`VisibleText.OfLines` keeps the lines of a text, for the message of an error. `VisibleText.Of(search, 100)` shows only the start of a long text: a message that repeats a search needs this, because somebody can paste a whole file there, and its layout would take gigabytes. All three are for what the user reads: the app works with the real name. In a grid, `Shown = VisibleText.Of` of a `TextColumn` does this, and the editor of its cell still gets the real name. A `TextBox` shows a text as it is, because somebody changes it there.

## Secrets

The text of a `PasswordBox` is in no tree, log, recording, message of the framework or answer to an agent, and a picture or a film covers it. How many characters it has can be seen. `Cut` and `Copy` do nothing in it. A control of your own says `IsSecret` in its [semantics](inspection.md).

The text is never a `string`: it is in an array that is wiped. A `string` that your app makes from it stays in memory for as long as .NET likes. The keyboard, an input method and the clipboard have seen the password before the app.

## Agents

An app has no way in for agents until it calls `McpEndpoint.Start`, and a Release build that has the package gives a warning.

- **Who can connect:** programs of the same user, who can then do all that the user can do in the app. The pipe belongs to the user, and both sides look at who the other one is. On Linux this was tried with a second user, who cannot connect, read the file with the name of the pipe, or take the place of an app that has ended.
- **A client that is wrong or silent** loses its connection, or keeps one of eight. The app and the others go on.
- **Texts of the app can try to give orders to the agent.** Each answer says that they are data, keeps each one in its own line, and writes out what no person sees. This helps, and it is no guarantee: do not let an agent work alone in an app that shows texts of strangers, when it has rights that matter.
- **The tools have the rights of the user:** `app_start` starts a program, and a picture or a film can be written to each path.

## What is not protected

- **A window looks as its app wants.** A user cannot tell a real question of the system from one that an app has drawn.
- **Letters that look like others,** such as a Cyrillic `а` in the address of a link, are shown as they are. The browser that opens it decides.
- **Other programs see the screen and the keys** as far as the system allows it. The framework does not ask it to hide a window from them.

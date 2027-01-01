---
title: Security
---

# Security

Your app shows files, names and links that come from other people. This page says what the framework checks, and what you have to check.

<!-- given:
State<string> fileName = new("letter.txt");
-->

```csharp
var question = new TextBlock(() => $"Delete {VisibleText.Of(fileName.Value)}?");
```

A file name can contain invisible characters. One of them reverses the direction of the text, so that a program looks like a picture: `photoexe.jpg` may really end in `.exe`. `VisibleText.Of` makes such characters visible. Use it wherever a name from outside is part of a question.

## What comes from outside

| What | The framework | You |
| :--- | :--- | :--- |
| **Pictures** | Refuses files that are far too large | |
| **Links** in a `Link` | Only opens `http`, `https` and `mailto` | |
| **`Launcher`** | Opens whatever the system knows | Only pass what your app has made or the user has chosen |
| **Long texts** | Get slower with their length, and take much memory | Show only the start with `VisibleText.Of(text, 100)`, also when a message repeats a search. Or use a [`TextArea`](documents.md) |
| **Dropped files** | Gives you the files that the user has chosen | Do not trust the ending of a name |

## Passwords

Use a `PasswordBox`. Its text does not appear in logs, in pictures, in the [inspector](inspector.md) or in the answers to an [agent](agents.md), and it cannot be copied.

If you turn it into a `string`, that copy stays in memory until .NET removes it. So do this as late as possible.

## Write files safely

When a program is stopped while it writes a file, the file is broken. `FileGrant.ReplaceAsync` writes a new file first, and then replaces the old one. [Files and clipboard](files.md) shows how.

## Tools and agents

An app can only be controlled from outside after it has called `McpEndpoint.Start`. Do this in Debug builds only. Every program of the same user can connect then. The [gallery](templates.md#try-the-gallery) calls it only when you start it with `--agent`.

An agent also reads the texts in your app, and somebody could have written an order for it there. The tools mark all texts as data, but that is no guarantee. Do not let an agent work alone with texts from strangers if it can do damage.

## What it cannot do

- **It is no sandbox.** Your code and the packages you use can do everything the user can do.
- **It cannot hide a window** from programs that record the screen.
- **It cannot prove who is asking.** Every app can draw a window that looks like one of the system.

If you find a hole in the framework, please report it as described in [SECURITY.md](https://github.com/XenoAtom/XenoAtom.UI/blob/main/SECURITY.md), and not in a public issue.

## Next step

That is all you need to ship an app. If a control is missing, [write your own](own-control.md).

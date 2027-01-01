---
title: Inspector
---

# Inspector

The inspector is a second window that shows your running app from the inside: its tree, every property, and where each value comes from.

```sh
dnx XenoAtom.UI.Mcp.Tool inspect
```

![The inspector: the tree at the left, the properties of a progress bar in the middle, a picture of the app at the right](../img/shots/inspector-light.webp)

{{ include "tool-before-release.md" }}

If several apps are running, it shows a list. The terminal is free again when the window is open.

## Prepare the app

An app from the [template](templates.md) is ready. Otherwise, add the package `XenoAtom.UI.Mcp` for Debug builds:

```xml
<PackageReference Include="XenoAtom.UI.Mcp" Condition="'$(Configuration)' == 'Debug'" />
```

Then open the door at the start of the app:

```csharp
#if DEBUG
McpEndpoint.Start(Application.Current);
#endif
```

> [!WARNING]
> Every program of the same user can now control the app. So do not ship it: a Release build with this package gives the warning `XUI100`.

## Answer a question

| Question | Where to look |
| :--- | :--- |
| What is this thing? | **Pick** (<kbd>Ctrl</kbd>+<kbd>P</kbd>), then rest the pointer on it in your app |
| Why does it have this value? | **Properties**: a value that follows something has an orange name. **Why** shows what it follows, with the file and the line |
| Why is it so wide? | **Layout**: its margin, its padding, and the size it wants |
| Why is it off? | **Layout** also says what disables or covers it |
| What does a screen reader see? | **Semantics** instead of **Visuals**, above the tree |

On a Mac, use <kbd>⌘</kbd> instead of <kbd>Ctrl</kbd>.

To try another value, type it into **Properties** and press <kbd>Enter</kbd>. Your app changes at once. The code does not, so copy what you like.

## See the frames

**Time line** (<kbd>Ctrl</kbd>+<kbd>L</kbd>) shows each frame as a bar. A red one was late. Click it to see how long each step took, and what caused the frame. [Diagnostics](diagnostics.md) explains what the numbers mean.

## Send it to somebody

1. Turn on **Record** (<kbd>Ctrl</kbd>+<kbd>E</kbd>).
2. Do what is slow or wrong.
3. Save the recording with <kbd>Ctrl</kbd>+<kbd>S</kbd>.

Others open the file in their inspector. Before it is saved, you see which texts of the app it will contain. Pictures and passwords are never in it.

## Next step

Find out [why something is slow](diagnostics.md), or why it changed at all.

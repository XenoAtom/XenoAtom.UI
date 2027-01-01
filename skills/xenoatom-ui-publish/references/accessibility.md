# Accessibility

```csharp
Application.Run(Desktop.Default.WithScreenReaders(), info, CreateWindow);
```

`WithScreenReaders` is in the package `XenoAtom.UI.AccessKit`. While no reader runs, it only loads AccessKit and makes no tree. All controls of the library tell what they are.

## Names

| It has | Its name |
| :--- | :--- |
| Text, a command, a `Field` around it | This text. Nothing to do |
| None of them: slider, list, chart, image, icon button without a command | Set `Name` |
| Only decoration | No name. The reader skips it |

The name says what it is for, "Volume", not what it is. What happens elsewhere in the window: `window.Announce("Saved")`, or `Announce(text, isUrgent: true)`. A toast and a new error in a field are announced by themselves.

Own drawing needs `Describe`: skill `xenoatom-ui-design`, own controls.

## Keyboard

- All controls work with keys. What you add with the pointer needs a key too: a command with a gesture, or a menu item.
- `OnPointerClicked` on a panel has no focus and no keys. Use a `Button` with another look.
- What only shows on hover is also in the context menu.
- A tool bar is one stop of Tab: `.FocusScope(FocusScope.Group)`. A pane for F6: `.FocusScope(FocusScope.Pane)`.
- Put the focus where the user starts: `search.Focus()` when a page opens.

## To see

- Text has a role with `Ink`. All of them have at least 4.5 : 1 on their grounds.
- A color is never the only sign: a word or an icon with it.
- No fixed height around text, a `ScrollViewer` around a page. Then 200 % works.
- High contrast, text size and less motion come from the system. Do not turn them off with `FollowSystem = SystemLook.None`.

## Check it

- A test that finds each control by role and name finds what a reader finds: `app.Find(Role.Slider, "Volume").Increase()`.
- Pictures with `app.System.TextScale = 2` and `app.System.IsHighContrast = true`.
- Once with a real reader: VoiceOver (⌘F5), Narrator (Ctrl+Win+Enter), Orca (Super+Alt+S).

More: <https://xenoatom.github.io/ui/docs/screen-readers.md>, <https://xenoatom.github.io/ui/docs/keyboard.md>

# Around the work

The controls at the edges of a window show what a person can do and what goes on. All of them show [commands](input.md#commands), so a text, an icon, a key and "can it run now" are written once. A bar with menus is on the page about [menus](popups.md#a-bar-with-menus).

## ToolBar

```csharp
new Plate(new ToolBar([undo, redo], [cut, copy, paste], [find])) { Padding = new InsetsF64(5) }
```

Each array is a group, and a line stands between two groups. A command with an icon shows only the icon. Its text and its keys are in the tooltip, and a screen reader says the text. `Add(command, showsText: true)` shows both. A bar has no face of its own, so put it into a `Plate` or a [`TitleBar`](window-systems.md).

- **What has no room** goes into a menu at the end, and `HasMore` says so. The commands with `CommandImportance.Low` go first, those with `High` last, and among the same ones the last goes first.
- **Other visuals** come in with `Add(visual)`, such as a `SearchBox`. A menu cannot show them, so they stay longer than all commands. `BeginGroup()` draws a line before the next one.
- **A press leaves the keyboard** where it is. So who writes in a field goes on writing after a press on "Bold".
- **The keys:** Tab goes to the bar and leaves it. The arrows, Home and End go through it. A button that loses its room while it has the keyboard gives it to the menu at the end.

## StatusBar

```csharp
new StatusBar(
    new StatusItem("45 running") { Lamp = LampState.Ok },
    new StatusItem(showFailed) { Lamp = LampState.Fault }.Text(() => $"{failed.Value} failed"))
{
    ShowsKeys = true,
}.End(new StatusItem("MEM") { Unit = "MiB" }.Value(() => $"{memory.Value}"))
```

At its start stands what goes on, and at its end what was measured. An item with a command runs it when somebody presses it.

- **`ShowsKeys`** adds what the keys do now: the commands with `CommandImportance.High` and a gesture that can run at the place with the keyboard. They change when somebody goes to another part of the window.
- **What has no room** goes: first the keys, then the items at the end, then those at the start. Of each part the last one goes first.
- **The color of a light is never alone.** The text of the item has to say the state too.
- Values change without an announcement, because a reader would never be silent. Use `Window.Announce` for what a person must hear.

## KeyCap

```csharp
new KeyCap(KeyGesture.Primary(Key.K).Then(new KeyGesture(Key.S)))
```

It shows <kbd>Ctrl</kbd> <kbd>K</kbd> then <kbd>S</kbd> on Windows and Linux, and <kbd>⌘</kbd> <kbd>K</kbd> then <kbd>S</kbd> on a Mac. The names of the keys and the word between them come from [`UIStrings`](languages.md). A screen reader says all of it as one text.

## How they look

`Skin.GetToolBar`, `GetStatusBar`, `GetStatusItem` and `GetKeyCap` give the renderers, see [Looks](looks.md). The buttons of a tool bar are quiet buttons, so `GetButton` draws them.

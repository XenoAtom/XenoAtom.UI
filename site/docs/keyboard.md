---
title: Keyboard navigation
---

# Keyboard navigation

Every control of the library works with the keyboard alone. Your part is to offer a key for what you add with the pointer.

<!-- given:
BindableList<string> tracks = ["Drums", "Bass", "Voice"];
State<string> current = new("Bass");
Visual tools = new TextBlock("Tools"), page = new TextBlock("Page");
TextBox search = new();
-->

Say the user can drag tracks to sort them. Then two commands do the same:

```csharp
Command Move(string text, Key key, int step) => new(text, () =>
{
    var index = tracks.IndexOf(current.Value);
    tracks.Move(index, index + step);
})
{
    Gesture = new KeyGesture(key, KeyModifiers.Alt),
    CanExecute = () => tracks.IndexOf(current.Value) is >= 0 and var index
        && index + step >= 0 && index + step < tracks.Count,
};

var up = Move("Move up", Key.Up, -1);
var down = Move("Move down", Key.Down, 1);
var list = new ForEach<string, string>(tracks, static t => t,
    static t => new TextBlock(() => t.Value));
var buttons = new HStack(new Button(up), new Button(down)).Spacing(8);
var view = new VStack(list, buttons).Spacing(12);
view.Commands.Add(up);
view.Commands.Add(down);
```

![Three tracks, and the buttons Move up and Move down](../img/shots/keyboard-light.webp)

The buttons also help people who can use a mouse, but cannot drag.

## What works already

| Keys | What they do |
| :--- | :--- |
| <kbd>Tab</kbd>, <kbd>Shift</kbd>+<kbd>Tab</kbd> | Go to the next control, or back |
| Arrows, <kbd>Home</kbd>, <kbd>End</kbd> | Move inside a list, a group of buttons, a menu |
| <kbd>Space</kbd>, <kbd>Enter</kbd> | Press the button, open the item |
| <kbd>F6</kbd> | Goes to the next part of the window |
| <kbd>Shift</kbd>+<kbd>F10</kbd> | Opens the context menu |
| <kbd>Alt</kbd> or <kbd>F10</kbd> | Goes to the menu bar, on Windows and Linux |
| <kbd>Esc</kbd> | Closes the menu or the dialog |

A ring shows which control has the focus. It appears after a key and not after a click, so it does not disturb people who use a mouse.

## Help Tab along

A tool bar with ten buttons is ten stops on the way to the page. Make it one, and let <kbd>F6</kbd> jump over it:

```csharp
var bar = tools.FocusScope(FocusScope.Group);
var main = page.FocusScope(FocusScope.Pane);
```

<kbd>Tab</kbd> follows the order of the tree, which is also the order on the screen in most layouts. When you open a page, put the focus where the user starts:

```csharp
search.Focus();
```

[Pointer, keyboard and focus](input.md) has the details.

## What is often forgotten

- **Something that only appears on hover**, such as a delete button in a row. Also put it into the context menu.
- **A tooltip with important text.** Put it where everybody can read it.
- **A visual with `OnPointerClicked`.** It gets no focus and no keys. Use a `Button` with [another look](own-renderer.md) instead.
- **A menu item without a shortcut.** With the [command palette](menus.md), people find it by typing its name.

## Check it

Put the mouse away and do the three most important things in your app. If you get stuck, or do not know where you are, you have found something to fix.

## Next step

Now make sure that [everybody can read it](readable.md).

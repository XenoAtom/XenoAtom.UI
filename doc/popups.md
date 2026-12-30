# Popups and menus

What floats above a window belongs to the visual that opens it. It has the theme of its owner, and closes when the owner goes away, is hidden or is scrolled out of sight. When it does not fit into the window, it gets a window of its own. Nothing in your code changes for this.

## Popups

A `Popup` holds any content.

```csharp
var popup = new Popup(new VStack(volume, balance));
button.Click(() => popup.Open(button));
```

| Property | By default |
| :--- | :--- |
| `Side` | Below the owner. When there is more room on the other side, it opens there |
| `Padding` | 12 |
| `IsDismissedOutside` | A press beside it, Escape and work in another window close it |
| `TakesKeyboard` | The keyboard goes to the first control in it. It goes back when the popup closes |

The press that closes a popup does nothing else in the app. So a click on the button that has opened a popup closes it, and does not open it again.

`Close()` closes a popup and everything that was opened in it, the innermost first. `Closed` is called each time, whatever the reason was. The content stays in the popup while it is closed, with all its values.

## Menus

```csharp
var menu = new Menu(
    new MenuItem(openCommand),
    new MenuItem("Recent", new ForEach<string, string>(files, static file => file, file => new MenuItem(file.Value, () => Open(file.Value)))),
    new MenuSeparator(),
    new MenuItem("Quit", app.Shutdown));

button.Click(() => menu.Open(button));      // below the button
list.ContextMenu(menu);                     // at the pointer
rows.ContextMenu(() => CreateMenuFor(selected));  // a new one each time
```

A `MenuItem` has a [command](input.md#commands) or a menu of its own. It shows what the command says: the text, the keys, whether it is on (`CheckedWhen`), and whether it can run now. The keys in a menu are only shown. They work when the command is also in `Commands` of a visual, of the window or of the application.

`ContextMenu` answers the right button, a finger that stays, Shift+F10, the key for a menu and a screen reader. After a key the menu stands at the visual with the keyboard. When the function returns `null`, the visual around is asked.

| Key | What it does |
| :--- | :--- |
| Up, Down, Home, End | Go through the items. The ones that are off are left out |
| Right, Enter, Space | Open the menu of the item. Enter and Space also use an item |
| Left, Escape | Close the innermost menu. Left leaves the first one open |
| A letter or a digit | Goes to the next item that begins with it |

- A menu that a key has opened has its first item chosen. One that the pointer has opened has none.
- While a menu is open, no key and no shortcut goes to what is behind it.
- The pointer opens the menu of an item after 250 ms, or at once with a click. On its way to this menu it can cross other items: it stays open while the pointer moves towards it.
- All menus have closed before the command runs. So the keyboard is back at its place, and the command can open a dialog. Its `Source` is the owner of the first menu. It is an act of a person when a person has chosen the item.

The letters work with a Latin keyboard. For other scripts see the open steps of the [plan](../.alta/plans/2026-12-29-ui-06-input.md).

## How they look

`Skin.GetFloatPlate`, `GetMenuItem` and `GetMenuSeparator` give the renderers, see [Looks](looks.md). A renderer of an item places and draws `Label` and `Keys`, and shows `IsFocused` and `IsSubmenuOpen`. The large shadow is `Theme.FloatShadow`.

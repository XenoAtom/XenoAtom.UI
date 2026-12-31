# Popups, menus, dialogs and hints

<!-- given:
Application app = null!;
Window window = null!;
Visual icon = null!, volume = null!, balance = null!, list = null!, rows = null!, content = null!, waves = null!;
Form form = null!;
Button button = null!;
Command openCommand = null!, detailsCommand = null!, saveCommand = null!, undoCommand = null!;
BindableList<string> files = null!;
sealed class Row;
Row selected = null!;
Menu CreateMenuFor(Row row) => new();
void Open(string file) { }
void Install() { }
void InstallForAll() { }
void Download() { }
void Save() { }
void Rename() { }
MenuBar bar = null!;
sealed record Service(Command Restart);
BindableList<Service> services = null!;
State<int> length = new(4);
-->

What floats above a window belongs to the visual that opens it. It has the theme of its owner, and closes when the owner goes away, is hidden or is scrolled out of sight. When it does not fit into the window, it gets a window of its own. Where the window system has none for it, or while it is behind a dialog, its content scrolls. Nothing in your code changes for this.

In the window it keeps 8 units of space to each edge, as long as its content has room. The space gets smaller before the content does. When its owner is nearer to an edge, the distance of the owner counts. So a menu at the edge stays aligned with its title.

## Popups

A `Popup` holds any content.

```csharp
var popup = new Popup(new VStack(volume, balance));
button.Click(() => popup.Open(button));
```

| Property | By default |
| :--- | :--- |
| `Side` | Below the owner. When there is more room on the other side, it opens there. With `Over` it lies on the owner |
| `Padding` | 12 |
| `IsDismissedOutside` | A press beside it, Escape and work in another window close it |
| `TakesKeyboard` | The keyboard goes to the first control in it. It goes back when the popup closes |

The press that closes a popup does nothing else in the app. So a click on the button that has opened a popup closes it, and does not open it again.

`Open` at the same owner leaves an open popup as it is, and at another owner it moves the popup there. At an owner that nobody can see it does nothing. `Close()` closes a popup and everything that was opened in it, the innermost first. `Closed` is called each time, whatever the reason was. The content stays in the popup while it is closed, with all its values. The commands and the `KeyDown` of the owner hear of a key that nothing in the popup has used, but the owner does nothing with it by itself: Enter in the popup of a button does not press the button.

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
| Letters and digits | Go to the next item that begins with them. The same letter again goes on to the next one, and after a second it is a new word |

- A menu that a key has opened has its first item chosen. One that the pointer has opened has none.
- While a menu is open, no key and no shortcut goes to what is behind it.
- The pointer opens the menu of an item after 250 ms, or at once with a click. On its way to this menu it can cross other items: it stays open while the pointer moves towards it.
- All menus have closed before the command runs. So the keyboard is back at its place, and the command can open a dialog. Its `Source` is the owner of the first menu. It is an act of a person when a person has chosen the item.

The letters come as text, so they work with each keyboard and input method. When a finger has opened the menu, no keyboard comes up on the screen.

## A button with a menu

```csharp
new SplitButton("Install", new Menu(
    new MenuItem("Install for all users", InstallForAll),
    new MenuItem("Download only", Download))) { MenuName = "More ways to install" }.Primary().Click(Install)
```

A `SplitButton` does the usual thing with one press, and its arrow has a menu with others of the same kind. With a [command](input.md#commands) in the place of the text it is off while the command is. The menu still opens then.

- **The keys:** it is one stop for Tab. Left and Right go from the action to the arrow and back. Down opens the menu from both, and Enter and Space press the part with the keyboard.
- **`MenuName`** is what a screen reader says for the arrow. Without it, it says "Other actions".

When no action is the usual one, use a `Button` that opens a menu.

## A bar with menus

```csharp
var bar = new MenuBar(
    new MenuBarItem("File", new MenuItem(openCommand), new MenuSeparator(), new MenuItem("Quit", app.Shutdown)),
    new MenuBarItem("View", new MenuItem(detailsCommand)));

window.Content = new VStack(bar, content);                 // on a plate of its own
window.TitleBar = new TitleBar { Content = bar };          // or on the title, at its start
```

| Key | What it does |
| :--- | :--- |
| F10, or Alt pressed and let go alone | Gives the keyboard to the bar, and back to where it was |
| Alt with a letter | Opens a menu. The letters have a line below them while Alt is down or the bar has the keyboard |
| Left, Right | Go to the menu beside it, also while one is open |
| Down, Enter, Space, a letter | Open the menu |
| Escape | Closes the menu, and then gives the keyboard back |

- **The pointer** opens a menu with a press. While one is open, the pointer goes to the next one without a press. A button that is held chooses the item where it is let go.
- **Tab** never goes to the bar, and a press on it takes the keyboard from nobody. A command gets what had the keyboard before as its `Source`. A popup that is open closes when the bar gets the keyboard.
- **The letters** are found by themselves: the first one of each name that no other name has. `MenuBarItem.Letter` chooses another one, and one that is chosen twice goes from one name to the next. They are only in the bar, because in a menu each letter goes to the next item that begins with it. A letter that is not Latin works after Alt or F10, not together with Alt. A shortcut with Alt comes before a letter, also one of `Application.Commands`.
- **In less room** the last menus are in one at the end of the bar.

**On macOS** the menus are in the menu bar of the system while the user works with the window, between the menu of the app and "Window". The bar itself is not there and takes no room. The menus follow their values as always. The keys still go to the window first, so a control can use them. While no window is active, a shortcut runs from the menu bar. The windows go on while a menu is open, and the menus change after it has closed. A window without a bar leaves the menus of the last one. Behind a dialog all items are off, and a bar that is hidden has no menus there. A key without Command, Control or Option is not shown, because the menu bar would take it. Set `UsesSystemMenu` to `false` for menus that belong to a part of a window.

## The palette with all commands

```csharp
var palette = new CommandPalette()
    .Add(bar)                                                   // each menu is a group
    .Add("Services", () => services.Select(s => s.Restart));    // asked each time it opens

window.Commands.Add(new Command("Find a command", () => palette.Open(window)) { Gesture = KeyGesture.Primary(Key.K) });
```

A field finds a command by parts of its name, in any order and without regard to capitals and accents: `n rest` finds "Restart melody.network". The name of the group counts too. What begins with the text comes first, then what has a word that does.

- It has the commands that **can run at the moment** when it opens: what was added, and what the window can do at the place with the keyboard, such as "Paste" in a text field. Each command is there once. In a dialog there are only the commands of the dialog.
- **The last five** that were used come first. The palette keeps their names while the app runs, so keep the palette, and give a command the same name each time.
- **Up, Down, Page Up and Page Down** go through the commands while the keyboard stays in the field. Enter runs the chosen one, and so does a press on a row. Escape and a press beside it close the palette.
- The keyboard is back at its place before the command runs, and its `Source` is the visual with the keyboard.
- Items that a `ForEach` makes in a menu are there only while the menu is open, or in the menu bar of macOS. Add their commands as a group.
- With 5,000 commands it opens in 1 ms, and a letter takes 0.4 ms, measured on an Apple M4 Pro.

## Dialogs

A dialog asks something, and the code goes on with the answer. The UI thread does not wait: the window still draws and animates.

```csharp
var answer = await Dialog.AskAsync(window, "Save the changes?", DialogButton.Save, DialogButton.Discard, DialogButton.Cancel);
if (answer == DialogButton.Save)
{
    Save();
}
```

A `Dialog` with a content of its own is for a form. It keeps the content while it is closed, so it can open again.

```csharp
var rename = new Dialog("Rename the file", form, new DialogButton("Rename") { IsMain = true, Check = form.Check }, DialogButton.Cancel);
if ((await rename.ShowAsync(list)).IsMain)
{
    Rename();
}
```

- **Where it stands:** `ShowAsync(owner)` opens it above the window of the owner. Nothing behind it can be used, and all menus and popups of the window close first. `ShowAsync()` opens a window of its own, as large as its content, and the other windows can still be used. Where the system shows only one window, it stands over the content of this one, see [Window systems](window-systems.md#what-a-window-system-can-do).
- **The keyboard** goes to the first control of the content. When there is none, it goes to the safe button. Tab stays in the dialog. The keyboard goes back to its place when the dialog closes.
- **The answer** is always one of the buttons, and comes once.
- **`IsMain`:** Enter gives this answer when the control with the keyboard does not use the key. A button uses it. So in a question without a field, where the safe button has the keyboard, Enter gives the safe answer, and this button has the ring.
- **`IsSafe`:** nothing happens with this answer. Escape gives it, and so does the end of the owner or of the window. A dialog with several buttons needs one, such as `DialogButton.Cancel`.
- **`Check`** runs when the user chooses the answer. With `false` the dialog stays open. The one of a form shows what is missing, see [Required fields](text.md#required-fields). With `CanChoose` the button is off instead, until the function returns `true`. Neither counts for the safe answer, so a dialog with a `Check` needs one, also when it has only one button.
- **`IsAnsweredByPerson`** is `false` after a test, an agent or code. Check it right after the `await` when only a person may decide: it belongs to the last answer.
- When the window is small, the title and the content scroll, and the buttons stay. In a narrow window they take several lines, and one that is too low for them shows those around the button with the keyboard.

> [!NOTE]
> When the last window closes, its dialogs still give their answers, and the code after the `await` runs before the application ends. It can use its controls. Code that then waits for something else, such as a file or a delay, goes on on another thread after the end, and cannot use a control any more. To ask before a window closes, open the dialog in `Window.Closing`.

## Tooltips

```csharp
new Button(icon).Tooltip("Cut");
new Plate(waves).Tooltip(() => $"{length.Value} bars");   // follows the value, also while it is open
new Button(saveCommand);                                  // the description of the command, and its keys
```

The hint comes when the mouse stays for 250 ms. The next one comes at once, so a user can read along a toolbar. A press, a key, a dialog and another window close it, and so does scrolling its visual. It comes again only when the mouse has left the visual and comes back, not when a popup over it closes. It never takes the keyboard, and the pointer goes through it.

- A finger and the keyboard never see it. So a hint says nothing that is nowhere else.
- A screen reader and a tool get its text as the help of the visual.
- At a visual higher than 80, the hint stands at the pointer.
- A button with a command has none while the command has neither a `Description` nor keys: the button says all of it.
- The hint of a secret, such as a password box, is not in the tree that tools read.
- While the window [watches what a person has seen](window-systems.md), there are no hints. They could cover the question.

## Toasts

A toast says that something has ended. It goes by itself.

```csharp
Toast.Show(list, "3 files are in the trash", undoCommand);
```

It stands in the lower corner of the window for 4 seconds. It stays longer while the pointer or the keyboard is on it, and behind a dialog. It does not go with its owner, only with the window. Up to three stand above each other. When a fourth comes, the oldest one is hidden until there is room, and its eight beats begin again when it is seen.

- The command gets a button with its keys. The toast closes when the command has run in this window, by the button, its keys or a menu. When several toasts offer the command, its keys mean the newest one, or the one that has the keyboard.
- Anything can be in a toast, such as a lamp: `Toast.Show(list, new Lamp("The update is installed", LampState.Ok))`.
- [Long work](long-work.md) has a message of its own. Another toast that has to stay has `StaysOpen`. Set it back to `false` when the work has ended, and the toast has its eight beats again.
- F6 goes to this button, and F6 or Escape goes back. Escape also closes the toast.
- An error does not belong into a toast. It stays where it has happened, until the user has solved it.

## How they look

`Skin.GetFloatPlate`, `GetSplitButton`, `GetSplitButtonPart`, `GetMenuItem`, `GetMenuSeparator`, `GetMenuBar` and `GetMenuBarItem` give the renderers, see [Looks](looks.md). A renderer of an item places and draws `Label` and `Keys`, and shows `IsFocused` and `IsSubmenuOpen`. The one of a `MenuBarItem` draws a line below its `LetterArea`, which is `null` while no letter is shown. The large shadow is `Theme.FloatShadow`.

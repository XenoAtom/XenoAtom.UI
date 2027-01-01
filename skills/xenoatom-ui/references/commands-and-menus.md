# Commands, shortcuts, menus

A `Command` has the text, icon, keys, state and function of one action. Create it once, and use it in a button, a menu and a shortcut.

```csharp
var save = new Command("Save", SaveAsync)
{
    Icon = Icons.Save,
    Gesture = KeyGesture.Primary(Key.S),          // Ctrl+S, or ⌘S on a Mac
    Description = "Write all changes to the disk",
    CanExecute = () => isChanged.Value,           // runs again when a value it reads changes
};
window.Commands.Add(save);                        // without this line the keys do nothing
new HStack(new Button(save), Button.IconOnly(save)).Spacing(8);
```

- **The keys work only from `Commands`** of a visual, the window or `Application.Current.Commands`. The focused visual is asked first, then those around it, the window, the app. Buttons and menus only show the keys.
- **A function that returns a `Task`** turns the command off until it ends: no double start. `command.IsRunning`, `command.Cancel()`, and `context.CancellationToken` with `new Command("Export", context => ExportAsync(context.CancellationToken))`.
- **A check mark:** `CheckedWhen = () => hasDetails.Value`, in a command that turns this state on and off.
- Gestures: `KeyGesture.Primary(Key.S, KeyModifiers.Shift)`, `new KeyGesture(Key.F5)`, `KeyGesture.Primary(Key.K).Then(new KeyGesture(Key.S))`. One per command: for two keys make two commands. `new KeyCap(KeyGesture.Primary(Key.S))` shows keys in a page.
- The key "delete" of a Mac is `Key.Backspace`: give both `Key.Delete` and `Key.Backspace` a command.
- To quit: `new Command("Quit", window.RequestClose)`. `Application.Shutdown` closes without asking.

## Menus

```csharp
window.TitleBar = new TitleBar
{
    Content = new MenuBar(
        new MenuBarItem("File",
            new MenuItem(open),
            new MenuItem("Recent", new ForEach<string, string>(recent, static name => name,
                name => new MenuItem(name.Value, () => Open(name.Value)))),
            new MenuSeparator(),
            new MenuItem(save)),
        new MenuBarItem("View", new MenuItem(details))),
};
```

On macOS these menus go to the bar of the screen by themselves. Elsewhere the bar is where you put it.

```csharp
list.ContextMenu(() => selected.IsEmpty ? null : new Menu(new MenuItem(rename), new MenuItem(delete)));
more.Click(() => actions.Open(more));             // Menu actions, Button more
new SplitButton(install, new Menu(new MenuItem(download))) { MenuName = "More ways to install" };
```

`ContextMenu` opens with the right button, a long touch, Shift+F10 and a screen reader. A list has an own one for a row: `ItemMenu`, skill `xenoatom-ui-data`.

## Tool bar and palette

```csharp
new Plate(new ToolBar([undo, redo], [cut, copy]));          // groups. What does not fit goes into a menu
var palette = new CommandPalette().Add(bar).Add("Services", () => services.Select(static s => s.Restart));
window.Commands.Add(new Command("Find a command", () => palette.Open(window)) { Gesture = KeyGesture.Primary(Key.K) });
```

The tool bar shows icons, with the text as tooltip. Keep one palette for the window: it remembers the last ones. It also finds the commands that work at the focus.

More: <https://xenoatom.github.io/ui/docs/commands.md>, <https://xenoatom.github.io/ui/docs/menus.md>

Whole code, in the folder of this skill: `samples/CommandSample.cs`, `samples/CommandPaletteSample.cs`, `samples/MenuBarSample.cs`, `samples/ToolBarSample.cs`.

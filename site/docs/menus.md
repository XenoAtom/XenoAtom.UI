---
title: Menus and the command palette
---

# Menus and the command palette

A menu shows [commands](commands.md) with their icons, keys and check marks.

<!-- given:
Command open = new("Open", static () => { }), save = new("Save", static () => { }) { Icon = Icons.Save };
Command quit = new("Quit", static () => { }), details = new("Details", static () => { });
Command rename = new("Rename", static () => { }), delete = new("Delete", static () => { });
Command install = new("Install", static () => { }), download = new("Download only", static () => { });
BindableList<string> recent = ["notes.txt", "todo.txt"];
void Open(string file) { }
Visual list = new TextBlock("List");
Window window = null!;
MenuBar bar = null!;
sealed record Service(Command Restart);
BindableList<Service> services = [];
-->

```csharp
var bar = new MenuBar(
    new MenuBarItem("File",
        new MenuItem(open),
        new MenuItem(save),
        new MenuSeparator(),
        new MenuItem(quit)),
    new MenuBarItem("View",
        new MenuItem(details)))
    .HorizontalAlignment(HorizontalAlignment.Start);

window.TitleBar = new TitleBar { Content = bar };
```

![A title bar with File and View, and the open File menu](../img/shots/menus-dark.webp)

- **On macOS**, these menus appear in the menu bar at the top of the screen, as Mac users expect.
- **On Windows and Linux**, the bar is where you put it: in the title bar, or above the content. <kbd>Alt</kbd> or <kbd>F10</kbd> moves the focus there. The alignment puts it right after the title.

You do not write any code for the difference.

## A context menu

```csharp
list.ContextMenu(new Menu(
    new MenuItem(rename),
    new MenuItem(delete)));
```

It opens with the right mouse button, a long touch, <kbd>Shift</kbd>+<kbd>F10</kbd>, or from a screen reader. If the menu depends on what is selected, pass a function that creates it. Return `null` for no menu.

## A button with a menu

```csharp
var actions = new Menu(new MenuItem(rename), new MenuItem(delete));
var more = new Button("More");
more.Click(() => actions.Open(more));
```

If one action is the usual one, use a `SplitButton`. A click on it runs the action, and the arrow beside it opens the others:

```csharp
new SplitButton(install, new Menu(new MenuItem(download)))
{
    MenuName = "More ways to install",
}.Primary()
```

![A blue Install button with an arrow at its end](../img/shots/menus-split-button-dark.webp)

## Menus in menus, and items from a list

```csharp
var file = new Menu(
    new MenuItem(open),
    new MenuItem("Recent", new ForEach<string, string>(
        recent,
        static name => name,
        name => new MenuItem(name.Value, () => Open(name.Value)))));
```

The [`ForEach`](changing-content.md#one-visual-per-item) keeps the items in step with the list.

## The command palette

A palette finds every command by a part of its name. It takes a few lines and helps everyone who prefers the keyboard:

```csharp
var palette = new CommandPalette()
    .Add(bar)
    .Add("Services", () => services.Select(static service => service.Restart));

window.Commands.Add(new Command("Find a command", () => palette.Open(window))
{
    Gesture = KeyGesture.Primary(Key.K),
});
```

![A field with the letters sa, and the command Save below it](../img/shots/menus-palette-dark.webp)

- **It contains** the commands you add, and those that work where the focus is.
- **It only lists commands** that can run right now.
- **The last five** commands the user has run come first. Keep one palette for the window, because it remembers them.

## Next step

Some commands need an answer first. [Dialogs](dialogs.md) ask for it.

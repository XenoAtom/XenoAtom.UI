---
title: Navigation, tabs and bars
---

# Navigation, tabs and bars

These controls sit around the content and help the user find their way: a list of pages, tabs, a tool bar and a status bar.

<!-- given:
sealed record Page(string Title, IconData Icon, Func<Visual> Create);
Command undo = new("Undo", static () => { }) { Icon = Icons.Undo };
Command redo = new("Redo", static () => { }) { Icon = Icons.Redo };
Command cut = new("Cut", static () => { }) { Icon = Icons.Cut }, copy = new("Copy", static () => { }) { Icon = Icons.Copy };
sealed partial class Letter(string name) { public string Name => name; [Bindable] public partial bool IsChanged { get; set; } }
Letter letter = new("Dear Ada"), reply = new("Reply");
Task<bool> AskToSaveAsync(Letter letter) => Task.FromResult(true);
sealed record Folder(string Name, Folder? Parent);
Folder folder = new("2026", new Folder("Photos", new Folder("Home", null)));
Visual CreateEditor(Letter letter) => new TextArea { Name = letter.Name }.Stretch();
-->

```csharp
var isOffline = new State<bool>(false);
Page[] pages =
[
    new("Mail", Icons.Mail, () => new TextBlock("No new mail").Margin(16)),
    new("Calendar", Icons.Calendar, () => new TextBlock("Nothing planned").Margin(16)),
    new("Settings", Icons.Settings,
        () => new Switch("Work offline").IsOn(isOffline).Margin(16)),
];
var page = new State<Page>(pages[0]);

var view = new EdgeLayout()
    .Left(new NavigationList<Page>(page, pages)
    {
        Name = "Pages",
        Width = 180,
        ItemText = static page => page.Title,
        ItemIcon = static page => page.Icon,
    })
    .Center(new Plate(new ComputedVisual(() => page.Value.Create())));
```

![A list with Mail, Calendar and Settings, and the open page beside it](../img/shots/navigation-light.webp)

The list writes the chosen page into `page`, and the `ComputedVisual` shows it. Each visit creates the page again, so keep what must stay, such as `isOffline`, outside of the pages. The same pattern works with any control that chooses a value.

## Which one do I use?

| The user | Use |
| :--- | :--- |
| Switches between the pages of an app | `NavigationList` |
| Opens and closes documents | `TabView` |
| Arranges documents and tools themselves | [`DockView`](docking.md) |
| Goes up and down in folders | `Breadcrumb` |
| Opens parts of a long page | `Collapsible` |

## Tabs

```csharp
var tab = new Tab("Dear Ada", () => CreateEditor(letter)).IsChanged(() => letter.IsChanged);
tab.Closing += async e => e.IsCanceled = letter.IsChanged && !await AskToSaveAsync(letter);

var tabs = new TabView(tab, new Tab("Reply", () => CreateEditor(reply)));
```

![Two tabs, the first one with a dot because it has changes](../img/shots/navigation-tabs-light.webp)

- **The content** is created when the tab opens for the first time. Then it stays, with everything the user has done in it.
- **`IsChanged`** shows a dot on the tab.
- **`Closing`** can keep the tab open, even after an `await`. Do that also when saving fails, so that no text is lost. When the user closes the window, no tab is asked: handle [`Closing` of the window](windows.md#before-and-after-closing) too.

The user can reorder the tabs and switch with <kbd>Ctrl</kbd>+<kbd>Tab</kbd>. To put the tabs into the title bar, see [Title bar](title-bar.md).

## Tool bar

```csharp
new Plate(new ToolBar([undo, redo], [cut, copy]))
```

Each array is a group, with a line between the groups. The bar shows the icons of the commands, and the tooltip shows their text and keys. Commands that do not fit move into a menu at the end.

## Status bar

```csharp
var words = new State<int>(1280);

new StatusBar(new StatusItem("Saved") { Lamp = LampState.Ok })
    .End(new StatusItem("Words").Value(() => $"{words.Value}"));
```

Put the state at the start, and numbers at the end. With `ShowsKeys`, the bar also shows the most important shortcuts of the moment.

## Breadcrumb

```csharp
var current = new State<Folder?>(folder);
new Breadcrumb<Folder>(current, static f => f.Parent, static f => f.Name);
```

![Home, Photos, 2026](../img/shots/navigation-breadcrumb-light.webp)

The first function returns the parent, and the second the name. A click on a part writes it into `current`.

## Parts that open

```csharp
new Accordion(
    new Collapsible("Account", () => new TextBox { Name = "Name" }) { IsExpanded = true },
    new Collapsible("Privacy", () => new Switch("Share usage data")));
```

In an `Accordion`, opening one part closes the others. A `Collapsible` also works on its own.

## Next step

For an app like an IDE, let the user arrange everything with [docking](docking.md).

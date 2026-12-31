# Around the work

<!-- given:
Command undo = null!, redo = null!, cut = null!, copy = null!, paste = null!, find = null!, open = null!, showFailed = null!;
Window window = null!;
sealed record Page(string Title, IconData Icon, string Group, State<int> Waiting, bool IsUrgent);
Page overview = null!, services = null!, updates = null!;
sealed record Folder(string Name, string Path, Folder? Parent, IconData Icon);
State<Folder?> current = new(null);
sealed class Disk { public Task<bool> GoToAsync(string path) => Task.FromResult(false); }
Disk disk = new();
sealed class SourceFile { public bool IsChanged => false; }
sealed class Editor(SourceFile file) : Component { protected override Visual Build() => new TextBlock($"{file}"); }
SourceFile file = null!, theme = null!;
Task<bool> AskToSaveAsync(SourceFile file) => Task.FromResult(true);
sealed record Service(int Attempts);
sealed class RestartOptions(Service service) : Component { protected override Visual Build() => new TextBlock($"{service.Attempts}"); }
Service service = null!;
Visual CreateEnvironment() => new TextBlock("PATH");
State<int> failed = new(0), memory = new(0);
-->

The controls at the edges of a window show what a person can do and what goes on. Most of them show [commands](input.md#commands), so a text, an icon, a key and "can it run now" are written once. A bar with menus is on the page about [menus](popups.md#a-bar-with-menus).

## ToolBar

```csharp
new Plate(new ToolBar([undo, redo], [cut, copy, paste], [find])) { Padding = new InsetsF64(5) }
```

Each array is a group, and a line stands between two groups. A command with an icon shows only the icon. Its text and its keys are in the tooltip, and a screen reader says the text. `Add(command, showsText: true)` shows both. A bar has no face of its own, so put it into a `Plate` or a [`TitleBar`](window-systems.md).

- **What has no room** goes into a menu at the end, and `HasMore` says so. The commands with `CommandImportance.Low` go first, those with `High` last, and among the same ones the last goes first.
- **Other visuals** come in with `Add(visual)`, such as a `SearchBox`. A menu cannot show them, so they stay longer than all commands. `BeginGroup()` draws a line before the next one.
- **A press leaves the keyboard** where it is. So who writes in a field goes on writing after a press on "Bold".
- **The keys:** Tab goes to the bar and leaves it. The arrows, Home and End go through it. A button that loses its room while it has the keyboard gives it to the menu at the end.

## NavigationList

```csharp
var place = new State<Page>(overview);
var list = new NavigationList<Page>(place, overview, services, updates)
{
    Name = "Places",
    ItemText = static page => page.Title,
    ItemIcon = static page => page.Icon,
    ItemGroup = static page => page.Group,
    ItemNumber = static page => page.Waiting.Value,
    UrgentWhen = static page => page.IsUrgent,
}.ShowsNames(() => window.Size.Width > 700);
```

It has the places of an app, and one of them is open. `Value` is this place, and `Chosen` tells when a person goes to another one. It is a [list](lists.md), so it has its filter, its groups and its search by letters too.

- **In a narrow window** `ShowsNames = false` makes it a strip of icons. A name comes as a tooltip, a place without an icon shows its first letter, a group is a line, and an urgent number is a dot. The app decides when, and how wide the list is.
- **The number** at the end of a row changes when what the function reads changes. `UrgentWhen` gives it the color of a signal. A screen reader says the number after the name.
- **Places in places:** `ItemLevel` says how deep one is, and its row begins later.
- **The groups** come in the order of their first places. `GroupOrder` chooses another one.
- **The keys:** the arrows, Home, End and letters open a place at once. The keyboard stays in the list.
- **A place that is not in the list**, or that the filter hides, stays open, and no row is chosen.

`ListView` is for things that somebody selects and works with, and `TabView` for documents that somebody closes. When the user should put them beside each other, or tools around them, use a [`DockView`](docking.md).

## Breadcrumb

```csharp
new Breadcrumb<Folder>(current, static f => f.Parent, static f => f.Name)
{
    ItemIcon = static f => f.Icon,
    PathText = static f => f.Path,
    GoToPath = async path => await disk.GoToAsync(path) ? null : "There is no such folder.",
}
```

It shows where somebody is, with all places around. `Value` is this place, and a function gets the one around it. A press on a part writes the value and raises `Chosen`. So a [tree](trees.md) and a breadcrumb can share one `State`.

- **Without room** the parts after the first one go into a menu, those next to it first. The last one stays the longest, and is cut off at the end.
- **A path:** with `GoToPath`, F2 or a press beside the parts makes a field of them. Enter calls the function. It goes there itself, and returns what is wrong, or `null`. Escape and a press outside show the parts again. The breadcrumb is as wide as its parts: with `HorizontalAlignment.Stretch` there is something beside them.
- **The keys:** it is one stop for Tab. The arrows, Home and End go through the parts, and Enter goes to a place.
- **`DropOnItems`** lets the user drop something on a part, see [drag and drop](drag-and-drop.md).

## TabView

```csharp
var tab = new Tab("Program.cs", () => new Editor(file)) { Icon = Icons.Code }.IsChanged(() => file.IsChanged);
tab.Closing += async e => e.IsCanceled = file.IsChanged && !await AskToSaveAsync(file);
var view = new TabView(tab, new Tab("Theme.cs", () => new Editor(theme)));
```

One document is open, and the others are only names. `SelectedTab` is the open one, and `SelectionChanged` tells when somebody opens another one.

- **The content** of a tab is made when it opens for the first time. Then it stays in memory with all that the user has done in it, and nothing in it runs or draws while it is hidden. `KeepsContent = false` makes it again each time. When a tab opens, the keyboard goes to the control that had it last.
- **Closing:** the cross, the middle button, Delete on the tab and Ctrl+W ask `Closing`, which can say no, also after an `await`. `Closed` comes after it. `Remove(tab)` closes without a question. `CanCloseTabs` and `Tab.CanClose` turn it off.
- **Something is not saved:** `IsChanged` puts a dot in the place of the cross. The cross is back while the pointer is on the tab.
- **Another order:** the user drags a tab with the pointer, and Escape brings it back. On a tab, Alt with an arrow moves it. `CanMoveTabs` turns it off, and `Tabs` has the order.
- **One more:** `NewTabCommand` has a button behind the last tab.
- **Color:** `Tint` gives the open tab the color of what it shows, and `Mark` puts a visual of its own in the place of the icon. The ground is `Theme.GetTint(color)`, on which each ink of the theme can be read. Give the same one to what is below the tab.
- **Tabs in a tab:** `HasKeys = false` on the inner view leaves Ctrl+Tab, Ctrl+PageDown and Ctrl+W to the outer one.
- **In the title bar:** with `HasContentApart` the view has only the tabs, and the app puts `ContentPart` into the window. The keys then work in the whole window.

  ```csharp
  var tabs = new TabView { HasContentApart = true, NewTabCommand = open };
  window.TitleBar = new TitleBar { Content = tabs };
  window.Content = tabs.ContentPart;
  ```

  Several of them can be beside each other. The keys are then for the one with the keyboard, and from elsewhere for the one that had it last.

- **No room:** the open tab stays the longest. A button at the end says how many are hidden, and opens a list of all tabs.
- **The keys:** Ctrl+Tab and Ctrl+Page Down open the next tab from everywhere in the view, with Shift and Ctrl+Page Up the one before. On the tabs the arrows, Home and End open one, and Enter goes into its content.

## Collapsible and Accordion

```csharp
new Plate(new Accordion(
    new Collapsible("Restart", () => new RestartOptions(service)) { IsExpanded = true }.Summary(() => $"at most {service.Attempts} times"),
    new Collapsible("Environment", CreateEnvironment) { Summary = "empty" }))
```

A `Collapsible` has a title that opens and closes what is below it. `Summary` says at the end of the title what is in it, so somebody need not open it to know.

- **The content** is made when it opens for the first time. While it is closed it stays in memory with all that the user has done in it, but it is not in the tree: nothing in it runs, and a search by name does not find it. When the keyboard was in it, the title gets it.
- **`Toggled`** tells when somebody has opened or closed it. When `IsExpanded` follows a function, a press does not change it, and the app does it there.
- **An `Accordion`** has several below each other, with a line between them. When somebody opens one, the others close. What the app opens itself closes nothing. With `AllowsSeveral` they are independent.
- **The keys:** Enter and Space open and close. In an accordion the arrows, Home and End go from title to title, and Tab also goes into the content.

For a part of a page that is always open, use a [`Group`](display.md#plate-and-group).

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

- **`ShowsKeys`** adds what the keys do now: the commands with `CommandImportance.High` and a gesture that can run at the place with the keyboard. A command whose keys mean something else there is not shown. They change when somebody goes to another part of the window.
- **What has no room** goes: first the keys, then the items at the end, then those at the start. Of each part the last one goes first.
- **The color of a light is never alone.** The text of the item has to say the state too.
- Values change without an announcement, because a reader would never be silent. Use `Window.Announce` for what a person must hear.

## KeyCap

```csharp
new KeyCap(KeyGesture.Primary(Key.K).Then(new KeyGesture(Key.S)))
```

It shows <kbd>Ctrl</kbd> <kbd>K</kbd> then <kbd>S</kbd> on Windows and Linux, and <kbd>⌘</kbd> <kbd>K</kbd> then <kbd>S</kbd> on a Mac. The names of the keys and the word between them come from [`UIStrings`](languages.md). A screen reader says all of it as one text.

## How they look

`Skin.GetToolBar`, `GetNavigationRow`, `GetCollapsible`, `GetCollapsibleHeader`, `GetTabView`, `GetTab`, `GetStatusBar`, `GetStatusItem` and `GetKeyCap` give the renderers, see [Looks](looks.md). The buttons of a tool bar are quiet buttons, so `GetButton` draws them.

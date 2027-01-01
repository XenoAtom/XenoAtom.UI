# Pages, tabs and bars

| The user | Use |
| :--- | :--- |
| Switches between the pages of the app | `NavigationList<T>` |
| Opens and closes documents | `TabView` |
| Arranges documents and tools | `DockView`, skill `xenoatom-ui-windows` |
| Goes up and down in folders | `Breadcrumb<T>` |
| Opens parts of a long page | `Collapsible`, in an `Accordion` only one at a time |

## Pages

```csharp
public sealed record Page(string Title, IconData Icon, Func<Visual> Create);
```

```csharp
Page[] pages =
[
    new("Mail", Icons.Mail, () => new TextBlock("No new mail").Margin(16)),
    new("Settings", Icons.Settings, () => new Switch("Work offline").IsOn(isOffline).Margin(16)),
];
var page = new State<Page>(pages[0]);
new EdgeLayout()
    .Left(new NavigationList<Page>(page, pages)
    {
        Name = "Pages",
        Width = 180,
        ItemText = static page => page.Title,
        ItemIcon = static page => page.Icon,
    })
    .Center(new Plate(new ComputedVisual(() => page.Value.Create())));
```

- Each visit creates the page again. Keep what must stay, such as `isOffline`, outside of it.
- `ItemNumber` shows a count at a page, `ItemLevel` indents it, `.GroupBy(…)` puts titles between groups. `ShowsNames = false` leaves only the icons.

## Tabs

```csharp
var tab = new Tab("Dear Ada", () => CreateEditor(letter)).IsChanged(() => letter.IsChanged);
tab.Closing += async e => e.IsCanceled = letter.IsChanged && !await AskToSaveAsync(letter);
var tabs = new TabView(tab, new Tab("Reply", () => CreateEditor(reply))) { NewTabCommand = add };
```

- The content is created when the tab is first opened, and stays.
- `tabs.Add(tab)`, `tabs.SelectedTab = tab`, `tab.RequestClose()` asks, `tabs.Remove(tab)` does not.
- `Closing` of a tab is not raised when the window closes: handle `Closing` of the window too.
- Fixed tabs: `{ CanCloseTabs = false, CanMoveTabs = false }`. Tabs in the title bar: skill `xenoatom-ui-windows`.

## Status bar, breadcrumb, parts that open

```csharp
new StatusBar(new StatusItem("Saved") { Lamp = LampState.Ok })
    .End(new StatusItem("Words").Value(() => $"{words.Value}"));
```

```csharp
new Breadcrumb<Folder>(current, static f => f.Parent, static f => f.Name);      // State<Folder?>
```

```csharp
new Accordion(
    new Collapsible("Account", () => new TextBox { Name = "Name" }) { IsExpanded = true },
    new Collapsible("Privacy", () => new Switch("Share usage data")));
```

State at the start of a status bar, numbers at its end. `ShowsKeys = true` adds the shortcuts of the moment.

More: <https://xenoatom.github.io/ui/docs/navigation.md>

Whole code, in the folder of this skill: `samples/NavigationSample.cs`, `samples/TabViewSample.cs`, `samples/BreadcrumbSample.cs`, `samples/CollapsibleSample.cs`, `samples/StatusBarSample.cs`.

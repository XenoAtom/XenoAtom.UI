// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Looks;
using Gallery.Samples;
using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Input;

namespace Gallery.Pages;

/// <summary>What gives other things their place.</summary>
internal static class PlacePages
{
    private const string Group = "Place";

    public static GalleryPage[] All { get; } =
    [
        new("Plate", Group, Icons.Panel, "A pane of the window. Plates sit side by side with a thin seam between them, and never on top of each other.")
        {
            Stage = static () =>
            {
                var plate = new Plate(new TextBlock("Services")) { Padding = new InsetsF64(24, 16) };
                return new Stage(plate, Knob.Switch("IsQuiet", plate.Bind.IsQuiet));
            },
            Sample = ("PlateSample.cs", PlateSample.Create),
            Doc = "site/docs/panels.md",
        },
        new("Group", Group, Icons.List, "Controls that belong together, under a title.")
        {
            Stage = static () =>
            {
                var group = new Group("Sound", new CheckBox("Play a sound for a message"));
                return new Stage(group, Knob.Choice("Title", group.Bind.Title, (Knob.NotSet, null), ("Sound", "Sound"), ("Messages", "Messages")));
            },
            Sample = ("GroupSample.cs", GroupSample.Create),
            Doc = "site/docs/panels.md",
        },
        new("Collapsible", Group, Icons.ChevronDown, "A title that shows or hides what is below it. In an accordion one part is open, and the others sum up their content in a few words.")
        {
            Stage = static () =>
            {
                var collapsible = new Collapsible("Restart", new CheckBox("Restart when it fails")) { Summary = "at most 3 times", IsExpanded = true };
                return new Stage(
                    collapsible,
                    Knob.Switch("IsExpanded", collapsible.Bind.IsExpanded),
                    Knob.Choice("Summary", collapsible.Bind.Summary, (Knob.NotSet, null), ("at most 3 times", "at most 3 times")),
                    Knob.Switch("IsEnabled", collapsible.Bind.IsEnabled)) { FillsWidth = true };
            },
            Examples =
            [
                new("Several open", "With AllowsSeveral, none closes when another one opens.", static () => new Plate(new Accordion(
                    new Collapsible("Sound", new CheckBox("Play a sound for a message")) { IsExpanded = true },
                    new Collapsible("Messages", new CheckBox("Show the sender")) { IsExpanded = true, Summary = "2 kinds" }) { AllowsSeveral = true }) { Padding = new InsetsF64(12, 0) }),
            ],
            Sample = ("CollapsibleSample.cs", CollapsibleSample.Create),
            Keys = [("Enter, Space", "Opens or closes it"), ("Up, Down", "Goes to another title of the accordion"), ("Home, End", "Goes to the first or the last one")],
            Doc = "site/docs/navigation.md",
        },
        new("Rule", Group, Icons.Minus, "A thin line between two groups.")
        {
            Stage = static () => new Stage(new Rule { Width = 200 }),
            Examples = [new("IsVertical", "Between visuals that stand side by side.", static () => new HStack("Left", new Rule { IsVertical = true }, "Right") { Spacing = 8 })],
            Sample = ("RuleSample.cs", RuleSample.Create),
            Doc = "site/docs/panels.md",
        },
        new("Stacks", Group, Icons.List, "Arrange things in a row, in a column, in wrapping lines, on top of each other, or along the edges.")
        {
            Stage = static () =>
            {
                var stack = new HStack(Box(1), Box(2), Box(3)) { Spacing = 8 };
                return new Stage(stack, Knob.Number("Spacing", stack.Bind.Spacing, 0, 80));
            },
            Examples =
            [
                new("VStack", null, static () => new VStack(Box(1), Box(2), Box(3)).Spacing(4)),
                new("WrapStack", "It begins a new line when the room ends. Make the window narrow.", static () =>
                {
                    var stack = new WrapStack { Spacing = 4, LineSpacing = 4 };
                    for (var i = 1; i <= 24; i++)
                    {
                        stack.Add(Box(i));
                    }

                    return stack;
                }),
                new("ZStack", null, static () => new ZStack(
                    new Plate(new TextBlock("Below")) { Padding = new InsetsF64(24, 20, 90, 20), IsQuiet = true },
                    new TextBlock("On top") { HorizontalAlignment = HorizontalAlignment.End, VerticalAlignment = VerticalAlignment.Top, Margin = new InsetsF64(8) }.Color(ThemeColor.AccentInk))),
            ],
            Sample = ("StackSample.cs", StackSample.Create),
            Doc = "site/docs/layout.md",
        },
        new("Grid", Group, Icons.Table, "Rows and columns that line up, such as in a form.")
        {
            Examples =
            [
                new("Fixed, shared, shared twice", null, static () => new Grid { ColumnSpacing = 4, RowSpacing = 4, HorizontalAlignment = HorizontalAlignment.Stretch }
                    .Columns(Track.Fixed(80), Track.Share(1), Track.Share(2))
                    .Cell(0, 0, Wide("80")).Cell(0, 1, Wide("1")).Cell(0, 2, Wide("2"))
                    .Cell(1, 0, 1, 2, Wide("Over two")).Cell(1, 2, Wide("2"))),
            ],
            Sample = ("GridSample.cs", GridSample.Create),
            Doc = "site/docs/panels.md",
        },
        new("Splitter", Group, Icons.Split, "Two parts with a seam between them. Move it with the pointer, a finger or the arrow keys.")
        {
            Stage = static () =>
            {
                var splitter = new Splitter(new Plate("Files") { MinWidth = 60, MinHeight = 40 }, new Plate("Text") { MinWidth = 60, MinHeight = 40 }) { Width = 280, Height = 160 };
                return new Stage(splitter, Knob.Number("Share", splitter.Bind.Share, 0, 1), Knob.Switch("IsVertical", splitter.Bind.IsVertical), Knob.Switch("IsEnabled", splitter.Bind.IsEnabled));
            },
            Sample = ("SplitterSample.cs", SplitterSample.Create),
            Keys = [("Left, Right", "Move the seam"), ("Up, Down", "Move it between parts one below the other"), ("Home, End", "As far as the parts allow")],
            Doc = "site/docs/panels.md",
        },
        new("Dock view", Group, Icons.Columns, "Documents in the middle and tools around them. Drag each one by its tab, and see where it will land before you let go.")
        {
            Stage = static () =>
            {
                var dock = DockViewSample.CreateView();
                return new Stage(
                    dock,
                    Knob.Choice("Strips", dock.Bind.Strips),
                    Knob.Switch("IsLocked", dock.Bind.IsLocked),
                    Knob.Switch("CanHaveWindows", dock.Bind.CanHaveWindows),
                    Knob.Value("ActivePane", () => dock.ActivePane?.Title ?? "None"),
                    Knob.Value("ActiveDocument", () => dock.ActiveDocument?.Title ?? "None")) { FillsWidth = true };
            },
            Examples =
            [
                new("Strips of icons", "A folded tool leaves its icon at the edge. One click shows it above the others, and it goes when it is done.", static () => CreateFolded(DockStripMode.Folded)),
                new("Always there", "Each tool has an icon. It folds and opens the group, and says how far a tool is, or that it wants somebody.", static () => CreateFolded(DockStripMode.Always)),
                new("Windows inside", "Without windows of the system, a pane that is dropped in the middle floats above the others.", CreateFloating),
            ],
            Sample = ("DockViewSample.cs", DockViewSample.Create),
            Keys =
            [
                ("Ctrl+Tab", "Goes to the pane that was used before, and with each more to an older one"), ("F6", "Goes to the next group"), ("Shift+Esc", "Folds the tool that has the keyboard"),
                ("Ctrl+W", "Closes the pane"), ("Esc", "Ends a drag, and all is as before"),
            ],
            Doc = "site/docs/docking.md",
        },
        new("Title bar", Group, Icons.Panel, "A window title that belongs to the app. The system still moves the window with it, and the app has room for its own controls.")
        {
            Stage = static () =>
            {
                var bar = new TitleBar { Title = "Letters", Subtitle = "Inbox", Icon = new Icon(Icons.Message), Content = new Button(new Icon(Icons.Edit)) { Name = "Write" }.Kind(ButtonKind.Quiet), Width = 280 };
                return new Stage(bar, Knob.Number("Width", bar.Bind.Width, 120, 360));
            },
            Sample = ("TitleBarSample.cs", TitleBarSample.Create),
            Doc = "site/docs/title-bar.md",
        },
        new("Windows", Group, Icons.Layers, "A note, a tool or a question: each is a Window. The app shows it on the screen or in an area of another window, and it can move between them while it is open.")
        {
            Body = static _ => WindowsPage.Create(),
            IsWide = true,
            Sample = ("WindowsSample.cs", WindowsSample.Create),
            Keys = [("Ctrl+F6", "Goes to the next window on the desk"), ("Ctrl+F4", "Closes it"), ("Alt+-", "Opens the menu of its title"), ("Esc", "Ends a move, and the window goes back")],
            Doc = "site/docs/windows.md",
        },
        new("Window area", Group, Icons.Panel, "A place with windows inside. People can move, resize, minimize and restore them, and they always stay inside.")
        {
            Stage = static () =>
            {
                var area = new WindowArea { Width = 320, Height = 240 };
                var sheet = new Window("Sheet") { Width = 210, Height = 130, Content = new TextBlock("One of two").Margin(12) };
                area.Show(sheet);
                area.SetPlace(sheet, RectF64.FromSize(12, 12, 210, 130));
                var tool = new Window("Tool") { IsTool = true, Width = 150, Height = 96, Content = new TextBlock("In front").Margin(10) };
                area.Show(tool);
                area.SetPlace(tool, RectF64.FromSize(150, 110, 150, 96));
                return new Stage(area, Knob.Number("Width", area.Bind.Width, 200, 360), Knob.Number("Height", area.Bind.Height, 160, 320), Knob.Switch("CanResize", sheet.Bind.CanResize), Knob.Value("ActiveWindow", () => area.ActiveWindow?.Title ?? Knob.NotSet));
            },
            Sample = ("WindowAreaSample.cs", WindowAreaSample.Create),
            Keys = [("Ctrl+F6", "Goes to the next window, with Shift to the one before"), ("Ctrl+F4", "Closes the window"), ("Alt+-, Ctrl+- on a Mac", "Opens the menu of its title, which can also move and resize it")],
            Doc = "site/docs/more-windows.md",
        },
        new("Menu bar", Group, Icons.Menu, "The menus of an app, side by side. On macOS they are in the menu bar of the system.")
        {
            Stage = static () =>
            {
                var bar = new MenuBar(
                    new MenuBarItem("File", new MenuItem("New", static () => { }), new MenuItem("Open…", static () => { }), new MenuSeparator(), new MenuItem("Quit", static () => { })),
                    new MenuBarItem("Edit", new MenuItem("Undo", static () => { }), new MenuItem("Redo", static () => { })),
                    new MenuBarItem("View", new MenuItem("Zoom", new MenuItem("Larger", static () => { }), new MenuItem("Smaller", static () => { }))),
                    new MenuBarItem("Help", new MenuItem("About", static () => { }))) { UsesSystemMenu = false };
                var place = new HStack(bar) { Width = 280 };
                return new Stage(place, Knob.Number("Width", place.Bind.Width, 60, 360), Knob.Switch("IsEnabled", bar.Bind.IsEnabled));
            },
            Sample = ("MenuBarSample.cs", MenuBarSample.Create),
            Keys = [("F10, Alt", "Goes to the bar and back"), ("Alt + letter", "Opens a menu"), ("Left, Right", "Goes to the menu beside it"), ("Down, Enter", "Opens the menu"), ("Esc", "Closes the menu, then goes back")],
            Doc = "site/docs/menus.md",
        },
        new("Tool bar", Group, Icons.Tool, "The commands of a view, side by side. What does not fit goes into a menu at the end, the least important first.")
        {
            Stage = static () =>
            {
                var tools = new ToolBar(
                    [new Command("Undo", static () => { }) { Icon = Icons.Undo }, new Command("Redo", static () => { }) { Icon = Icons.Redo, Importance = CommandImportance.Low }],
                    [new Command("Cut", static () => { }) { Icon = Icons.Cut }, new Command("Copy", static () => { }) { Icon = Icons.Copy }, new Command("Paste", static () => { }) { Icon = Icons.Paste, Importance = CommandImportance.High }]);
                tools.BeginGroup();
                tools.Add(new Command("Find", static () => { }) { Icon = Icons.Search }, showsText: true);
                var place = new Plate(tools) { Padding = new InsetsF64(5), Width = 280 };
                return new Stage(place, Knob.Number("Width", place.Bind.Width, 60, 360), Knob.Switch("IsEnabled", tools.Bind.IsEnabled), Knob.Value("HasMore", () => tools.HasMore));
            },
            Sample = ("ToolBarSample.cs", ToolBarSample.Create),
            Keys = [("Tab", "Goes to the bar and leaves it"), ("Left, Right", "Goes to the button beside it"), ("Home, End", "The first and the last one")],
            Doc = "site/docs/navigation.md",
        },
        new("Navigation list", Group, Icons.Sidebar, "The places in an app, one of them open. Where there is little room, it can show only the icons.")
        {
            Stage = static () =>
            {
                var list = new NavigationList<string>("Overview", "Overview", "Processes", "Disks", "Volumes", "Updates")
                {
                    Name = "Places",
                    ItemIcon = static place => place switch { "Overview" => Icons.Home, "Processes" => Icons.Chip, "Disks" => Icons.Storage, "Updates" => Icons.Update, _ => null },
                    ItemGroup = static place => place switch { "Disks" or "Volumes" => "Storage", "Updates" => "App", _ => "Computer" },
                    ItemNumber = static place => place switch { "Processes" => 412, "Updates" => 3, _ => null },
                    ItemLevel = static place => place == "Volumes" ? 1 : 0,
                    UrgentWhen = static place => place == "Updates",
                };
                list.Width(() => list.ShowsNames ? 200 : 44);
                return new Stage(list, Knob.Switch("ShowsNames", list.Bind.ShowsNames), Knob.Switch("IsEnabled", list.Bind.IsEnabled), Knob.Value("Value", () => list.Value));
            },
            Sample = ("NavigationSample.cs", NavigationSample.Create),
            Keys = [("Up, Down", "Opens the place above or below"), ("Home, End", "The first and the last one"), ("Letters", "Opens the place that begins with them")],
            Doc = "site/docs/navigation.md",
        },
        new("Breadcrumb", Group, Icons.ChevronRight, "Shows the way to where you are. Click a part to go there. In a narrow window the middle moves into a menu.")
        {
            Stage = static () =>
            {
                string[] folders = ["Disk", "Projects", "Melody", "drivers", "midi"];
                var breadcrumb = new Breadcrumb<string>("midi", folder => Array.IndexOf(folders, folder) is > 0 and var index ? folders[index - 1] : null, static folder => folder)
                {
                    Name = "Folder",
                    Width = 280,
                    ItemIcon = static folder => folder == "Disk" ? Icons.Storage : null,
                };
                return new Stage(
                    breadcrumb,
                    Knob.Number("Width", breadcrumb.Bind.Width, 100, 360),
                    Knob.Choice("Value", breadcrumb.Bind.Value, [.. folders.Select(static folder => (folder, (string?)folder))]),
                    Knob.Value("HasMore", () => breadcrumb.HasMore),
                    Knob.Switch("IsEnabled", breadcrumb.Bind.IsEnabled));
            },
            Sample = ("BreadcrumbSample.cs", BreadcrumbSample.Create),
            Keys = [("Tab", "Goes to the parts and leaves them"), ("Left, Right", "Goes to the part beside it"), ("Enter", "Goes to this place"), ("F2", "Writes a path, when the app takes one"), ("Esc", "Shows the parts again")],
            Doc = "site/docs/navigation.md",
        },
        new("Tab view", Group, Icons.Code, "Documents side by side, one of them open. Tabs that do not fit are in the list at the end.")
        {
            Stage = static () =>
            {
                var theme = new Tab("Theme.cs", new TextBox { Name = "Theme", Text = "The colors" }) { Icon = Icons.Code, IsChanged = true };
                var view = new TabView(
                    new Tab("Program.cs", new TextBox { Name = "Program", Text = "The start" }) { Icon = Icons.Code },
                    theme,
                    new Tab("Window.cs", new TextBox { Name = "Window", Text = "The frame" }) { Icon = Icons.Code }) { Height = 100 };
                return new Stage(
                    view,
                    Knob.Switch("CanCloseTabs", view.Bind.CanCloseTabs),
                    Knob.Switch("CanMoveTabs", view.Bind.CanMoveTabs),
                    Knob.Switch("Theme.cs: IsChanged", theme.Bind.IsChanged),
                    Knob.Switch("IsEnabled", view.Bind.IsEnabled)) { FillsWidth = true };
            },
            Sample = ("TabViewSample.cs", TabViewSample.Create),
            Keys = [("Ctrl + Tab", "The next tab, with Shift the one before"), ("Ctrl + W", "Closes the open tab"), ("Left, Right", "Opens the tab beside it"), ("Delete", "Closes the tab")],
            Doc = "site/docs/navigation.md",
        },
        new("Status bar", Group, Icons.Info, "The bottom line of a window: what is going on, what was measured, and what the keys do right now.")
        {
            Stage = static () =>
            {
                var state = new StatusItem("45 running") { Lamp = LampState.Ok };
                var value = new StatusItem("MEM") { Value = "412", Unit = "MiB" };
                var bar = new StatusBar(state, new StatusItem(new Command("1 failed", static () => { })) { Lamp = LampState.Fault }) { Width = 290 }.End(value);
                return new Stage(bar, Knob.Number("Width", bar.Bind.Width, 40, 420), Knob.Choice("Lamp", state.Bind.Lamp, (Knob.NotSet, null), ("Ok", LampState.Ok), ("Busy", LampState.Busy), ("Fault", LampState.Fault)));
            },
            Sample = ("StatusBarSample.cs", StatusBarSample.Create),
            Keys = [("Tab", "Goes to the first item with a command"), ("Left, Right", "Goes to the one beside it"), ("Enter, Space", "Runs the command")],
            Doc = "site/docs/navigation.md",
        },
        new("Scroll area", Group, Icons.Swap, "Shows part of something larger. It follows the wheel, a finger and the keys, and the bar shows where you are.")
        {
            Examples =
            [
                new("In both directions", null, static () => new ScrollViewer(new Grid { ColumnSpacing = 4, RowSpacing = 4 }.Fill(12, 14)) { Width = 320, Height = 150, Directions = ScrollDirections.Both }),
            ],
            Sample = ("ScrollSample.cs", ScrollSample.Create),
            Keys = [("Up, Down", "One line"), ("Page Up, Page Down", "One page"), ("Home, End", "The start and the end"), ("Shift + wheel", "To the side")],
            Doc = "site/docs/scrolling.md",
        },
    ];

    private static Visual Box(int number) => new Plate(new TextBlock($"{number}")) { Padding = new InsetsF64(14, 8), IsQuiet = true };

    private static Visual Wide(string text) => new Plate(new TextBlock(text)) { Padding = new InsetsF64(12, 8), IsQuiet = true, HorizontalAlignment = HorizontalAlignment.Stretch };

    private static Grid Fill(this Grid grid, int rows, int columns)
    {
        for (var i = 0; i < rows * columns; i++)
        {
            grid.Cell(i / columns, i % columns, new TextBlock($"{(char)('A' + (i % columns))}{(i / columns) + 1}") { Margin = new InsetsF64(8, 4) });
        }

        return grid;
    }

    private static DockView CreateFolded(DockStripMode strips) => new(CreateSongPane)
    {
        Name = "Song", Height = 220, Strips = strips,
        Layout = new DockLayout(new DockGroup("Song 7")).WithTools(DockSide.Left, new DockGroup("takes", "mixer"), 134).WithTools(DockSide.Right, new DockGroup("render", "messages"), 134)
            .Fold(DockSide.Left, strips == DockStripMode.Folded).Fold(DockSide.Right, true),
    };

    private static DockView CreateFloating() => new(CreateSongPane)
    {
        Name = "Floating", Height = 260, CanHaveWindows = false,
        Layout = new DockLayout(new DockGroup("Song 7", "Song 8")).WithTools(DockSide.Left, new DockGroup("takes"), 134).Show("mixer", DockPlace.Floating(RectF64.FromSize(130, 90, 200, 120))),
    };

    private static DockPane CreateSongPane(DockKey key) => key.Name switch
    {
        "mixer" => new DockPane("Mixer", static () => new Plate("8 channels")) { Icon = Icons.Faders, Tint = ThemeColor.Ok },
        "takes" => new DockPane("Takes", static () => new Plate("12 takes")) { Icon = Icons.Folder, Tint = ThemeColor.Signal, Badge = "12" },
        "render" => new DockPane("Render", static () => new Plate("Bar 38 of 64")) { Icon = Icons.Clock, Progress = .6 },
        "messages" => new DockPane("Messages", static () => new Plate("The disk is nearly full")) { Icon = Icons.Message, WantsAttention = true },
        _ => new DockPane(key.Name, static () => new Plate("Verse, chorus, bridge")) { IsDocument = true, Icon = Icons.File },
    };
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>A window with everything that the framework has, used at random. The variable <c>XAUI_RANDOM</c> makes the run longer, and <c>XAUI_SEEDS</c> replays some seeds.</summary>
[TestClass]
public sealed class ExploreControlsTests
{
    private const int ActionsPerLife = 200;

    public static IEnumerable<object[]> Seeds
    {
        get
        {
            var (actions, first) = RandomTests.Settings;
            return (Environment.GetEnvironmentVariable("XAUI_SEEDS") is { } seeds ? seeds.Split(',').Select(static seed => int.Parse(seed, System.Globalization.CultureInfo.InvariantCulture)) : Enumerable.Range(first * 10_000, Math.Max(1, actions / ActionsPerLife))).Select(static seed => new object[] { seed });
        }
    }

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void EveryControl_IsRightAfterEachAction(int seed)
        => TestApplication.Explore(() => CreateWindow(isAnimated: seed / 2 % 2 == 1), seed, ActionsPerLife, new TestOptions { Features = new TestOptions().Features & ~(seed % 2 == 0 ? PlatformFeatures.None : PlatformFeatures.Popups) });

    /// <summary>Another number is another question: other items, those from before in the other direction, none, or some that cannot be loaded.</summary>
    private static PageLoader<int> LoadNumbers(int question) => (request, _) =>
    {
        var total = question == 2 ? 0 : 300 - (question * 20);
        return question == 3 && request.Start % 12 == 0
            ? Task.FromException<Page<int>>(new IOException("Not there"))
            : Task.FromResult(new Page<int>([.. Enumerable.Range(request.Start, Math.Clamp(total - request.Start, 0, request.Count)).Select(i => question == 1 ? total - i : i + question)], total));
    };

    internal static Window CreateWindow(bool isAnimated)
    {
        var count = new State<int>(0);
        var port = new State<int>(5432);
        var isOpen = new State<bool>(false);
        var rows = new BindableList<int>(Enumerable.Range(0, 12));
        var next = 12;
        var load = new LiveHistory(TimeSpan.FromMilliseconds(100), 40);
        var (points, otherPoints) = (new ChartData(50), new ChartData([new(0, 3), new(20, 6), new(45, 2)]));
        load.Fill([3, 1, 4, 1, 5]);
        var log = new TextBlock();
        var pages = new PagedItems<int>(() => LoadNumbers(count.Value % 5)) { PageSize = 4, KeptPages = 3 };
        var lines = new LogDocument();
        LogViewTests.AddLines(lines, 30);
        var code = new TextDocument("first line\n\tsecond, which is longer\r\n\nif (a) { b(); }\n日本 👩‍💻 end");
        var isOn = new State<bool>(false);
        var level = new State<double>(.2);
        var owner = new Button("Popup").Tooltip("Opens something");
        var popup = new Popup(new VStack(new TextBlock("Name"), new TextBox { Name = "Name" }, new Button("Add").Click(() => count.Value++)));
        owner.Click(() => popup.Open(owner));
        Node[] nodes = [new("One", count) { Area = RectF64.FromSize(10, 10, 60, 30) }, new("Two", count) { Area = RectF64.FromSize(110, 40, 60, 30) }, new("Far", count) { Area = RectF64.FromSize(500, 300, 60, 30), CanMove = false }];
        nodes[2].Clicked += (_, _) => count.Value++;
        var (changingText, changingCode) = (new TextPart(), new CodePart("var a = 1;\nvar b = 2;"));
        changingText.Bind.Runs.BindTo(new Computed<IReadOnlyList<ParagraphRun>?>(() => [$"Text {count.Value} with a ", new ParagraphRun("link") { Link = new Uri("https://example.com") }]));
        changingText.Bind.Marker.BindTo(new Computed<string?>(() => count.Value % 3 == 0 ? "•" : null));
        changingCode.Bind.Title.BindTo(new Computed<string?>(() => count.Value % 2 == 0 ? "Code" : null));
        var serial = new State<string>("12");
        var menuOwner = new Button("Menu");
        var toggle = new Command("Open", () => isOpen.Value = !isOpen.Value) { CheckedWhen = () => isOpen.Value, Gesture = KeyGesture.Primary(Key.S), Icon = Icons.Sidebar, Importance = CommandImportance.High };
        var menu = new Menu(
            new MenuItem(toggle),
            new MenuItem("More", new ForEach<int, int>(rows, static row => row, row => new MenuItem($"Row {row.Value}", () => count.Value = row.Value).Icon(() => count.Value % 2 == 0 ? Icons.Star : null))),
            new MenuSeparator(),
            new MenuItem(new Command("Off", static () => { }) { CanExecute = static () => false }));
        menuOwner.Click(() => menu.Open(menuOwner));
        var menuBar = new MenuBar(
            new MenuBarItem("File", new MenuItem(toggle), new MenuItem("Recent", new ForEach<int, int>(rows, static row => row, row => new MenuItem($"Row {row.Value}", () => count.Value = row.Value))), new MenuSeparator(), new MenuItem("Add", () => count.Value++)),
            new MenuBarItem("Edit", new MenuItem("Remove", () => count.Value = Math.Max(0, count.Value - 1))).IsVisible(() => count.Value % 3 != 2),
            new MenuBarItem("Off", new MenuItem("Never", static () => { })).IsEnabled(() => isOpen.Value),
            new MenuBarItem("", new MenuItem("Ask", () => _ = new Dialog("Really?", "It cannot be undone.").ShowAsync(owner))).Text(() => $"View {count.Value}"));
        var palette = new CommandPalette { Width = 300 }.Add(menuBar).Add("Rows", () => rows.Select(row => new Command($"Row {row}", () => count.Value = row)).ToArray()).Add("More", () => [new Command("Never", static () => { }) { CanExecute = static () => false }, toggle]);
        var tools = new ToolBar([toggle, new Command("Count", () => count.Value++) { Icon = Icons.Star, Importance = CommandImportance.High }], [new Command("Less", () => count.Value--) { Icon = Icons.Cut, CanExecute = () => count.Value > 0 }]);
        tools.BeginGroup();
        tools.Add(new Command("Text", () => count.Value = 0) { Importance = CommandImportance.Low }, showsText: true);
        tools.Add(new TextBox { Name = "Of the tools", Width = 40 });
        var status = new StatusBar(new StatusItem("Count").Value(() => $"{count.Value}").Lamp(() => count.Value % 2 == 0 ? null : LampState.Ok), new StatusItem(new Command("Again", () => count.Value++))).End(new StatusItem("MEM") { Unit = "MiB" }.Value(() => count.Value % 3 == 0 ? null : "4"), new KeyCap(KeyGesture.Primary(Key.K).Then(new KeyGesture(Key.S))));
        status.ShowsKeys = true;
        var place = new State<int>(1);
        var places = new NavigationList<int>(place, rows)
        {
            Name = "Places",
            Height = 90,
            ItemText = static row => $"Place {row}",
            ItemIcon = static row => row % 3 == 0 ? null : Icons.Folder,
            ItemGroup = static row => row % 2 == 0 ? "Even" : "Odd",
            ItemNumber = row => row % 4 == 0 ? null : count.Value,
            UrgentWhen = _ => count.Value % 2 == 1,
            ItemLevel = static row => row % 2,
        }.ShowsNames(() => !isOpen.Value);
        var twigs = new BindableList<Twig>([new Twig(1, count), new Twig(2, count), new Twig(3, count)]);
        var tree = new TreeView<Twig, int>(twigs, static twig => twig.Key, static twig => twig.Children)
        {
            Name = "Twigs",
            Width = 180,
            Height = 110,
            ItemText = static twig => $"Twig {twig.Key}",
            ItemIcon = static twig => twig.Key % 3 == 0 ? null : Icons.Folder,
            Rename = new TreeRename<Twig>(static twig => twig.Key % 4 == 1 ? null : $"Twig {twig.Key}", (_, name) => log.Text = name) { Validate = static (_, name) => name.Length > 9 ? "Too long" : null },
        }.SelectionMode(() => (SelectionMode)(count.Value % 3)).OnActivated(_ => count.Value++);
        tree.Bind.ItemFilter.BindTo(new Computed<Func<Twig, bool>?>(() => count.Value % 4 == 3 ? static twig => twig.Key % 5 != 2 : null));

        // Items with all that a row can have, which the user also moves.
        var checkedBranches = new ItemSelection<int>();
        checkedBranches.Add([20, 21, 30]);
        var starred = new ItemSelection<int>();
        var branches = new BindableList<Branch>(Enumerable.Range(1, 4).Select(static key => new Branch(key, [.. Enumerable.Range(key * 10, key).Select(static inner => new Branch(inner, []))])));
        var branchTree = new TreeView<Branch, int>(branches, static branch => branch.Key, static branch => branch.Branches)
        {
            Name = "Branches",
            Width = 190,
            Height = 120,
            ItemText = static branch => $"Branch {branch.Key}",
            ItemDetail = static branch => branch.Key % 3 == 0 ? "With a second line" : null,
            ItemEnd = branch => branch.Key % 2 == 0 ? $"{count.Value}" : null,
            ItemColor = branch => starred.Contains(branch.Key) ? ThemeColor.CautionInk : ThemeColor.Inherited,
            IconContent = static (item, _) => new Lamp().State(() => item.Value.Key % 2 == 0 ? LampState.Ok : LampState.Off),
            BadgeContent = (item, row) => new TextBlock(() => $"{item.Value.Branches.Count}").IsVisible(() => row.IsSelected || count.Value % 2 == 0),
            Checks = new TreeChecks<Branch>(branch => branch.GetState(checkedBranches), (branch, isOn) => branch.Check(checkedBranches, isOn)) { ShownWhen = static branch => branch.Key != 3 },
            ItemActions =
            [
                new("Star", Icons.Star, branch => { if (!starred.Remove(branch.Key)) { starred.Add(branch.Key); } }) { CheckedWhen = branch => starred.Contains(branch.Key) },
                new("Add", Icons.Plus, branch => branch.Branches.Insert(0, new Branch(1000 + count.Value++, []))) { ShownWhen = static branch => branch.Key < 1000, CanExecute = _ => count.Value % 4 != 3 },
            ],
            ItemMenu = new ItemMenu<Branch>(items => new Menu(new MenuItem($"Count {items.Count}", () => count.Value += items.Count), new MenuItem("Empty", () => items[0].Branches.Clear()))) { ShownWhen = static branch => branch.Key % 5 != 0 },
        }.CanMoveItems(static (branch, _) => branch.Key % 4 != 1).SelectionMode(() => (SelectionMode)(count.Value % 3)).ShowsLines(() => count.Value % 2 == 1).MarkedText(() => count.Value % 3 == 0 ? "an" : null);
        branchTree.ActivatesOnClick(() => count.Value % 5 == 0);

        // What the cells of one column are.
        var mixedText = new TextColumn<int>("Text", static row => $"Mixed {row}") { Write = (_, text) => log.Text = text };
        var mixedNumber = new NumberColumn<int, int>("Number", row => row + count.Value) { Write = (_, value) => count.Value = Math.Abs(value % 100) };
        var mixedCheck = new CheckColumn<int>("Check", _ => isOn.Value) { Write = (_, value) => isOn.Value = value };

        // The same items with columns, where a filter keeps the parents in some of the states.
        var closedGroups = new ItemSelection<string>();
        var twigGrid = new DataGrid<Twig, int>(twigs, static twig => twig.Key, static twig => twig.Children)
        {
            Name = "Twig grid",
            Width = 300,
            Height = 140,
            Columns =
            {
                new TextColumn<Twig>("Name", static twig => $"Twig {twig.Key}") { Icon = static twig => twig.Key % 3 == 0 ? null : Icons.Folder, Width = Track.Share(1), Write = (_, text) => log.Text = text },
                new NumberColumn<Twig, int>("Size", static twig => twig.Key * 7 % 10) { Summary = NumberSummary.Average },
                new CheckColumn<Twig>("Open", static twig => twig.Key % 2 == 0),
            },
        }.SelectionUnit(() => count.Value % 7 > 3 ? DataGridSelectionUnit.Cells : DataGridSelectionUnit.Rows).ShowsFooter(() => count.Value % 3 != 1).ShowsFilters(() => count.Value % 2 == 0).FrozenColumns(() => count.Value % 2).FilterMode(() => (TreeFilterMode)(count.Value / 2 % 2));
        twigGrid.SelectionMode(() => (SelectionMode)(count.Value % 3)).OnActivated(_ => count.Value++);
        twigGrid.Bind.ItemFilter.BindTo(new Computed<Func<Twig, bool>?>(() => count.Value % 4 == 1 ? static twig => twig.Key % 4 == 2 : null));
        twigGrid.Bind.TreeColumn.BindTo(new Computed<DataGridColumn?>(() => count.Value % 5 == 3 ? twigGrid.Columns[count.Value % 3] : null));
        var sheet = new CellGridTests.Sheet(60, 30);
        sheet.Merge(new CellRange(2, 1, 2, 2));
        sheet.Rows.Outlines.Group(1, 2);
        sheet.Rows.Outlines.Group(0, 6);
        sheet.Columns.Outlines.Group(1, 2);
        sheet.Set(4, 0, "A text that goes over others", new CellTextStyle { Long = LongText.OverEmpty });
        var cellGrid = new CellGrid(sheet) { Name = "Sheet", Width = 260, Height = 150 }.ShowsLines(() => count.Value % 2 == 0).ShowsRowTitles(() => count.Value % 5 != 4)
            .Frozen(() => new CellPanes(count.Value % 3, count.Value / 2 % 2, count.Value / 3 % 2, count.Value / 4 % 2));
        var notes = new CellEditingTests.Notes(40, 12) { LockedColumn = 3 };
        notes.Fill(0, 0, "1 a .\n2 b .\n3 wrong x");
        notes.Merges.Add(new CellRange(4, 0, 2, 2));
        var notesBar = new TextArea { Name = "Cell", Width = 200, MinRows = 1, MaxRows = 3 };
        var notesGrid = new CellGrid(notes) { Name = "Notes", Width = 260, Height = 150, EditBar = notesBar, History = new CellHistory() }
            .Frozen(() => new CellPanes(count.Value % 2, count.Value / 2 % 2));
        var folder = new State<string?>("one/two/three/four");
        var breadcrumb = new Breadcrumb<string>(folder, static path => path.LastIndexOf('/') is > 0 and var end ? path[..end] : null, static path => path[(path.LastIndexOf('/') + 1)..])
        {
            Name = "Folder",
            ItemIcon = path => count.Value % 2 == 0 && path.Length < 4 ? Icons.Storage : null,
            GoToPath = path =>
            {
                if (count.Value % 3 == 2 || path.Length > 40)
                {
                    return Task.FromResult<string?>("Not there");
                }

                folder.Value = path.Length == 0 ? null : path;
                return Task.FromResult<string?>(null);
            },
        }.OnChosen(_ => count.Value++);
        var article = new TextSelectionArea(new VStack(
            new Paragraph("Title") { Kind = TextKind.Heading },
            new Paragraph().Runs(() =>
            [
                "Words ",
                new ParagraphRun($"and a link {count.Value} that is long") { Link = new Uri(count.Value % 3 == 0 ? "https://example.com" : "file:///nothing") },
                new ParagraphRun(" code ") { IsCode = true, IsStruck = count.Value % 2 == 1 },
                .. count.Value % 4 == 1 ? new ParagraphRun[] { "and ", new("another") { Link = new Uri("mailto:somebody@example.com"), IsStrong = true } } : [],
            ]).OnLinkOpening(e => e.IsHandled = count.Value++ % 5 == 0),
            new HStack(new Paragraph("One"), new Paragraph("Two").IsVisible(() => count.Value % 3 != 2)),
            new Grid().Columns(Track.Auto, Track.Auto).Cell(0, 1, new TextBlock(() => $"Cell {count.Value}")).Cell(0, 0, new TextBlock("Row")),
            new TextBlock("Alone") { IsSelectable = true },
            new Paragraph("Alone too").IsSelectable(true)));
        var picked = new ItemSelection<int>();
        var checks = new SelectionList<int, int>(rows, static row => row) { Name = "Checks", Checked = picked, ItemText = static row => $"Check {row}", Width = 170, Height = 110 }
            .ShowsAll(() => count.Value % 3 != 2).OnCheckedChanged(_ => count.Value++);
        checks.Bind.ItemFilter.BindTo(new Computed<Func<int, bool>?>(() => count.Value % 4 == 1 ? static row => row % 2 == 0 : null));
        var accordion = new Accordion(
            new Collapsible("Parts", new TextBox { Name = "In the first part" }),
            new If(() => count.Value % 3 != 1, () => new Collapsible("Checks", () => new CheckBox("In the second part").IsOn(isOn)).Summary(() => $"{count.Value} of them")),
            new Collapsible("Around", new Accordion(new Collapsible("Inside", new TextBlock("Nothing")))).IsExpanded(isOpen)).AllowsSeveral(() => count.Value % 2 == 1);
        var split = new SplitButton("Split", new Menu(new MenuItem("Other", () => count.Value++), new MenuItem(new Command("Off", static () => { }) { CanExecute = static () => false })))
            .Kind(() => (ButtonKind)(count.Value % 4)).Click(() => log.Text = "Split");
        var (memory, note, isShared) = (new State<int>(80), new State<string>("Note"), new State<bool>(false));
        Property title = new TextProperty("Title", note) { Default = "Note" };
        var some = new BindableList<Property>([title, new NumberProperty<int>("Memory", memory) { Group = "Limits", Unit = "MiB", Default = 64 }, new SwitchProperty("Shared", isShared) { Group = "Limits", Default = false }]);
        var values = new WrapStack(
            new PropertyGrid(some) { Name = "Some values", Height = 150 }.ShowsSearch(() => count.Value % 2 == 1).Width(() => 60 + (count.Value * 47 % 260)),
            new PropertyGrid(PropertyList.Of(new Lamp())) { Name = "Of a lamp", Width = 240, Height = 130, ShowsSearch = true },
            new Button("Another value").Click(() => some.Insert(count.Value % (some.Count + 1), new RemoteProperty($"Far {count.Value++}", () => note.Value, text => Task.FromResult(text is { Length: > 6 } ? "Too long" : Set(text))) { Group = count.Value % 2 == 0 ? "Limits" : "Far", Default = "" })),
            new Button("Fewer values").IsEnabled(() => some.Count > 0).Click(() => some.RemoveAt(count.Value % some.Count))) { Spacing = 6 };
        string? Set(string? text)
        {
            note.Value = text ?? "";
            return null;
        }

        var words = new BindableList<string>(["One", "Only", "On", "None"]);
        var any = new State<string>("");
        var combos = new WrapStack(
            new ComboBox(any) { Name = "Any text", Choices = words, IsClearable = true }.IsReadOnly(() => count.Value % 5 == 4),
            new ComboBox<string>("One") { Name = "One of the words", Choices = words }.OnChosen(_ => count.Value++),
            new Button("Another word").Click(() => words.Insert(0, $"One {count.Value++}")),
            new Button("Fewer words").IsEnabled(() => words.Count > 0).Click(() => words.RemoveAt(count.Value % words.Count))) { Spacing = 6 };
        var tabs = new TabView(
            new Tab("One", new TextBox { Name = "Of the first tab" }) { Tint = ThemeColor.Chart2 }.IsChanged(() => count.Value % 2 == 1),
            new Tab("", static () => new Button("Of the second tab")) { KeepsContent = false }.Text(() => $"Tab {count.Value}"),
            new Tab("Three", new TextBlock("Nothing")) { CanClose = false }.IsVisible(() => count.Value % 4 != 3)) { Height = 90, NewTabCommand = new Command("One more tab", () => { }) { Icon = Icons.Plus } }.CanMoveTabs(() => !isOpen.Value);
        tabs.Tabs[0].Closing += async e =>
        {
            await Task.Yield();
            e.IsCanceled = count.Value % 3 == 0;
        };
        var dock = new DockView(key => key.Name == "far" && count.Value % 3 == 0 ? null : new DockPane(key.Name, () => new VStack(new TextBox { Name = $"In {key}" }, new Button("More").Click(() => count.Value++)))
        {
            IsDocument = key.Name.StartsWith("doc", StringComparison.Ordinal), Icon = Icons.File, HasSeveralViews = true, Tools = key.Name == "log" ? new Button("Clear") : null, Badge = key.Name == "log" ? "3" : null,
        })
        {
            Name = "Panes", Height = 260, EmptyContent = new Button("Open one"),
        }.Strips(() => count.Value % 4 < 2 ? DockStripMode.Folded : DockStripMode.Always).IsLocked(() => count.Value % 7 == 6);
        dock.AddLayout("Edit", new DockLayout(new DockGroup("doc 1", "doc 2")).WithTools(DockSide.Left, DockSplit.Column("files", "far"), 90).WithTools(DockSide.Bottom, new DockGroup("log", "find"), 80));
        dock.AddLayout("Run", new DockLayout(new DockGroup()).WithTools(DockSide.Right, new DockGroup("log", "far"), 100).Fold(DockSide.Right, true));
        var docks = new WrapStack(
            new Button("Preview").Click(() => dock.Show(new DockItem($"doc {count.Value++ % 6}") { IsPreview = true }, DockPlace.Documents)),
            new Button("Other layout").Click(() => dock.ShowLayout(dock.LayoutName == "Run" ? "Edit" : "Run")),
            new Button("Take back").IsEnabled(() => dock.CanUndo).Click(() => dock.Undo()),
            new Button("Look again").Click(() => dock.Refresh("far")),
            new Button("Reset").Click(dock.ResetLayout),
            new Button("Save").Click(() => dock.LoadLayouts(dock.SaveLayouts()))) { Spacing = 6 };
        var ask = new Button("Ask");
        ask.Click(async () => log.Text = $"{(await new Dialog("Really?", "It cannot be undone.").ShowAsync(ask))?.GetType().Name}");
        var window = new Window("Everything")
        {
            Width = 420,
            Height = 380,

            // In less room, a popup and a dialog in the window have to cut something off.
            MinWidth = 300, MinHeight = 240,
            Content = new ScrollViewer(new VStack(
                new HStack(menuBar).Width(() => 60 + (count.Value * 37 % 200)),
                new HStack(tools).Width(() => 30 + (count.Value * 53 % 260)),
                new HStack(status.Grow(1)).Width(() => 20 + (count.Value * 71 % 240)),
                breadcrumb.Width(() => 30 + (count.Value * 61 % 240)),
                new Button("Go in").Click(() => folder.Value = folder.Value is { Length: < 30 } path ? $"{path}/{count.Value}" : "one"),
                article.Width(() => 60 + (count.Value * 43 % 180)),
                accordion.Width(() => 60 + (count.Value * 43 % 280)),
                new WrapStack(split, checks, new Button("Check none").Click(picked.Clear)) { Spacing = 6 },
                combos,
                values,
                places.Width(() => 40 + (count.Value * 59 % 200)),

                // Not wider than the smallest window: the page scrolls only down, and Tab would go to a button that nobody can see.
                new HStack(tabs.Grow(1)).Width(() => 40 + (count.Value * 67 % 220)),
                new HStack(dock.Grow(1)).Width(() => 160 + (count.Value * 47 % 110)),
                docks,
                new Button("New tab").Click(() => tabs.Add(new Tab($"New {tabs.Tabs.Count}", static () => new TextBox { Name = "Of a new tab" }))).IsEnabled(() => tabs.Tabs.Count < 6),
                new WrapStack(owner, menuOwner, ask, new Button("Find").Click(() => palette.Open(owner.Window!)), new Button("Toast").Click(() => Toast.Show(owner, $"Toast {count.Value}")), new Button(toggle), new Button("More") { IsRepeating = true }.Click(() => count.Value++)) { Spacing = 6 }.FocusScope(FocusScope.Group),
                new If(() => isOpen.Value, static () => new Plate(new TextBox { Name = "In the panel" })).Transition(Transition.Fade.And(Transition.Slide(0, -8)), Motion.Eighth),
                new Group(null, new VStack(new HStack(new Lamp().Text(() => $"Lamp {count.Value}").State(() => (LampState)(count.Value % 5)), new Rule { IsVertical = true }, new If(() => count.Value % 2 == 1, static () => new Spinner())) { Spacing = 6 }, new Rule(), new ProgressBar { Name = "Progress" }.Value(() => count.Value % 4 == 3 ? null : count.Value / 12d).IsFailed(() => isOpen.Value), new ProgressBar { Name = "In each look", Steps = ["Read", "Check", "Write"] }.Look(() => GetProgressLook(count.Value)).Value(() => load.Value < 0 || double.IsNaN(load.Value) ? null : load.Value / 9).SecondValue(() => count.Value % 3 == 1 ? .8 : null).IsPaused(() => !isOn.Value).IsFailed(() => isOpen.Value)) { Spacing = 6 }).Title(() => count.Value % 3 == 0 ? null : "Group"),

                new WrapStack(
                    new Button("Measure").Click(() => load.Add(count.Value % 6 == 5 ? double.NaN : count.Value * 7 % 10)),
                    new Meter { Name = "Load", Maximum = 10, CautionFrom = 6, FaultFrom = 8, HoldsPeak = true, Width = 80 }.Value(() => load.Value),
                    new Meter { Name = "Balance", Minimum = -10, Maximum = 10, FillFrom = 0, Target = 5, IsVertical = true, Height = 60, Colors = ColorScale.Zones((-10, ThemeColor.Chart1), (0, ThemeColor.Chart2)) }.Value(() => load.Value),
                    new Meter { Name = "Level in each look", Maximum = 10, Unit = "GB", CautionFrom = 6, FaultFrom = 8 }
                        .Look(() => GetMeterLook(count.Value)).Value(() => load.Value).HoldsPeak(isOn).IsVertical(() => isOpen.Value).Parts(() => count.Value % 5 == 2 ? [new("Photos", 3), new("Apps", count.Value % 7)] : null),
                    new Gauge { Name = "Round load", Maximum = 10, CautionFrom = 6, FaultFrom = 8, HoldsPeak = true, MarkDistance = 2, ShowsName = true, Content = new Gauge { Name = "In it", Color = ThemeColor.Chart1 }.Value(() => count.Value / 9d) }
                        .Value(() => load.Value).Kind(() => (GaugeKind)(count.Value % 3)).Arc(() => (GaugeArc)(count.Value % 5)).Width(() => 20 + (count.Value * 37 % 180)),
                    new Gauge { Name = "Goal", FillFrom = .5, Target = .7, Unit = "x", Colors = ColorScale.Blend((0, ThemeColor.Chart1), (1, ThemeColor.Chart3)) }
                        .Value(() => count.Value / 9d).Kind(() => (GaugeKind)(count.Value % 3)).Arc(() => (GaugeArc)(count.Value % 5)).IsEnabled(() => isOn.Value),
                    new Sparkline { Name = "Small load", History = load }.IsLive(() => count.Value % 2 == 0),
                    new Scope { Name = "Large load", History = load, Maximum = 10, Unit = "W", Width = 140, Height = 60 }.IsPaused(() => isOpen.Value),
                    new Button("Add points").Click(() => points.Add(count.Value * 5, count.Value % 6 == 5 ? double.NaN : count.Value * 7 % 10)),
                    new LineChart { Name = "Lines", ValueAxis = { Unit = "W" }, Limits = { new ChartLimit("Limit", 8) }, Series = { new LineSeries("one", points) { IsFilled = true }, new LineSeries("other", otherPoints) } }
                        // Never wider than the window: nobody could scroll to the names at its right side.
                        .MaxWidth(() => 40 + (count.Value * 67 % 600)).Height(() => 60 + (count.Value * 31 % 200)),
                    new BarChart<int>(rows, static row => $"Row {row}")
                    {
                        Name = "Bars",
                        Limits = { new ChartLimit("Most", 5) },
                        Series = { new BarSeries<int>("up", row => (row * 7 % 9) - (count.Value % 3)), new BarSeries<int>("down", static row => row % 4 == 3 ? double.NaN : -row) },
                    }
                        .IsHorizontal(() => count.Value % 2 == 1).IsStacked(() => isOn.Value).Values(() => (BarValues)(count.Value % 3)).HasPatterns(() => isOpen.Value).MaxWidth(() => 40 + (count.Value * 53 % 500)).Height(() => 60 + (count.Value * 41 % 200))) { Spacing = 6 },
                new Canvas
                {
                    Name = "Plan",
                    CanNavigate = true,
                    Description = "Three nodes",
                    Ground = context => context.Line(nodes[0].Area.Center, nodes[1].Area.Center, 2, ThemeColor.InkFaint),
                    Nodes = { nodes[0], nodes[1], nodes[2] },
                }.Grid(() => count.Value % 3 * 10).ShowsAll(() => isOn.Value).MaxWidth(() => 60 + (count.Value * 61 % 400)).Height(() => 60 + (count.Value * 37 % 160)),

                // All parts fit: the height of one that nobody has seen is an estimate, and a new window would have another one.
                new DocumentFlow
                {
                    Name = "Page",
                    Width = 300,
                    Parts =
                    {
                        new TextPart("A page") { Kind = TextKind.Heading },
                        changingText,
                        changingCode,
                        new VisualPart(() => new Button("In the page").Click(() => count.Value++)),
                    },
                }.Height(() => 620 + (count.Value % 3 * 20)).ContentWidth(() => 200 + (count.Value * 31 % 100)),

                // Only one in memory: another thread decides when a file is there, and the same actions could not be played again.
                new Image(new Bitmap(new Size32(4, 2), BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque, new byte[32])) { Name = "Image", Height = 20 }.Fit(() => (ImageFit)(count.Value % 3)).Width(() => 20 + (count.Value % 5)),
                new If(() => count.Value % 4 != 2, () => new SceneView<int>(() => count.Value, new PlayedScene()) { Name = "Scene", Height = 40 }.OnKeyDown(static (_, ref _) => { }).IsRunning(isOn).ResolutionScale(() => isOpen.Value ? .5 : 1).Width(() => 20 + (count.Value * 37 % 160))).Transition(Transition.Fade, Motion.Eighth),
                new HStack(new Link("Page", new Uri("https://example.com")), new Link("File", new Uri("file:///nothing")), new Link().Text(() => $"Link {count.Value}").Click(() => count.Value++)) { Spacing = 6 },
                new Splitter(new Plate("Left") { MinWidth = 60 }, new Plate(new Button("Right").Click(() => count.Value++)) { MinWidth = 60 }) { Height = 70 }.IsVertical(() => count.Value % 7 == 6),
                new TitleBar { Icon = new Icon(Icons.Star), Content = new Button("On the title").Click(() => count.Value++) }.Subtitle(() => count.Value % 2 == 0 ? null : $"Number {count.Value}"),
                new Form(
                    new Field("Own", new TextBox().Validate(static text => text.Length > 1 ? "Too long" : null)) { IsRequired = true, Help = "One letter" },
                    new If(() => count.Value % 3 == 1, static () => new Field("Comes and goes", new CheckBox("In a field")))),
                new TextBox { Name = "Host", IsClearable = true },
                new TextArea { Name = "Message", EnterCommits = true, MaxLength = 200, Text = "Some words\nin two lines" }.Validate(static text => text.EndsWith(' ') ? "A space" : null).MinRows(() => 1 + (count.Value % 3)).MaxRows(() => 2 + (count.Value % 5)).Width(() => 80 + (count.Value * 43 % 200)).OnCommitted(_ => count.Value++),
                new SearchBox { Name = "Search", Width = 160 }.ResultCount(() => count.Value),
                TextBox.For<int>().Name("Port").Value(port).InvalidText("Use a number."),
                new NumberBox<int>(count) { Name = "Number", Unit = "s", Minimum = 0, Maximum = 5 },
                new PasswordBox { Name = "Password" },
                new WrapStack(new MaskedInput(">AA-990-LL") { Name = "Serial" }.OnCommitted(_ => count.Value++), new MaskedInput("(00) 0") { Name = "Short", KeepsSeparators = false }.Text(serial)) { Spacing = 6 },
                new ColorPanel { Name = "Ground", Width = 220, Swatches = [Color.FromSrgb(0xC2, 0x5B, 0x3F), Color.FromSrgb(255, 255, 255, 96)] }.HasAlpha(() => count.Value % 3 == 1),
                new WrapStack(
                    new DatePicker { Name = "Day", IsOptional = true }.Minimum(() => new DateOnly(2025, 12, 20).AddDays(count.Value)).Maximum(() => count.Value % 4 == 3 ? DateOnly.MaxValue : new DateOnly(2026, 2, 10)),
                    new ColorPicker { Name = "Color" }.HasAlpha(() => count.Value % 2 == 1),
                    new TimePicker { Name = "Time", Value = new TimeOnly(9, 30) }.Step(() => TimeSpan.FromMinutes(count.Value % 3 == 0 ? 30 : 95)).Maximum(() => count.Value % 5 == 4 ? new TimeOnly(9, 0) : TimeOnly.MaxValue)) { Spacing = 6 },
                new TextBlock(() => $"Count {count.Value}") { IsSelectable = true },
                log,
                new WrapStack(new CheckBox("Check").IsOn(isOn), new CheckBox("Part").IsMixed(() => isOn.Value), new Switch("Switch", "Follows a function").IsOn(() => isOpen.Value).OnToggled(_ => isOpen.Value = !isOpen.Value), new ToggleButton("Toggle").IsOn(isOn)) { Spacing = 6 },
                new RadioGroup<int>(count, new RadioButton<int>(1, "One"), new If(() => isOn.Value, static () => new RadioButton<int>(2, "Two", "Comes and goes")), new HStack(new RadioButton<int>(3, "Three"), new TextBox { Name = "Of three" })),
                new HStack(new SegmentedControl<int>(count, 1, 2, 3, 4), new Select<int>(count, 0, 1, 2, 3, 4, 5) { Name = "One of six", Filter = static number => number != 3 }, new Select<int>(count, static number => $"Row {number}") { Name = "Row", Choices = rows, Placeholder = "No row" }),
                new HStack(new Slider(level) { Step = .1, DefaultValue = .5, MarkDistance = .5, Name = "Level" }, new Slider(level) { IsVertical = true, Height = 60, Name = "Fader" }, new Dial(level) { Name = "Knob", Step = .05, DefaultValue = .5, MarkDistance = .1 }.Kind(() => (DialKind)(count.Value % 3)).ShowsValue(() => isOn.Value), new Dial(level) { Name = "Angle", IsEndless = true, Width = 30 }, new Dial(level) { Name = "Names", Minimum = -1, Scale = ValueScale.Power(2), Marks = ValueMarks.Named((-1, "Low"), (0, "Off"), (1, "High")), Width = 90, LiveValue = .3 }.Modulation(() => level.Value - .5), new TextBlock(() => $"{level.Value:0.00}")),
                new WrapStack(new Button("Insert").Click(() => rows.Insert(count.Value % (rows.Count + 1), next++)), new Button("Remove").Click(() =>
                {
                    if (rows.Count > 0)
                    {
                        rows.RemoveAt(count.Value % rows.Count);
                    }
                }), new Button("Off") { IsEnabled = false }) { Spacing = 6 },
                new HStack(
                    new ListView<int, int>(rows, static row => row)
                    {
                        ItemContent = (row, _) => new HStack(new Button(new TextBlock(() => $"Row {row.Value}")).Click(() => count.Value++), new TextBox { Name = "Of a row", Width = 50 }),
                        Name = "Rows",
                        ItemText = static row => $"Row {row}",
                        Width = 180,
                        Height = 100,
                        EmptyContent = () => new Button("The first row").Click(() => rows.Add(next++)),
                        RowMotion = isAnimated ? Motion.Eighth : Motion.None,
                    }.SelectionMode(() => (SelectionMode)(count.Value % 3)).OnActivated(_ => count.Value++),
                    new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 1000)), static row => row) { ItemContent = static (row, _) => new TextBlock(() => $"{row.Value}"), Name = "Numbers", ItemActions = [new("More", Icons.Plus, _ => count.Value++)], RowHeight = 24, ItemGroup = static row => $"{row / 7:000}", ClosedGroups = new(), Width = 80, Height = 100, SelectionMode = SelectionMode.Several },
                    new ListView<int, int>(pages, static row => row) { ItemContent = static (row, _) => new TextBlock(() => $"{row.Value}"), Name = "Pages", ItemText = static row => $"{row}", Width = 80, Height = 100, EmptyContent = static () => new TextBlock("None") }.SelectionMode(() => (SelectionMode)((count.Value + 1) % 3))),
                new HStack(
                    new TileView<int, int>(rows, static row => row)
                    {
                        ItemContent = (row, _) => new Button(new TextBlock(() => $"Tile {row.Value}")).Click(() => count.Value++),
                        Name = "Tiles",
                        ItemText = static row => $"Tile {row}",
                        TileWidth = 60,
                        Width = 180,
                        Height = 100,
                    }.CanMoveItems().GroupBy(() => isOn.Value ? static row => $"{row % 3}" : null).ClosedGroups(closedGroups).ShapeBy(() => isOpen.Value ? static row => .5 + (row % 4) : null).SelectionMode(() => (SelectionMode)(count.Value % 3)).OnActivated(_ => count.Value++),
                    new TileView<int, int>(pages, static row => row) { ItemContent = static (row, _) => new TextBlock(() => $"{row.Value}"), Name = "Tiles of pages", TileWidth = 30, ItemText = static row => $"{row}", Width = 110, Height = 100 }),
                new DataGrid<int, int>(rows, static row => row)
                {
                    Name = "Grid",
                    Width = 300,

                    // Two lines of titles, the filters and the footer leave room for a row.
                    Height = 200,
                    RowFill = static row => row % 3 == 0 ? ThemeColor.CautionSoft : null,
                    Columns =
                    {
                        new TextColumn<int>("Text", static row => $"Text {row}") { Width = Track.Share(1), Footer = () => $"{count.Value} times", Write = (_, text) => log.Text = text, Validate = static text => text.Length > 9 ? "Too long" : null },
                        new LampColumn<int>("Lamp", static row => (LampState)(row % 5), static row => $"Lamp {row}") { Group = "Two of them" },
                        new NumberColumn<int, int>("Number", row => row + count.Value) { Group = "Two of them", Unit = "s", Write = (_, value) => count.Value = Math.Abs(value % 100), HasValue = static row => row % 4 != 3 },
                        new MixedColumn<int>("Mixed", row => (row % 4) switch { 0 => mixedText, 1 => mixedNumber, 2 => mixedCheck, _ => null }),
                        new NumberColumn<int, int>("Twice", static row => row * 2) { Summary = NumberSummary.Sum, HasValue = static row => row % 3 != 0 },
                        new CheckColumn<int>("Check", row => row % 2 == 0 ? isOn.Value : isOpen.Value) { Write = (row, value) => (row % 2 == 0 ? isOn : isOpen).Value = value },
                        new VisualColumn<int>("Act", row => new Button("Add").Name(() => $"Add {row.Value}").Click(() => count.Value++), static _ => "") { Priority = 1 },
                    },
                }.SelectionUnit(() => count.Value % 5 < 2 ? DataGridSelectionUnit.Cells : DataGridSelectionUnit.Rows).ShowsFilters(() => count.Value % 2 == 1).FrozenColumns(() => count.Value % 3).FrozenColumnsAtEnd(() => count.Value / 3 % 3).ShowsFooter(() => count.Value % 4 > 1)
                    .GroupBy(() => isOpen.Value ? static row => $"{row % 3}" : null).ClosedGroups(() => count.Value % 5 == 4 ? null : closedGroups)
                    .SelectionMode(() => (SelectionMode)(count.Value % 3)),
                new WrapStack(
                    tree,
                    branchTree,
                    twigGrid,
                    cellGrid,
                    notesBar,
                    notesGrid,
                    new Button("Insert a row").Click(() => sheet.Rows.Insert(count.Value % sheet.Rows.Count, 1)),
                    new Button("Write").Click(() => sheet.Set(count.Value % 9, 1, $"Count {count.Value}")),
                    new Button("Graft").Click(() => (twigs[0].Children is { IsLoaded: true } inner ? inner.Items : twigs).Insert(0, new Twig(1000 + next++, count))),
                    new Button("Prune").IsEnabled(() => twigs.Count > 1).Click(() => twigs.RemoveAt(count.Value % twigs.Count)),
                    new Button("Read again").Click(() => _ = twigs[0].Children?.ReloadAsync())) { Spacing = 6 },
                new HStack(
                    new TextBlock("A word").Drag(() => new DragData($"Word {count.Value}")),
                    new DropZone("Words and files") { Content = new TextBlock(() => $"Count {count.Value}"), Height = 170 }
                        .Hint(() => count.Value % 2 == 0 ? "Not each of them" : null)
                        .ShowsContent(() => count.Value % 3 == 1)
                        .IsOverlay(() => count.Value % 5 == 4)
                        .Take<string>(_ => count.Value++, text => text.EndsWith('3') ? "No 3" : null)
                        .TakeFiles(_ => count.Value % 2 == 0 ? Task.CompletedTask : Task.FromException(new IOException("Not there")), new FileDialogFilter("Texts", ["txt"]))
                        .Grow(1)) { Spacing = 6 }.Width(() => 200 + (count.Value * 41 % 90)),
                new WrapStack(
                    new Button("Another line").Click(() => code.Insert(code.GetLine(count.Value % code.LineCount).Start, $"line {count.Value}\n")),
                    CreateNoted(new CodeEditor(code) { Name = "Code", Width = 200, Height = 100, FoldFinder = IndentFoldFinder.Default, Completer = new WordCompleter() }).WrapsLines(() => count.Value % 2 == 1).TabSize(() => (count.Value % 8) + 1).SpaceMarks(() => (EditorSpaceMarks)(count.Value % 3)),
                    new CodeEditor(code) { Name = "The same code", Width = 120, Height = 60 }.ShowsLineNumbers(() => count.Value % 3 == 0).IsReadOnly(() => count.Value % 4 == 3)) { Spacing = 6 },
                new WrapStack(
                    new Button("Write").Click(() => LogViewTests.AddLines(lines, 20, "\e[1mLine\e[0m")),
                    new Button("Clear the log").Click(lines.Clear),
                    new LogView(lines) { Name = "Lines", SearchText = "1", Width = 220, Height = 100 }.Wrapping(() => count.Value % 2 == 0 ? TextWrapping.NoWrap : TextWrapping.Wrap).Filter(() =>
                    {
                        var rest = count.Value % 3;
                        return line => line.Number % 3 != rest;
                    })) { Spacing = 6 },

                // Without a task: another thread decides when one ends, and the same actions could not be played again.
                new If(() => isOpen.Value, static () => new TaskList()),
                new ScrollViewer(new VStack(new ForEach<int, int>(rows, static row => row, row => new Button($"Row {row.Value}").Click(() => count.Value++).Animate(Motion.Sixteenth)).Transition(Transition.Fade, Motion.Eighth))) { Height = 110 })
            {
                Spacing = 6,
                Padding = new InsetsF64(10),
            }.ContextMenu(menu)),
        };
        window.Commands.Add(toggle);
        Application.Current.Motions = Moving.GetSettings(isAnimated);
        return window;
    }

    /// <summary>An engine that sometimes cannot draw.</summary>
    private sealed class PlayedScene : BitmapSceneEngine<int>
    {
        protected override void Render(BitmapSceneFrame frame)
        {
            using var pixels = frame.Bitmap.LockWrite();
            pixels.GetRow(0).Fill((byte)(State * 40));
            if (State % 5 == 3)
            {
                throw new PlannedException("Not this number");
            }
        }
    }

    /// <summary>A failure that belongs to the test. The application hears of it, as of each one, and goes on.</summary>
    internal sealed class PlannedException(string message) : Exception(message);

    /// <summary>A node of a canvas with a text that changes.</summary>
    private sealed class Node : CanvasNode
    {
        private readonly State<int> _count;

        public Node(string name, State<int> count) => (Name, _count, CanMove, CornerRadius) = (name, count, true, 6);

        protected override void OnDraw(CanvasContext context)
        {
            context.Surface(context.Bounds, CornerRadius, ThemeColor.Float, Relief.Float);
            context.Text($"{Name} {_count.Value}", context.Bounds.Deflate(6), TextKind.Label, ThemeColor.Ink);
        }
    }

    /// <summary>An item of a tree with a list of others, which the user changes.</summary>
    private sealed class Branch(int key, BindableList<Branch> branches)
    {
        public int Key { get; } = key;

        public BindableList<Branch> Branches { get; } = branches;

        public bool? GetState(ItemSelection<int> keys)
        {
            if (Branches.Count == 0)
            {
                return keys.Contains(Key);
            }

            var first = Branches[0].GetState(keys);
            return Branches.All(branch => branch.GetState(keys) == first) ? first : null;
        }

        public void Check(ItemSelection<int> keys, bool isOn)
        {
            _ = isOn ? keys.Add(Key) : keys.Remove(Key);
            foreach (var branch in Branches)
            {
                branch.Check(keys, isOn);
            }
        }
    }

    /// <summary>An item of a tree with three others, which sometimes cannot be read.</summary>
    private sealed class Twig(int key, State<int> count)
    {
        public int Key { get; } = key;

        public LazyItems<Twig>? Children { get; } = key > 200 ? null : new LazyItems<Twig>(_ => count.Peek() % 5 == 4
            ? Task.FromException<IReadOnlyList<Twig>>(new IOException("Not now"))
            : Task.FromResult<IReadOnlyList<Twig>>([.. Enumerable.Range(0, key % 4).Select(i => new Twig((key * 5) + i, count))]));
    }

    /// <summary>An editor with notes that stand at any place after some edits, and something between its lines.</summary>
    private static CodeEditor CreateNoted(CodeEditor editor)
    {
        editor.SetNotes("test", [new EditorNote(0, 5, EditorNoteKind.Error) { Text = "Wrong", LineText = "wrong" }, new EditorNote(12, 6, EditorNoteKind.Warning) { Text = "Not good" }, new EditorNote(11, 24, EditorNoteKind.Changed)]);
        editor.SignPressed += static (sender, e) => ((CodeEditor)sender!).SetNotes("marks", [new EditorNote(((CodeEditor)sender).Document.GetLine(e.Value - 1).Start, 0, (EditorNoteKind)(e.Value % 8))]);
        editor.HintSource = static (position, _) => new(position % 2 == 0 ? new TextBlock($"At {position}") : null);
        editor.AddBelowLine(2, new Button("Between"));
        return editor;
    }

    private sealed class WordCompleter : ITextCompleter
    {
        public bool IsTrigger(char character) => character == '.';

        public ValueTask<IReadOnlyList<TextCompletion>> CompleteAsync(TextCompletionRequest request, CancellationToken cancellationToken)
            => new([new("first"), new("second") { Detail = "2" }, new("both") { NewText = "()", CaretOffset = 1 }]);
    }

    // A look that changes takes all that the one before it has drawn and kept.
    private static ControlRenderer<ProgressBar> GetProgressLook(int number) => (number % 8) switch
    {
        0 => ProgressBarLooks.Solid,
        1 => ProgressBarLooks.Percent,
        2 => ProgressBarLooks.Blocks,
        3 => ProgressBarLooks.Wave,
        4 => ProgressBarLooks.Gradient,
        5 => ProgressBarLooks.Steps,
        6 => ProgressBarLooks.Ring,
        _ => ProgressBarLooks.Stripes,
    };

    private static ControlRenderer<Meter> GetMeterLook(int number) => (number % 7) switch
    {
        0 => MeterLooks.Solid,
        1 => MeterLooks.Dots,
        2 => MeterLooks.Parts,
        3 => MeterLooks.Marker,
        4 => MeterLooks.Battery,
        5 => MeterLooks.Signal,
        _ => MeterLooks.Channel,
    };
}

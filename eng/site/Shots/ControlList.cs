// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Pages;
using Gallery.Samples;
using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Input;
using XenoAtom.UI.Metal;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Vulkan;

namespace Shots;

/// <summary>A page of the website about a control. What it says of the control comes from the page of the gallery with the same name.</summary>
/// <param name="Name">The name of the page in the gallery.</param>
/// <param name="Types">The classes that somebody writes in their code.</param>
internal sealed record ControlPage(string Name, params Type[] Types)
{
    /// <summary>Gets the classes that belong to the control and that only a renderer meets, such as the row of a list.</summary>
    public Type[] Parts { get; init; } = [];

    /// <summary>Gets what somebody does before the picture of the sample, such as opening a menu.</summary>
    public Action<TestApplication>? Steps { get; init; }

    /// <summary>Gets what the main picture shows in the place of the sample. For a sample that runs on the real clock, whose picture would depend on the speed of the computer, or one with a text that an open list half covers.</summary>
    public Func<Visual>? Main { get; init; }

    /// <summary>Gets the title of the window that the steps open, when the picture shows it and not the sample.</summary>
    public string? Opens { get; init; }

    /// <summary>Gets what the picture in the overview shows, or <see langword="null"/> for the sample after its steps.</summary>
    public Func<Visual>? Card { get; init; }

    /// <summary>Gets what happens before the picture of each example, such as an answer that comes later.</summary>
    public Action<TestApplication>? ExampleSteps { get; init; }

    /// <summary>Gets what somebody does before the picture in the overview, when it does not show the sample.</summary>
    public Action<TestApplication>? CardSteps { get; init; }

    /// <summary>Gets what the picture in the overview shows of the window, or <see langword="null"/> for everything in it.</summary>
    public Func<TestApplication, RectF64>? CardPart { get; init; }

    /// <summary>Gets how small a large control can be in the overview. What does not fit then leaves the card. The letters of a list stay readable, and a color panel needs no letters to be known.</summary>
    public double SmallestCardScale { get; init; } = .79;

    /// <summary>Gets what happens in the moving picture at the top of the page, for a control that is known by its movement.</summary>
    public Action<Film>? Moves { get; init; }

    /// <summary>Gets one control for the pictures of its states, or <see langword="null"/> when the pointer and the keyboard do not change how it looks.</summary>
    public Func<Visual>? One { get; init; }

    /// <summary>Gets whether the examples of the gallery say something in a picture. A button that opens something does not.</summary>
    public bool HasExamples { get; init; } = true;

    /// <summary>Gets the size of the window for the sample. The picture has only the part of it with something in it.</summary>
    public SizeF64 Room { get; init; } = new(660, 900);

    /// <summary>Gets the page in the gallery.</summary>
    public GalleryPage Gallery { get; } = PageList.Find(Name) ?? throw new ArgumentException($"The gallery has no page {Name}.", nameof(Name));

    /// <summary>Gets the heading in the overview. The page about text and the one about icons are among the basics in the gallery.</summary>
    public string Group => Gallery.Group switch
    {
        "Act" => "Buttons and commands",
        "Choose" => "Selection and sliders",
        "Edit" => "Text and input",
        "Show" or "Base" => "Display and charts",
        "Data" => "Lists, tables and trees",
        "Place" => "Layout and navigation",
        "Above" => "Dialogs and popups",
        var other => throw new InvalidOperationException($"The group {other} of the gallery has no name on the website."),
    };

    /// <summary>Gets the name of the page in addresses and files, such as <c>combo-box</c>.</summary>
    public string Slug => Website.GetSlug(Name);
}

/// <summary>The controls of the website.</summary>
internal static class ControlList
{
    public static ControlPage[] All { get; } =
    [
        new("Button", typeof(Button)) { Steps = static app => Press(app, "Record", 3), Card = ControlCards.Buttons, One = static () => new Button("Save").Primary() },
        new("Split button", typeof(SplitButton)) { Parts = [typeof(SplitButtonPart)], Card = ControlCards.Install, CardSteps = static app => app.Find(Role.Button, "More ways to install").Click(), One = static () => new SplitButton("Install", new Menu(new MenuItem("Download only", static () => { }))) },
        new("Command", typeof(Command)) { Steps = static app => { app.Find(Role.ToggleButton, "Star").Click(); app.Find(Role.Button, "More").Click(); app.LeavePointer(); }, Card = ControlCards.Commands, CardSteps = static app => { app.Find(Role.Button, "File").Click(); app.LeavePointer(); } },
        new("Drag and drop"),
        new("Drop zone", typeof(DropZone)) { Card = ControlCards.Drop },
        new("Link", typeof(Link)) { One = static () => new Link("The guide", new Uri("https://xenoatom.github.io/ui/")) },
        new("Menu", typeof(Menu), typeof(MenuItem), typeof(MenuSeparator)) { Steps = static app => app.Find(Role.Button, "Edit").Click(), Room = new SizeF64(420, 400), HasExamples = false, Card = ControlCards.MenuButton, CardSteps = static app => app.Find(Role.Button).Click() },

        new("Check box", typeof(CheckBox)) { One = static () => new CheckBox("Keep the takes") { IsOn = true } },
        new("Switch", typeof(Switch)) { Card = ControlCards.Switches, One = static () => new Switch("Follow the system") { IsOn = true } },
        new("Toggle button", typeof(ToggleButton)) { One = static () => new ToggleButton("Snap") { IsOn = true } },
        new("Radio group", typeof(RadioGroup<>), typeof(RadioButton<>)),
        new("Segmented control", typeof(SegmentedControl<>)) { Parts = [typeof(SegmentButton)], Card = ControlCards.Only(SegmentedSample.Create, 0) },
        new("Select", typeof(Select<>)) { Parts = [typeof(SelectItem)], Steps = static app => app.Find(Role.ComboBox, "Sample rate").Expand(), Room = new SizeF64(420, 360), Main = ControlCards.Rate, Card = ControlCards.Rate, CardSteps = static app => app.Find(Role.ComboBox).Expand() },
        new("Combo box", typeof(ComboBox), typeof(ComboBox<>)) { Parts = [typeof(ComboRow)], Steps = static app => app.Find(Role.ComboBox, "City").Expand(), Room = new SizeF64(420, 520), Card = ControlCards.Cities, CardSteps = static app => app.Find(Role.ComboBox).Expand() },
        new("Slider", typeof(Slider)) { Card = ControlCards.Sliders, One = static () => new Slider(new State<double>(.5)) { Name = "Volume", Width = 120 } },
        new("Dial", typeof(Dial)) { One = static () => new Dial(new State<double>(.6)) { Name = "Volume" } },

        new("Text box", typeof(TextBox), typeof(TextBox<>)) { One = static () => new TextBox { Name = "Name", Text = "Mika", Width = 120 } },
        new("Text area", typeof(TextArea)) { Card = ControlCards.Description },
        new("Search box", typeof(SearchBox)) { Steps = static app => { app.Find(Role.SearchBox).Fill("ch"); app.Advance(TimeSpan.FromSeconds(1)); }, One = static () => new SearchBox { Name = "Search", Width = 120 } },
        new("Number box", typeof(NumberBox<>)) { One = static () => new NumberBox<int>(new State<int>(48)) { Name = "Tracks", Width = 120 } },
        new("Date picker", typeof(DatePicker)) { Parts = [typeof(CalendarDay)], Steps = static app => app.Find(Role.DatePicker, "From").Expand(), Room = new SizeF64(420, 520), Card = ControlCards.Day, CardSteps = static app => app.Find(Role.DatePicker).Expand(), One = static () => new DatePicker(new State<DateOnly>(new DateOnly(2027, 1, 7))) { Name = "From", Width = 120 } },
        new("Time picker", typeof(TimePicker)),
        new("Color picker", typeof(ColorPicker), typeof(ColorPanel), typeof(ColorArea), typeof(ColorFader), typeof(ColorSwatch)) { Card = ControlCards.Colors, SmallestCardScale = .68 },
        new("Field", typeof(Field), typeof(Form)),
        new("Property grid", typeof(PropertyGrid)) { Parts = [typeof(PropertyRow), typeof(PropertyReset)] },
        new("Masked input", typeof(MaskedInput)),
        new("Password box", typeof(PasswordBox)) { Steps = static app => { app.Find(Role.PasswordBox).Click(); app.Type("correct horse"); }, Card = ControlCards.Password },
        new("Code editor", typeof(CodeEditor)) { Parts = [typeof(EditorPart), typeof(EditorNumbers), typeof(EditorSigns), typeof(EditorFolding), typeof(CompletionRow)] },

        new("Text", typeof(TextBlock)),
        new("Icons", typeof(Icon)) { Card = ControlCards.Icons },
        new("Image", typeof(Image)),
        new("SVG"),
        new("Lamp", typeof(Lamp)) { Card = ControlCards.Lamps },
        new("Paragraph", typeof(Paragraph)) { Parts = [typeof(ParagraphLink)] },
        new("Text selection area", typeof(TextSelectionArea)),
        new("Key cap", typeof(KeyCap)),
        new("Meter", typeof(Meter)) { Card = ControlCards.Only(MeterSample.Create, 0, 1) },
        new("Gauge", typeof(Gauge)) { Card = ControlCards.Gauges },
        new("Progress bar", typeof(ProgressBar)) { Card = ControlCards.Progress },
        new("Task list", typeof(TaskList)) { Main = ControlCards.Tasks, Steps = StartTask, Room = new SizeF64(460, 300), HasExamples = false, Card = ControlCards.Tasks, CardSteps = StartTask },
        new("Scope", typeof(Scope)) { Moves = static film => film.Pass(5) },
        new("Sparkline", typeof(Sparkline)),
        new("Spinner", typeof(Spinner)) { Moves = static film => film.Pass(2), Steps = static app => app.Advance(TimeSpan.FromMilliseconds(700)), Card = ControlCards.Spinners },
        new("Line chart", typeof(LineChart)) { Parts = [typeof(LinePlot), typeof(LineCursor), typeof(ChartKey), typeof(ChartTable)], Card = ControlCards.Chart },
        new("Bar chart", typeof(BarChart<>)) { Parts = [typeof(BarPlot), typeof(BarCursor)] },
        new("Canvas", typeof(Canvas)) { Card = ControlCards.Keys },
        new("3D scene", typeof(SceneView<>), typeof(VulkanSceneEngine<>), typeof(MetalSceneEngine<>), typeof(BitmapSceneEngine<>)),
        new("Document flow", typeof(DocumentFlow)) { Parts = [typeof(FlowRow)] },

        new("List", typeof(ListView<,>)) { Moves = Scroll, Parts = [typeof(ListRow), typeof(ListHeader), typeof(WaitingRow)] },
        new("Tiles", typeof(TileView<,>)) { Parts = [typeof(TileRow)] },
        new("Tree", typeof(TreeView<,>)) { Parts = [typeof(TreeRow), typeof(TreeWaitingRow)], Main = ControlCards.Work, Card = ControlCards.WorkCard, Steps = static app => { app.Find(Role.TreeItem, "Harbor map").Hover(); app.Advance(TimeSpan.FromSeconds(1)); }, ExampleSteps = static app => app.Advance(TimeSpan.FromSeconds(1)), Room = new SizeF64(460, 480) },
        new("Selection list", typeof(SelectionList<,>)) { Parts = [typeof(CheckRow)], Card = ControlCards.Only(SelectionListSample.Create, 0, 1) },
        new("Data grid", typeof(DataGrid<,>)) { Parts = [typeof(DataGridRow), typeof(DataGridHeader), typeof(DataGridTitle), typeof(DataGridGroupTitle), typeof(DataGridFooter)] },
        new("Tree grid", typeof(DataGrid<,>)) { Parts = [typeof(DataGridRow), typeof(TreeWaitingRow)], Room = new SizeF64(560, 400) },
        new("Cell grid", typeof(CellGrid)),
        new("Log", typeof(LogView)) { Parts = [typeof(LogRow), typeof(LogBar)] },

        new("Plate", typeof(Plate)),
        new("Group", typeof(Group)),
        new("Collapsible", typeof(Collapsible), typeof(Accordion)) { Moves = Fold, Parts = [typeof(CollapsibleHeader)] },
        new("Rule", typeof(Rule)),
        new("Stacks", typeof(HStack), typeof(VStack), typeof(WrapStack), typeof(ZStack), typeof(EdgeLayout)) { Card = ControlCards.Stacks },
        new("Grid", typeof(Grid)) { Card = ControlCards.Cells },
        new("Splitter", typeof(Splitter)) { Parts = [typeof(SplitterHandle)] },
        new("Dock view", typeof(DockView)) { Parts = [typeof(DockStripItem), typeof(FloatPlate)], Card = ControlCards.Only(DockViewSample.Create, 1) },
        new("Title bar", typeof(TitleBar)) { Parts = [typeof(WindowButton), typeof(WindowBorder)], Steps = static app => app.Find(Role.Button).Click(), Opens = "Letters", Card = ControlCards.Letters },
        new("Windows", typeof(Window)) { Steps = static app => app.Find(Role.Button, "Another name…").Click(), Opens = "Another name", Card = ControlCards.Note },
        new("Window area", typeof(WindowArea)) { Card = ControlCards.Sheets },
        new("Menu bar", typeof(MenuBar)) { Parts = [typeof(MenuBarItem)], Steps = static app => app.FindAll(Role.MenuItem)[0].Click(), Card = ControlCards.Menus },
        new("Tool bar", typeof(ToolBar)) { Steps = static app => Press(app, "Write", 3), Card = ControlCards.Tools },
        new("Navigation list", typeof(NavigationList<>)) { Parts = [typeof(NavigationRow)] },
        new("Breadcrumb", typeof(Breadcrumb<>)) { Parts = [typeof(BreadcrumbPart)], Card = ControlCards.Only(BreadcrumbSample.Create, 0) },
        new("Tab view", typeof(TabView), typeof(Tab)) { Steps = static app => app.Find(Role.TextBox, "Note").Fill("Buy strings for the guitar") },
        new("Status bar", typeof(StatusBar), typeof(StatusItem)) { Card = ControlCards.Only(StatusBarSample.Create, 1) },
        new("Scroll area", typeof(ScrollViewer), typeof(ScrollBar)),

        new("Tooltip") { Steps = static app => { app.Find(Role.Button, "Sync").Hover(); app.Advance(TimeSpan.FromSeconds(2)); }, Room = new SizeF64(420, 300), HasExamples = false },
        new("Popup", typeof(Popup)) { Steps = static app => app.Find(Role.Button).Click(), Room = new SizeF64(420, 300), HasExamples = false },
        new("Command palette", typeof(CommandPalette)) { Steps = static app => app.Find(Role.Button).Click(), Room = new SizeF64(660, 420), Parts = [typeof(CommandRow)], CardPart = static app => FindPalette(app) },
        new("Dialog", typeof(Dialog)) { Steps = static app => app.Find(Role.Button).Click(), Room = new SizeF64(560, 320), HasExamples = false, CardPart = static _ => RectF64.FromSize(90, 110, 380, 280) },
        new("Toast", typeof(Toast)) { Steps = static app => app.Find(Role.Button).Click(), Room = new SizeF64(460, 240), HasExamples = false, Card = ControlCards.Message },
    ];

    private static void Press(TestApplication app, string name, int count)
    {
        for (var i = 0; i < count; i++)
        {
            app.Find(Role.Button, name).Click();
        }

        app.LeavePointer();
        app.FinishMotion();
    }

    private static void StartTask(TestApplication app)
    {
        app.Find(Role.Button).Click();
        app.LeavePointer();
        app.WaitUntil(() => app.FindAll(Role.ProgressBar) is [{ Value: "65 %" }]); // The work reports from another thread
        app.Advance(TimeSpan.FromSeconds(2)); // The bar moves until it is there
        app.FinishMotion();
    }

    /// <summary>Goes down in a list and back to where it was, so that the picture begins again without a jump.</summary>
    private static void Scroll(Film film)
    {
        var list = film.App.Find(Role.List).Bounds;
        film.App.MovePointer(new PointF64(list.Left + (list.Width / 2), list.Top + (list.Height / 2)));
        film.Pass(.4);
        foreach (var direction in (int[])[1, -1])
        {
            for (var i = 0; i < 4; i++)
            {
                film.App.Find(Role.List).Wheel(0, direction * 3);
                film.Pass(.25);
            }

            film.Pass(.6);
        }
    }

    private static void Fold(Film film)
    {
        foreach (var name in (string[])["Permissions", "Restart"])
        {
            film.Pass(.5);
            film.App.Find(Role.Button, name).Click();
            film.Pass(.9);
        }
    }

    private static RectF64 FindPalette(TestApplication app)
    {
        var search = app.Find(Role.SearchBox).Bounds;
        return new RectF64(search.Left - 8, search.Top - 8, search.Right + 8, search.Bottom + 290);
    }

    /// <summary>Gets the visuals that are no controls, with the page of the guide about them.</summary>
    public static Dictionary<Type, string> Elsewhere { get; } = new()
    {
        [typeof(If)] = "tree",
        [typeof(ForEach<,>)] = "tree",
        [typeof(ComputedVisual)] = "tree",
    };
}

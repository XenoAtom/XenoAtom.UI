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
using XenoAtom.UI.Testing;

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

    /// <summary>Gets the title of the window that the steps open, when the picture shows it and not the sample.</summary>
    public string? Opens { get; init; }

    /// <summary>Gets what the picture in the overview shows, or <see langword="null"/> for the sample after its steps.</summary>
    public Func<Visual>? Card { get; init; }

    /// <summary>Gets what somebody does before the picture in the overview, when it does not show the sample.</summary>
    public Action<TestApplication>? CardSteps { get; init; }

    /// <summary>Gets what the picture in the overview shows of the window, or <see langword="null"/> for everything in it.</summary>
    public Func<TestApplication, RectF64>? CardPart { get; init; }

    /// <summary>Gets whether the examples of the gallery say something in a picture. A button that opens something does not.</summary>
    public bool HasExamples { get; init; } = true;

    /// <summary>Gets the size of the window for the sample. The picture has only the part of it with something in it.</summary>
    public SizeF64 Room { get; init; } = new(660, 900);

    /// <summary>Gets the page in the gallery.</summary>
    public GalleryPage Gallery { get; } = PageList.Find(Name) ?? throw new ArgumentException($"The gallery has no page {Name}.", nameof(Name));

    /// <summary>Gets the heading in the overview. The page about text and the one about icons are among the basics in the gallery.</summary>
    public string Group => Gallery.Group == "Base" ? "Show" : Gallery.Group;

    /// <summary>Gets the name of the page in addresses and files, such as <c>combo-box</c>.</summary>
    public string Slug => Name.ToLowerInvariant().Replace(' ', '-');
}

/// <summary>The controls of the website.</summary>
internal static class ControlList
{
    public static ControlPage[] All { get; } =
    [
        new("Button", typeof(Button)) { Card = ControlCards.Buttons },
        new("Split button", typeof(SplitButton)) { Parts = [typeof(SplitButtonPart)], Card = ControlCards.Install, CardSteps = static app => app.Find(Role.Button, "More ways to install").Click() },
        new("Command", typeof(Command)) { Card = ControlCards.Commands },
        new("Drag and drop"),
        new("Drop zone", typeof(DropZone)),
        new("Link", typeof(Link)),
        new("Menu", typeof(Menu), typeof(MenuItem), typeof(MenuSeparator)) { Steps = static app => app.Find(Role.Button, "Edit").Click(), Room = new SizeF64(420, 400), HasExamples = false, Card = ControlCards.MenuButton, CardSteps = static app => app.Find(Role.Button).Click() },

        new("Check box", typeof(CheckBox)),
        new("Switch", typeof(Switch)) { Card = ControlCards.Switches },
        new("Toggle button", typeof(ToggleButton)),
        new("Radio group", typeof(RadioGroup<>), typeof(RadioButton<>)),
        new("Segmented control", typeof(SegmentedControl<>)) { Parts = [typeof(SegmentButton)], Card = ControlCards.Only(SegmentedSample.Create, 0) },
        new("Select", typeof(Select<>)) { Parts = [typeof(SelectItem)], Steps = static app => app.Find(Role.ComboBox, "Sample rate").Expand(), Room = new SizeF64(420, 360) },
        new("Combo box", typeof(ComboBox), typeof(ComboBox<>)) { Parts = [typeof(ComboRow)], Steps = static app => app.Find(Role.ComboBox, "City").Expand(), Room = new SizeF64(420, 520) },
        new("Slider", typeof(Slider)) { Card = ControlCards.Sliders },
        new("Dial", typeof(Dial)),

        new("Text box", typeof(TextBox), typeof(TextBox<>)),
        new("Text area", typeof(TextArea)),
        new("Search box", typeof(SearchBox)),
        new("Number box", typeof(NumberBox<>)),
        new("Date picker", typeof(DatePicker)) { Parts = [typeof(CalendarDay)], Steps = static app => app.Find(Role.DatePicker, "From").Expand(), Room = new SizeF64(420, 520), Card = ControlCards.Day, CardSteps = static app => app.Find(Role.DatePicker).Expand() },
        new("Time picker", typeof(TimePicker)),
        new("Color picker", typeof(ColorPicker), typeof(ColorPanel), typeof(ColorArea), typeof(ColorFader), typeof(ColorSwatch)) { Card = ControlCards.Colors },
        new("Field", typeof(Field), typeof(Form)),
        new("Property grid", typeof(PropertyGrid)) { Parts = [typeof(PropertyRow), typeof(PropertyReset)] },
        new("Masked input", typeof(MaskedInput)),
        new("Password box", typeof(PasswordBox)) { Card = ControlCards.Password },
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
        new("Task list", typeof(TaskList)) { HasExamples = false, Card = ControlCards.Tasks, CardSteps = static app => app.Find(Role.Button).Click() },
        new("Scope", typeof(Scope)),
        new("Sparkline", typeof(Sparkline)),
        new("Spinner", typeof(Spinner)) { Card = ControlCards.Spinners },
        new("Line chart", typeof(LineChart)) { Parts = [typeof(LinePlot), typeof(LineCursor), typeof(ChartKey), typeof(ChartTable)], Card = ControlCards.Chart },
        new("Bar chart", typeof(BarChart<>)) { Parts = [typeof(BarPlot), typeof(BarCursor)] },
        new("Canvas", typeof(Canvas)) { Card = ControlCards.Keys },
        new("Document flow", typeof(DocumentFlow)) { Parts = [typeof(FlowRow)] },

        new("List", typeof(ListView<,>)) { Parts = [typeof(ListRow), typeof(ListHeader), typeof(WaitingRow)] },
        new("Tiles", typeof(TileView<,>)) { Parts = [typeof(TileRow)] },
        new("Tree", typeof(TreeView<,>)) { Parts = [typeof(TreeRow), typeof(TreeFailureRow)], Card = TreeSample.Create, CardSteps = static app => { Expand(app, "Projects"); Expand(app, "Melody"); } },
        new("Selection list", typeof(SelectionList<,>)) { Parts = [typeof(CheckRow)] },
        new("Data grid", typeof(DataGrid<,>)) { Parts = [typeof(DataGridRow), typeof(DataGridHeader), typeof(DataGridTitle)] },
        new("Log", typeof(LogView)) { Parts = [typeof(LogRow), typeof(LogBar)] },

        new("Plate", typeof(Plate)),
        new("Group", typeof(Group)),
        new("Collapsible", typeof(Collapsible), typeof(Accordion)) { Parts = [typeof(CollapsibleHeader)] },
        new("Rule", typeof(Rule)),
        new("Stacks", typeof(HStack), typeof(VStack), typeof(WrapStack), typeof(ZStack), typeof(EdgeLayout)) { Card = ControlCards.Stacks },
        new("Grid", typeof(Grid)) { Card = ControlCards.Cells },
        new("Splitter", typeof(Splitter)) { Parts = [typeof(SplitterHandle)] },
        new("Dock view", typeof(DockView)) { Parts = [typeof(DockStripItem), typeof(FloatPlate)], Card = ControlCards.Only(DockViewSample.Create, 1) },
        new("Title bar", typeof(TitleBar)) { Parts = [typeof(WindowButton), typeof(WindowBorder)], Steps = static app => app.Find(Role.Button).Click(), Opens = "Letters", Card = ControlCards.Letters },
        new("Windows", typeof(Window)) { Steps = static app => app.Find(Role.Button, "Another name…").Click(), Opens = "Another name", Card = ControlCards.Note },
        new("Window area", typeof(WindowArea)) { Card = ControlCards.Sheets },
        new("Menu bar", typeof(MenuBar)) { Parts = [typeof(MenuBarItem)], Card = ControlCards.Menus },
        new("Tool bar", typeof(ToolBar)) { Card = ControlCards.Tools },
        new("Navigation list", typeof(NavigationList<>)) { Parts = [typeof(NavigationRow)] },
        new("Breadcrumb", typeof(Breadcrumb<>)) { Parts = [typeof(BreadcrumbPart)], Card = ControlCards.Only(BreadcrumbSample.Create, 0) },
        new("Tab view", typeof(TabView), typeof(Tab)) { CardSteps = static app => app.Find(Role.TextBox, "Note").Fill("Buy strings for the guitar") },
        new("Status bar", typeof(StatusBar), typeof(StatusItem)) { Card = ControlCards.Only(StatusBarSample.Create, 1) },
        new("Scroll area", typeof(ScrollViewer), typeof(ScrollBar)),

        new("Tooltip") { Steps = static app => { app.Find(Role.Button, "Sync").Hover(); app.Advance(TimeSpan.FromSeconds(2)); }, Room = new SizeF64(420, 300), HasExamples = false },
        new("Popup", typeof(Popup)) { Steps = static app => app.Find(Role.Button).Click(), Room = new SizeF64(420, 300), HasExamples = false },
        new("Command palette", typeof(CommandPalette)) { Steps = static app => app.Find(Role.Button).Click(), Room = new SizeF64(660, 420), Parts = [typeof(CommandRow)], CardPart = static app => FindPalette(app) },
        new("Dialog", typeof(Dialog)) { Steps = static app => app.Find(Role.Button).Click(), Room = new SizeF64(560, 320), HasExamples = false, CardPart = static _ => RectF64.FromSize(90, 110, 380, 280) },
        new("Toast", typeof(Toast)) { Steps = static app => app.Find(Role.Button).Click(), Room = new SizeF64(460, 240), HasExamples = false, Card = ControlCards.Message },
    ];

    private static void Expand(TestApplication app, string folder)
    {
        app.Find(Role.TreeItem, folder).Expand();
        app.WaitUntil(() => app.FindAll(Role.TreeItem, folder).All(static item => (item.States & SemanticStates.Busy) == 0)); // It reads what is in the folder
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

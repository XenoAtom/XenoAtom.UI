// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Encodings.Web;
using System.Text.Json;
using Gallery.Looks;
using Gallery.Pages;
using Gallery.Samples;
using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace Shots;

/// <summary>A screen in the row at the top of the front page.</summary>
/// <param name="Shot">The name of its picture, which can be one that another page shows too.</param>
/// <param name="Name">A word or two: what it is about.</param>
/// <param name="Text">One short sentence: what somebody can do with it.</param>
/// <param name="Alt">What the picture shows, for those who do not see it.</param>
/// <param name="Link">Where to read more: a page of the guide such as <c>docs/charts/</c>, of a control such as <c>controls/tree/</c>, of a sample such as <c>samples/editor/</c>, or a file of the repository.</param>
internal sealed record Screen(string Shot, string Name, string Text, string Alt, string Link)
{
    /// <summary>Gets the end of its address on the page, such as <c>live-data</c>.</summary>
    public string Id => Website.GetSlug(Name);
}

/// <summary>The screens of the front page. For a new one, add an entry to <see cref="Screens"/> and, when no other shot has its picture, a shot to <see cref="All"/>.</summary>
internal static class ScreenShots
{
    /// <summary>The width of each window in the row for its height. They have one shape, so that nothing jumps.</summary>
    public const double Shape = 1.5625;

    /// <summary>The pixels of their files: the row is 960 units wide at most, on a display with one pixel for each unit or with two.</summary>
    public static int[] Widths { get; } = [1000, 1920];

    private static readonly JsonSerializerOptions s_options = new(JsonSerializerDefaults.Web) { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, NewLine = "\n" };

    /// <summary>Gets the screens, in the order of the row.</summary>
    public static Screen[] Screens { get; } =
    [
        new("3d-scene", "3D scenes", "Show what your engine draws, with controls around it and above it.", "A 3D editor: objects on a floor, a tool bar over them, and sliders beside them", "docs/3d-scenes/"),
        new("editor", "Docking", "Drag panes side by side, or into windows of their own.", "The app Editor: a build has failed, and a file shows its changes", "samples/editor/"),
        new("screen-tree", "Trees", "Each row has its badges, its buttons and its menu.", "A side bar with projects and their tasks. The pointer is over one row, which shows its buttons", "controls/tree/"),
        new("synthesizer", "Dials and meters", "Turn a dial, and the curves, the needles and the meters follow.", "A synthesizer with dials, curves, needles and a keyboard", "samples/Gallery/Pages/SynthPage.cs"),
        new("sheets", "Spreadsheets", "Write formulas in a million rows, and see what the selected cells are together.", "The app Sheets: the budget of a household. Two selected rows have their sum and their chart beside them", "samples/sheets/"),
        new("screen-charts", "Charts", "Show a few points or millions of them, also while new ones arrive.", "Requests, answer times and room on the disk, and two gauges", "docs/charts/"),
        new("screen-windows", "Floating windows", "Open tools, notes and dialogs, on the screen or inside a window.", "A desk with a photo, a tool window, letters and a yellow note", "docs/more-windows/"),
        new("screen-table", "Tables", "Sort, filter and edit, with rows that open.", "The budget of a festival: a table whose rows open, with sums and states", "controls/tree-grid/"),
        new("system-overview", "Live data", "Follow processes and services that change every second.", "The app System: gauges and curves of the processor and the memory", "samples/system/"),
        new("screen-document", "Documents", "Scroll through long texts with code, charts and tables.", "An article about the sound of a string, with its code and a chart", "controls/document-flow/"),
    ];

    /// <summary>Gets the pictures that only the front page shows.</summary>
    public static IEnumerable<Shot> All =>
    [
        Create("screen-tree", "Projects", 860, TreeWorkSample.Create, static (app, _) => app.Find(Role.TreeItem, "Harbor map").Hover()),
        Create("screen-charts", "Overview", 880, static () => new Beside(Frame(LineChartSample.Create()), new VStack(Frame(BarChartSample.Create()), Frame(ControlCards.Gauges())) { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch }) { ColumnWidth = 360, SecondWidth = 370, Spacing = 12 }),
        Create("screen-windows", "Desk", 950, WindowsPage.Create),
        Create("screen-table", "Festival", 720, CreateTable, static (app, _) =>
        {
            app.Find(Role.TextBox, "Filter State").Fill("ov");
            app.Find(Role.ColumnHeader, "Spent").Click();
        }),
        Create("screen-document", "Strings", 860, StringArticle.Create, static (app, article) =>
        {
            app.Run(() => article.ScrollTo(article.Parts.ToList().FindIndex(static part => part is CodePart) + 4, Motion.None)); // The chart below the code
            app.FinishMotion();
        }),
    ];

    /// <summary>Gets the file with the texts of the row, below the folder of the website.</summary>
    public static string DataFile => Path.Join(".lunet", "data", "screens.json");

    /// <summary>Creates this file. The page makes the row from it.</summary>
    public static string CreateData() => JsonSerializer.Serialize(Screens, s_options) + "\n";

    private static Plate CreateTable()
    {
        var table = (Plate)TreeGridSample.Create();
        table.Content!.Height = 376;
        return table;
    }

    private static Shot<T> Create<T>(string name, string title, double width, Func<T> create, Action<TestApplication, T>? steps = null)
        where T : Visual
        => new(name, () =>
        {
            var content = create();
            return (new Window(title) { Content = new ZStack(content) { Padding = new InsetsF64(16), HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch } }, content);
        }, (app, content) => steps?.Invoke(app, content))
        {
            Size = new SizeF64(width, Math.Round(width / Shape)), Widths = Widths, Quality = 80,
        };

    private static Plate Frame(Visual content) => new Plate(content) { Padding = new InsetsF64(16), HorizontalAlignment = HorizontalAlignment.Stretch }.Use(FramePlate.Default);
}

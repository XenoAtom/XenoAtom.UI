// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Benchmarks;

/// <summary>Measures the memory of visuals that a window shows.</summary>
internal static class Memory
{
    private const int Count = 1000;

    private static readonly Uri s_address = new("https://example.com");

    private static readonly LiveHistory s_history = CreateHistory();

    private static readonly ChartData s_points = new([.. Enumerable.Range(0, 60).Select(static i => new ChartPoint(i, i * 37 % 100))]);

    private static readonly BindableList<string> s_words = new(["One", "Two", "Three"]);

    private static readonly (string Name, Func<Visual> Create)[] s_kinds =
    [
        ("A visual that only fills its place", static () => new Box()),
        ("An empty `VStack`", static () => new VStack()),
        ("A `TextBlock`", static () => new TextBlock("Stop")),
        ("A `Button` with a text", static () => new Button("Stop")),
        ("A row with a text and a button", static () => new HStack(new TextBlock("12"), new Button("Stop"))),
        ("`BarChart` with 3 bars", static () => new BarChart<string>(s_words, static item => item) { Height = 200, Series = { new BarSeries<string>("Length", static item => item.Length) } }),
        ("`Canvas` without nodes", static () => new Canvas { Height = 100 }),
        ("`CheckBox`", static () => new CheckBox("Stop")),
        ("`DataGrid` with 3 rows and 3 columns", static () => CreateGrid()),
        ("`Dial`", static () => new Dial()),
        ("`DocumentFlow` with 3 texts", static () => new DocumentFlow { Height = 120, Parts = { new TextPart("One"), new TextPart("Two"), new TextPart("Three") } }),
        ("`Field` with a `TextBox`", static () => new Field("Host", new TextBox())),
        ("`Gauge`", static () => new Gauge { Value = .4, Width = 120 }),
        ("`Group` with nothing in it", static () => new Group { Title = "Sound" }),
        ("`Icon`", static () => new Icon(Icons.Save)),
        ("`Image` without a file", static () => new Image { Width = 40, Height = 30 }),
        ("`KeyCap` with two keys", static () => new KeyCap(KeyGesture.Primary(Key.K))),
        ("`Lamp`", static () => new Lamp("Ready", LampState.Ok)),
        ("`LineChart` with 2 lines of 60 points", static () => new LineChart { Height = 200, Series = { new LineSeries("One", s_points), new LineSeries("Two", s_points) } }),
        ("`Link`", static () => new Link("Guide", s_address)),
        ("`ListView` with 3 rows", static () => new ListView<string, string>(new BindableList<string>(["One", "Two", "Three"]), static item => item) { ItemContent = static (item, _) => new TextBlock(() => item.Value), Height = 90 }),
        ("`LogView` with 3 lines", static () => new LogView(CreateLog()) { Height = 60 }),
        ("`MenuBar` with 3 menus, in the window", static () => new MenuBar(new MenuBarItem("File", new MenuItem("New")), new MenuBarItem("Edit", new MenuItem("Undo")), new MenuBarItem("View", new MenuItem("Zoom"))) { UsesSystemMenu = false }),
        ("`MaskedInput`", static () => new MaskedInput("000-000")),
        ("`Meter`", static () => new Meter { Value = .4 }),
        ("`NavigationList` with 3 places", static () => new NavigationList<string>("One", "One", "Two", "Three") { Height = 110 }),
        ("`NumberBox`", static () => new NumberBox<int>()),
        ("`PasswordBox`", static () => new PasswordBox()),
        ("`Plate` with nothing in it", static () => new Plate()),
        ("`ProgressBar`", static () => new ProgressBar { Value = .4 }),
        ("`RadioGroup` with 3 buttons", static () => new RadioGroup<int>(new RadioButton<int>(1, "One"), new RadioButton<int>(2, "Two"), new RadioButton<int>(3, "Three"))),
        ("`Rule`", static () => new Rule()),
        ("`Scope` without values", static () => new Scope()),
        ("`Scope` with 60 values", static () => new Scope { History = s_history }),
        ("`ScrollViewer` with a text", static () => new ScrollViewer("Stop") { Height = 20 }),
        ("`SearchBox`", static () => new SearchBox()),
        ("`SegmentedControl` with 3 choices", static () => new SegmentedControl<int>(1, 1, 2, 3)),
        ("`Select` with 3 choices, closed", static () => new Select<int>(1, 1, 2, 3)),
        ("`Slider`", static () => new Slider()),
        ("`Sparkline` with 60 values", static () => new Sparkline { History = s_history }),
        ("`Spinner`", static () => new Spinner()),
        ("`Splitter` with two empty plates", static () => new Splitter(new Plate(), new Plate()) { Height = 40 }),
        ("`StatusBar` with a text", static () => new StatusBar("Stop")),
        ("`Switch`", static () => new Switch("Stop")),
        ("`TabView` with 3 tabs", static () => new TabView(new Tab("One", static () => new Box()), new Tab("Two", static () => new Box()), new Tab("Three", static () => new Box())) { Height = 60 }),
        ("`TextArea`", static () => new TextArea()),
        ("`TextBox`", static () => new TextBox()),
        ("`TitleBar`", static () => new TitleBar()),
        ("`ToggleButton`", static () => new ToggleButton("Stop")),
        ("`ToolBar` with 3 commands", static () => new ToolBar([new Command("One", static () => { }) { Icon = Icons.Save }, new Command("Two", static () => { }) { Icon = Icons.Save }, new Command("Three", static () => { }) { Icon = Icons.Save }])),
    ];

    private static DataGrid<string, string> CreateGrid() => new(new BindableList<string>(["One", "Two", "Three"]), static item => item)
    {
        Height = 120,
        Columns =
        {
            new TextColumn<string>("Name", static item => item),
            new NumberColumn<string, int>("Length", static item => item.Length),
            new CheckColumn<string>("Short", static item => item.Length < 4),
        },
    };

    private static LogDocument CreateLog()
    {
        var log = new LogDocument();
        log.Add("One\nTwo\nThree");
        return log;
    }

    /// <summary>Writes a table: what one visual takes, in a stack with 1,000 of them.</summary>
    public static void Run()
    {
        Console.WriteLine("| Visual | Alone | In a window |");
        Console.WriteLine("| :--- | ---: | ---: |");
        foreach (var (name, create) in s_kinds)
        {
            var (alone, shown) = Measure(create);
            Console.WriteLine($"| {name} | {alone:N0} bytes | {shown:N0} bytes |");
        }
    }

    public static int KindCount => s_kinds.Length;

    /// <summary>Shows visuals until a key is pressed, so that a tool can look at the heap.</summary>
    public static void Wait(int kind)
    {
        var stack = new VStack();
        using var app = new BenchmarkApplication(new Window("Memory") { Width = 800, Height = 600, Content = stack });
        for (var i = 0; i < Count; i++)
        {
            stack.Add(s_kinds[kind].Create());
        }

        app.Turn();
        Console.WriteLine($"{Environment.ProcessId}: {Count} times {s_kinds[kind].Name}");
        Console.ReadLine();
    }

    private static LiveHistory CreateHistory()
    {
        var history = new LiveHistory(TimeSpan.FromMinutes(1), 60);
        history.Fill([.. Enumerable.Range(0, 60).Select(static i => i * 37 % 100)]);
        return history;
    }

    private static (long Alone, long Shown) Measure(Func<Visual> create)
    {
        var stack = new VStack();
        using var app = new BenchmarkApplication(new Window("Memory") { Width = 800, Height = 600, Content = stack });

        // What the first ones need for all, such as glyphs and pools, does not count.
        stack.Add(create());
        app.Turn();
        var before = GC.GetTotalMemory(forceFullCollection: true);
        var visuals = new Visual[Count];
        for (var i = 0; i < Count; i++)
        {
            visuals[i] = create();
        }

        var alone = GC.GetTotalMemory(forceFullCollection: true) - before;
        foreach (var visual in visuals)
        {
            stack.Add(visual);
        }

        app.Turn();
        app.Turn();
        var shown = GC.GetTotalMemory(forceFullCollection: true) - before;
        GC.KeepAlive(visuals);
        return (alone / Count, shown / Count);
    }

    /// <summary>The smallest visual: a size and a color.</summary>
    private sealed class Box : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(10, 10));

        protected override void OnArrange(ArrangeContext context)
        {
        }

        protected override void OnRender(DrawContext context) => context.Fill(context.Bounds, ThemeColor.Accent);
    }
}

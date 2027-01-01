// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Code;
using Pictures;
using XenoAtom.JsonRpc;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;
using static Shots.GuideShot;

namespace Shots;

/// <summary>The pictures of the user guide. Each runs the code of its page, so it always shows the example above it.</summary>
internal static class GuideShots
{
    private static readonly (string, string) s_window = ("Window window = null!;", $"Window window => {MainWindow};");

    private static readonly (string, string) s_photos = (
        "BindableList<Photo> photos = [new(\"Alps\", \"a.jpg\"), new(\"Lake\", \"b.jpg\"), new(\"Forest\", \"c.jpg\")];",
        "BindableList<Photo> photos = [new(\"Alps\", \"Pictures/first-light.jpg\"), new(\"Lake\", \"Pictures/lake-in-the-morning.jpg\"), new(\"Forest\", \"Pictures/forest-fog.jpg\"), new(\"Harbor\", \"Pictures/harbor.jpg\"), new(\"Bridge\", \"Pictures/steel-bridge.jpg\"), new(\"Valley\", \"Pictures/green-valley.jpg\")];");

    // A curve that nobody has measured
    private const string Wave = "Math.Sin(i / 9.0) * 8 + Math.Sin(i * .7) * 3";

    private static readonly (string Old, string New) s_slowCopy = ("Task CopyAsync(string file, CancellationToken cancel) => Task.CompletedTask;",
        "Application app = Application.Current;\nTask CopyAsync(string file, CancellationToken cancel) => Task.Delay(TimeSpan.FromSeconds(2), app.TimeProvider, cancel);");

    private static readonly (string Old, string New) s_waitFirst = ("task.Report(i, photos.Length, photos[i]);\n        await CopyAsync(photos[i], task.CancellationToken);", "var copied = CopyAsync(photos[i], task.CancellationToken);\n        task.Report(i, photos.Length, photos[i]);\n        await copied;");

    public static IEnumerable<Shot> All =>
    [

        // Start
        App("volume", new Example("readme", 0, ("Application.Run(Desktop.Default, static () =>", "Func<Window> create = (static () =>"), ("    };\n});", "    };\n});\nvar window = create();")), 320, 140),
        App("first-app", new Example("first-app", 0) { Code = "var window = MainWindow.Create();" }, 320, 160, static app =>
        {
            for (var i = 0; i < 3; i++)
            {
                app.Find(Role.Button, "Click").Click();
            }

            app.LeavePointer();
        }),
        App("habits", static () =>
        {
            var window = Starter._1.MainWindow.Create();
            window.Title = "Habits";
            return window;
        }, 1180, 905),
        App("small-app", static () => Packing.MainWindow.Create(new("Passport", "Train tickets", "Rain jacket", "Hiking boots", "Phone charger", "Sunscreen")), 420, 560, static app =>
        {
            app.Find(Role.CheckBox, "Passport").Click();
            app.Find(Role.CheckBox, "Rain jacket").Click();
            app.LeavePointer();
        }),

        // Core concepts
        Part("values", new Example("values", 0), 420),
        Part("control-parts", new Example("control-parts", 1, ("Command save = null!;", "Command save = new(\"Save\", static () => { });"))),
        View("themes", static () => Row(
            Look("Nocturne", Theme.Nocturne), Look("Aubade", Theme.Aubade), Look("Marcato", Theme.Marcato), Look("Draft", Theme.Aubade, new DraftSkin())), 920, hasPlates: true),

        // Layout and windows
        Part("layout", new Example("layout", 0)),
        Part("layout-alignment", new Example("layout", 2)),
        Part("panels-grid", new Example("panels", 0), steps: static app =>
        {
            app.Find(Role.TextBox, "Server").Fill("backup.example.com");
            app.Find(Role.TextBox, "Folder").Fill("/photos");
        }),
        Part("panels-edges", new Example("panels", 1), height: 220, hasPlates: true),
        Part("panels-splitter", new Example("panels", 2), height: 140, hasPlates: true),
        Part("scrolling", new Example("scrolling", 0), 240, 180),
        Part("changing-content", new Example("changing-content", 0)),
        Other("windows", "Print", new Example("windows", 3, ("Window main = null!, editor", $"Window main => {MainWindow}; Window editor"))),
        Other("more-windows", "Colors", new Example("more-windows", 0,
            ("Window main = null!, letter", $"Window main => {MainWindow}; Window letter"),
            ("Visual colors = new TextBlock(\"Colors\")", "Visual colors = new ColorPanel(new State<Color>(Color.FromSrgb(0x4B, 0xB6, 0xFF))) { Margin = new InsetsF64(12) }"),
            ("Application.Current.Show(palette, button);", "Application.Current.Show(palette);"))),
        Part("more-windows-area", new Example("more-windows", 2, ("    Width = 400,\n    Height = 300,", "    Width = 280,\n    Height = 180,"),
            ("desk.Show(letter);", "desk.Show(letter); desk.Show(new Window(\"Notes\") { Width = 260, Height = 170, Content = new TextBlock(\"Buy milk\") { Margin = new InsetsF64(16) } }); foreach (var (i, inner) in desk.Windows.Index()) desk.SetPlace(inner, RectF64.FromSize(24 + (i * 150), 20 + (i * 80), inner.Width, inner.Height));")), height: 300),
        App("title-bar", new Example("title-bar", 0, ("Visual letters = new TextBlock(\"Letters\");", Letters)), 640, 220),
        App("title-bar-tabs", new Example("title-bar", 1, ("new TextArea { Name = name }", "new TextArea { Name = name, Text = \"var app = new App();\\napp.Run();\" }")), 640, 240),
        Part("docking", new Example("docking", 0, ("$\"// {name}\"", "$\"// {name}\\nvar app = new App();\\napp.Run();\"")), 720, 280, hasPlates: true),

        // Controls and input
        Part("buttons", new Example("buttons", 0)),
        Part("buttons-kinds", new Example("buttons", 1)),
        Part("buttons-choices", new Example("buttons", 2)),
        Part("buttons-slider", new Example("buttons", 3), 320),
        Part("text-fields", new Example("text-fields", 0)),
        Part("text-fields-masks", new Example("text-fields", 4)),
        Part("pickers", new Example("pickers", 0)),
        Part("pickers-color", new Example("pickers", 2), 320, steps: static app => app.Find(Role.ColorPicker, "Accent").Click()),
        Part("forms", new Example("forms", 0)),
        Part("forms-error", new Example("forms", 1), 400, steps: static app => app.Find(Role.TextBox, "Host").Fill("my server")),
        Part("forms-required", new Example("forms", 2), 400, steps: static app => app.Find(Role.Button, "Save").Click()),
        Part("forms-properties", new Example("forms", 6), 420),
        Part("commands", new Example("commands", 0, ("Window window = null!;", "Window window = new(\"Editor\");"), ("var item = new MenuItem(save);", "//")), steps: static app =>
        {
            app.Find(Role.Button, "Save").Hover();
            app.Advance(TimeSpan.FromSeconds(1));
        }),
        After("menus", static () => new Window("Services") { Content = Services() }, new Example("menus", 0, s_window), 480, 260, static app => app.Find(Role.MenuItem, "File").Click()),
        Part("menus-split-button", new Example("menus", 3)),
        After("menus-palette", static () => new Window("Services") { Content = Services() }, new Example("menus", 5, s_window,
            ("MenuBar bar = null!;", "MenuBar bar = new(new MenuBarItem(\"File\", new MenuItem(open), new MenuItem(save), new MenuItem(quit)));\n"),
            ("window.Commands.Add(new", "window.TitleBar = new TitleBar { Content = bar };\nwindow.Commands.Add(new")), 600, 300, static app =>
        {
            app.PressKey(Key.K, KeyModifiers.Control);
            app.Type("sa");
        }),
        After("dialogs", Notes, new Example("dialogs", 0, s_window), 520, 280),
        After("dialogs-form", Notes, new Example("dialogs", 1, s_window), 520, 320),
        After("dialogs-toast", static () => new Window("Files") { Content = Services() }, new Example("dialogs", 3, ("Visual list = new TextBlock(\"List\"), volume", $"Visual list => {MainWindow}.Content!; Visual volume")), 520, 260),
        Part("navigation", new Example("navigation", 0), height: 160, hasPlates: true),
        Part("navigation-tabs", new Example("navigation", 1, ("Letter letter = new(\"Dear Ada\")", "Letter letter = new(\"Dear Ada\") { IsChanged = true }"), ("new TextArea { Name = letter.Name }", "new TextArea { Name = letter.Name, Text = $\"{letter.Name},\\nthank you for your letter.\" }")), height: 180, hasPlates: true),
        Part("navigation-breadcrumb", new Example("navigation", 4)),
        Part("keyboard", new Example("keyboard", 0)),
        Part("input", new Example("input", 0), 280, hasPlates: true, steps: static app =>
        {
            app.MovePointer(new PointF64(40 + 120, 40 + 28));
            for (var i = 0; i < 3; i++)
            {
                app.PointerDown();
                app.PointerUp();
            }
        }),
        Part("drag-and-drop", new Example("drag-and-drop", 0), 320, hasPlates: true, steps: static app =>
        {
            var (card, basket) = (app.Find(Role.Text, "Buy milk").Bounds, app.Find(Role.Text, "0 done").Bounds);
            app.MovePointer(card.Center);
            app.PointerDown();
            app.MovePointer(new PointF64(card.Center.X + 20, card.Center.Y + 12));
            app.MovePointer(new PointF64(basket.Right + 24, basket.Center.Y - 14));
        }),
        Part("drag-and-drop-zone", new Example("drag-and-drop", 2), 420),

        // Lists, data and charts
        Part("lists", new Example("lists", 0), 420, steps: static app => app.Find(Role.ListItem, static row => row.Name!.StartsWith("audio.mixer", StringComparison.Ordinal)).Click()),
        Part("lists-tiles", new Example("lists", 5, s_photos), 520, 300),
        Part("lists-check-boxes", new Example("lists", 6), 420, steps: static app =>
        {
            app.Find(Role.ListItem, "audio.mixer").Click();
            app.Find(Role.ListItem, "storage").Click();
            app.LeavePointer();
        }),
        Part("filter-and-group", new Example("filter-and-group", 0), 420, steps: static app =>
        {
            app.Find(Role.SearchBox, "Search").Fill("audio");
            app.Advance(TimeSpan.FromSeconds(1));
        }),
        Part("filter-and-group-groups", new Example("filter-and-group", 2), 420),
        Part("many-items", new Example("many-items", 0, ("Task.FromResult(new Page", "start > 0 ? new TaskCompletionSource<Page<Customer>>().Task : Task.FromResult(new Page")), 420, 260, static app => app.Find(Role.List, "Customers").GoToItem(103)),
        Part("grids", new Example("grids", 0), 520, steps: static app => { app.Find(Role.ColumnHeader, "Memory").Click(); app.Find(Role.ColumnHeader, "Memory").Click(); app.LeavePointer(); }),
        Part("cell-grids", new Example("cell-grids", 1), 520, steps: static app => app.LeavePointer()),
        Part("cell-editing", new Example("cell-editing", 0), 640, 200, static app =>
        {
            app.Find(Role.Grid, "Costs").Focus();
            app.PressKey(Key.Right);
            app.PressKey(Key.Down);
            app.Type("72.5");
        }),
        Part("own-cells", new Example("own-cells", 1), 420, 190),
        Part("own-cells-editor", new Example("own-cells", 3), 540, 190, static app =>
        {
            app.Find(Role.Grid, "Shifts").Focus();
            app.PressKey(Key.Right);
            app.PressKey(Key.Down);
            app.PressKey(Key.F2);
        }),
        Part("cell-grids-groups", new Example("cell-grids", 4), 420, 260, static app => app.LeavePointer()),
        Part("grids-totals", new Example("grids", 4), 420, steps: static app => app.LeavePointer()),
        Part("grids-tree", new Example("grids", 6), 420, steps: static app => { app.Find(Role.Row, "Stage, 60,350").Expand(); app.LeavePointer(); }),
        Part("grids-cells", new Example("grids", 7), 420, steps: static app =>
        {
            app.Find(Role.Grid, "Budget").Focus();
            app.PressKey(Key.Down);
            app.PressKey(Key.Down);
            app.PressKey(Key.Right);
            app.PressKey(Key.Down, KeyModifiers.Shift);
            app.PressKey(Key.Down, KeyModifiers.Shift);
        }),
        Part("grids-edit", new Example("grids", 1,
            ("new NumberColumn<Service, int>(\"Priority\"", "new DataGrid<Service, string>(services, static s => s.Name) { Name = \"Services\", Columns = { new TextColumn<Service>(\"Name\", static s => s.Name) { Width = Track.Share(1) }, new NumberColumn<Service, int>(\"Priority\""),
            (" : \"Use 0 to 9.\",\n}", " : \"Use 0 to 9.\",\n} } }")), 420, steps: static app =>
        {
            var grid = app.Find(Role.Grid, "Services").Bounds;
            app.MovePointer(new PointF64(grid.Right - 24, grid.Top + 90));
            app.PointerDown();
            app.PointerUp();
            app.PointerDown();
            app.PointerUp();
        }),
        Part("trees", new Example("trees", 1), steps: static app => app.Find(Role.TreeItem, "Projects").Expand()),
        Part("trees-parts", new Example("trees", 3), 360, steps: static app => { app.Find(Role.TreeItem, "Low Tide").Expand(); app.Find(Role.TreeItem, "Draw the curve").Hover(); }),
        Part("trees-checks", new Example("trees", 6), steps: static app => app.Find(Role.TreeItem, "Editor").Expand()),
        Part("trees-move", new Example("trees", 7), 360, steps: static app =>
        {
            app.Find(Role.TreeItem, "Water").Expand();
            app.FinishMotion();
            app.Find(Role.TreeItem, "Boat").Hover();
            app.PointerDown();
            var place = app.Find(Role.TreeItem, "Back wave").Bounds;
            app.MovePointer(new PointF64(place.Left + 30, place.Top + 8));
            app.MovePointer(new PointF64(place.Left + 28, place.Top + 3));
        }),
        Part("tree-pages", new Example("trees", 11,
            ("Task.FromResult(new Page", "start > 0 ? new TaskCompletionSource<Page<Box>>().Task : Task.FromResult(new Page"),
            ("request.Start, request.Count, cancel))),", "request.Start, request.Count, cancel)) { PageSize = 4 }),")), 420, 260, static app =>
        {
            app.Find(Role.TreeItem, "Archive").Expand();
            app.Advance(TimeSpan.FromSeconds(1));
        }),
        Part("charts", new Example("charts", 0,
            ("packages.Add(DateTimeOffset.UtcNow, 24.3);", $"for (var i = 0; i < 180; i++) packages.Add(new DateTimeOffset(2026, 7, 9, 16, 17, 0, TimeSpan.Zero).AddSeconds(i), 17 + ({Wave}) * .7);"),
            ("images.Add(DateTimeOffset.UtcNow, 11.8);", $"for (var i = 0; i < 180; i++) images.Add(new DateTimeOffset(2026, 7, 9, 16, 17, 0, TimeSpan.Zero).AddSeconds(i), 7 + i * .03 + ({Wave}) * .2);")), 600),
        Part("charts-bars", new Example("charts", 2)),
        Part("live-values", new Example("live-values", 0, ("load.Add(37);", $"load.Fill([.. Enumerable.Range(0, 60).Select(static i => 34 + ({Wave}) * 2)]);")), 420),
        Part("live-values-sparkline", new Example("live-values", 2, ("BindableList<Service> services = [new(\"audio\", new LiveHistory(TimeSpan.FromMilliseconds(200), 60)), new(\"network\", new LiveHistory(TimeSpan.FromMilliseconds(200), 60))];",
            $"LiveHistory Load(int start) {{ var load = new LiveHistory(TimeSpan.FromMilliseconds(200), 60); load.Fill([.. Enumerable.Range(start, 60).Select(static i => 45 + ({Wave}) * 3)]); return load; }}\nBindableList<Service> services = [new(\"audio\", Load(0)), new(\"network\", Load(40))];")), 420),
        Part("gauges", new Example("gauges", 0), steps: static app => app.Advance(TimeSpan.FromMilliseconds(700))), // A spinner waits before it shows itself
        Part("gauges-kinds", new Example("gauges", 2)),
        Part("gauges-looks", new Example("gauges", 3)),
        Part("gauges-own-look", new Example("gauges", 0) { Code = "new ProgressBar { Name = \"Copied\", Value = .5, Look = new StairsLook(), Height = 32, Width = 240 }" }),
        Part("canvas", new Example("canvas", 1)),
        Part("text", new Example("text", 0)),
        Part("documents", new Example("documents", 0)),
        Part("images", new Example("images", 0, ("photos/alps.jpg", "Pictures/first-light.jpg"))),
        Part("icons", new Example("icons", 0)),
        Part("logs", new Example("logs", 0, ("new LogDocument()", "new LogDocument(Application.Current.TimeProvider)")), 520),
        Part("code-editor", new Example("code-editor", 0), height: 170, hasPlates: true),
        Part("code-editor-notes", new Example("code-editor", 2, ("editor.SetNotes(\"compiler\",", "var shown = new Plate(editor) { Padding = default, Height = 84 };\neditor.SetNotes(\"compiler\",")), 360, hasPlates: true),

        // Themes and styling
        Part("colors", new Example("colors", 0)),
        Part("colors-setting", new Example("colors", 2)),
        After("own-theme", static () => new Window("Profile") { Content = Profile() }, new Example("own-theme", 0), 420, 210),
        Part("own-theme-button", new Example("own-theme", 1)),
        Part("own-renderer", new Example("own-renderer", 1), steps: static app => app.Find(Role.Button, "Copy").Hover()),
        Part("own-renderer-rail", new Example("own-renderer", 3), steps: static app => app.Find(Role.Button, "Inbox").Hover()),
        Part("own-control", new Example("own-control", 1), 260, hasPlates: true),
        Part("own-control-rating", new Example("own-control", 3)),
        Part("motion", new Example("motion", 0), hasPlates: true, steps: static app =>
        {
            app.Find(Role.Button, "Details").Click();
            app.FinishMotion();
            app.Find(Role.Button, "Details").Click();
            app.Advance(TimeSpan.FromMilliseconds(110));
        }, isMoving: true),

        // Accessibility and localization
        View("readable", static () => Row(Look("Normal", null), Look("High contrast", Theme.Marcato), Look("Text at 200 %", null, textScale: 2)), 920, hasPlates: true),
        Part("readable-status", new Example("readable", 1)),
        Part("screen-readers", new Example("screen-readers", 0) { Code = "new Battery { Percent = 66 }.Name(\"Battery\").Width(120).Height(48)" }),
        Part("languages", new Example("languages", 0), culture: "de-DE"),
        After("languages-rtl", static () => new Window("Dateien") { Content = new Example("languages", 0).Create().Margin(new InsetsF64(16)) }, new Example("languages", 5, s_window), 320, 190, culture: "de-DE"),

        // Background work and errors
        Part("threads", new Example("threads", 2, ("new Report(path, 1));", "new Report(path, 1204));"))),
        After("long-work", static () => new Window("Photos") { Content = new Example("lists", 5, s_photos).Create().Margin(new InsetsF64(16)).Stretch() }, new Example("long-work", 0,
            ("Visual view = new TextBlock(\"Photos\");", $"Visual view = {MainWindow}.Content!;"),
            ("string[] photos = [\"beach.jpg\", \"forest.jpg\"];", "string[] photos = [\"beach.jpg\", \"forest.jpg\", \"harbor.jpg\", \"lake.jpg\", \"dunes.jpg\"];"),
            s_slowCopy, s_waitFirst), 520, 280, CopyPhotos),
        After("long-work-list", static () => new Window("Tasks") { Content = new TaskList { Margin = new InsetsF64(16) } }, new Example("long-work", 0,
            ("Visual view = new TextBlock(\"Photos\");", $"Visual view = {MainWindow}.Content!;"),
            ("string[] photos = [\"beach.jpg\", \"forest.jpg\"];", "string[] photos = [\"beach.jpg\", \"forest.jpg\", \"harbor.jpg\", \"lake.jpg\", \"dunes.jpg\"];"),
            ("var copy = BackgroundTask.Start", "BackgroundTask.Start(view, \"Read the catalog\", static task => Task.CompletedTask);\nvar copy = BackgroundTask.Start"),
            s_slowCopy, s_waitFirst), 440, 240, CopyPhotos),

        // Testing and debugging
        App("errors", new Example("errors", 0, ("Task WriteAsync() => Task.CompletedTask;", "Task WriteAsync() => Task.FromException(new IOException(\"The disk is full.\"));"),
            (".IsVisible(() => problem.Value != \"\");", ".IsVisible(() => problem.Value != \"\");\nvar editor = new Window(\"Letter\") { Content = new VStack(save, message) { Padding = new InsetsF64(16), Spacing = 12 } };")), 420, 180, static app => app.Find(Role.Button, "Save").Click()),
        // Use the example's path and message, not a local file or the system's translated exception.
        App("errors-component", new Example("errors", 0,
            ("File.ReadAllText(path.Value)", "throw new DirectoryNotFoundException($\"Could not find a part of the path '{path.Value}'.\")")) { Code = "new Window(\"Files\") { Background = ThemeColor.Chassis, Content = new VStack(new TextBlock(\"notes.txt\") { Kind = TextKind.Title }, new Preview(new State<string>(\"/home/ada/notes.txt\"))) { Spacing = 12, Padding = new InsetsF64(16) } }" }, 480, 260, showsFailedParts: true),
        After("diagnostics", static () => new Window("Services") { Content = Services() }, new Example("diagnostics", 0), 640, 420, static app =>
        {
            app.PressKey(Key.F12);
            Wait(app, 1);
        }, hasTools: true),
        new InspectorShot("inspector"),
        App("agents", static () => new Window("Profile") { Content = Profile() }, 420, 220, static app => PointAt(app, "#save"), hasTools: true),
        View("test-pictures", static () => Pictures(), 520, hasPlates: true),
        View("test-pictures-states", static () => Picture(OnOtherThread(static () => StateSheet.Capture(static () => new Button("Save")))), 900),
    ];

    // The letters below the title bar
    private const string Letters = """
        Visual letters = new VStack(Letter("Ada", "The engine, part two"), Letter("Grace", "A moth in relay 70"), Letter("Alan", "Can we meet on Friday?")) { Padding = new InsetsF64(16), Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch };
        Visual Letter(string from, string subject) => new HStack(new TextBlock(from) { Width = 80 }, new TextBlock(subject) { Color = ThemeColor.InkSoft });
        """;

    /// <summary>
    /// Lets the work of the examples run until it copies the third photo. It runs on another thread, so the clock moves only when this thread waits for it: <see cref="s_waitFirst"/> begins the wait
    /// before it tells the name of the photo.
    /// </summary>
    private static void CopyPhotos(TestApplication app)
    {
        foreach (var (photo, seconds) in new[] { ("beach.jpg", 2), ("forest.jpg", 2), ("harbor.jpg", 1) })
        {
            app.WaitUntil(() => app.Application.BackgroundTasks.All(task => task.State == BackgroundTaskState.Done || task.Detail == photo));
            Wait(app, seconds);
        }
    }

    /// <summary>Lets an app work for some seconds, so that its code goes on after each wait.</summary>
    private static void Wait(TestApplication app, int seconds)
    {
        for (var i = 0; i < seconds * 10; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(100));
            app.Turn();
        }
    }

    /// <summary>Lets an agent with the name Claude bring its pointer to a node, over a connection as that of the tools.</summary>
    private static void PointAt(TestApplication app, string node)
    {
        var (one, two) = JsonRpcMemoryTransport.CreatePair();
        McpEndpoint.Serve(app.Application, one, new McpEndpointOptions());
        var connection = new JsonRpcConnection(two);
        connection.Start();
        var agent = connection.GetClient<IInspectedApp>();
        WaitFor(agent.IntroduceAsync(new AgentRequest("Claude")));
        WaitFor(agent.InputAsync(new InputRequest(InputKind.Hover, node) { Pace = InputPace.Now }));

        void WaitFor(Task task)
        {
            while (!task.IsCompleted)
            {
                app.Turn();
                Thread.Sleep(1);
            }

            task.GetAwaiter().GetResult();
            app.Turn();
        }
    }

    private static HStack Row(params ReadOnlySpan<Visual> visuals) => new(visuals) { Spacing = 20 };

    /// <summary>Creates the same small form in another look.</summary>
    private static VStack Look(string name, Theme? theme, Skin? skin = null, double textScale = 1)
    {
        var form = new Plate(new VStack(
            new TextBlock("Backup") { Kind = TextKind.Title },
            new TextBlock("Last run: today, 9:40") { Color = ThemeColor.InkSoft },
            new CheckBox("Every night").IsOn(new State<bool>(true)),
            new Slider(new State<double>(.6)) { Name = "Speed", HorizontalAlignment = HorizontalAlignment.Stretch },
            new HStack(new Button("Start").Primary(), new Button("Cancel")) { Spacing = 8 }) { Spacing = 12 }) { Padding = new InsetsF64(16) };
        form.Use((theme ?? Application.Current.Theme) with { TextScale = textScale });
        if (skin is not null)
        {
            form.Use(skin);
        }

        return new VStack(form, new TextBlock(name) { Kind = TextKind.Caption, HorizontalAlignment = HorizontalAlignment.Center }) { Spacing = 8 };
    }

    /// <summary>Creates something for the window behind a menu or a dialog.</summary>
    private static ListView<(string Name, int Memory), string> Services()
        => new(new BindableList<(string Name, int Memory)>([("audio.engine", 212), ("audio.mixer", 96), ("network", 48), ("storage", 130)]), static service => service.Name)
        { ItemContent = static (service, _) => new HStack(
            new TextBlock(() => service.Value.Name).Grow(1), new TextBlock(() => $"{service.Value.Memory} MiB")), Name = "Services", Margin = new InsetsF64(12) };

    private static Window Notes() => new("notes.txt")
    {
        Content = new TextArea { Name = "Text", Text = "Buy milk\nCall Ada about the engine\nWater the plants", Margin = new InsetsF64(12) }.Stretch(),
    };

    private static Form Profile() => new(
        new Field("Name", new TextBox { Text = "Ada" }),
        new Field("News", new Switch("Send me an e-mail").IsOn(new State<bool>(true))),
        new Field("", new HStack(new Button("Save").Primary().Id("save")))) { Padding = new InsetsF64(16) };

    private static Image Picture(Bitmap bitmap) => new(bitmap) { Width = bitmap.Size.Width / 2d, Height = bitmap.Size.Height / 2d };

    // An app cannot run on the thread of another one
    private static T OnOtherThread<T>(Func<T> run) => Task.Factory.StartNew(run, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default).GetAwaiter().GetResult();

    /// <summary>Creates the two pictures that a test takes of the first app.</summary>
    private static HStack Pictures()
    {
        var theme = Application.Current.Theme;
        var (window, button) = OnOtherThread(() =>
        {
            using var app = new TestApplication(() =>
            {
                Application.Current.Use(theme);
                return new Example("first-app", 0) { Code = "var window = MainWindow.Create();" }.Run().OfType<Window>().First();
            }, Shot.Desktop with { Scale = 2 });
            return (app.Capture(), app.Find(Role.Button, "Click").Capture());
        });
        return Row(Picture(window), Picture(button));
    }
}

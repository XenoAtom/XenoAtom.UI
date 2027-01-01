// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Pages;
using Gallery.Samples;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using IconList = XenoAtom.UI.Icons;

namespace Shots;

/// <summary>What the overview shows of the controls whose sample says little on 320 x 200, such as a button that opens a window.</summary>
internal static class ControlCards
{
    /// <summary>Shows some parts of a sample, without the buttons and texts that try it.</summary>
    public static Func<Visual> Only(Func<Visual> sample, params int[] shown) => () =>
    {
        var panel = (Panel)sample();
        for (var i = 0; i < panel.Children.Length; i++)
        {
            panel.Children[i].IsVisible = shown.Contains(i);
        }

        return panel;
    };

    public static Visual Buttons() => new HStack(new Button("Save").Primary(), new Button("Discard"), new Button("Delete").Kind(ButtonKind.Danger)) { Spacing = 8 };

    public static Visual Commands()
    {
        var save = new Command("Save", static () => { }) { Icon = IconList.Save, Gesture = KeyGesture.Primary(Key.S) };
        var print = new Command("Print…", static () => { }) { Icon = IconList.Print, Gesture = KeyGesture.Primary(Key.P) };
        var menu = new Menu(new MenuItem(save), new MenuItem(print));
        var file = new Button("File");
        return new HStack(new Button(save), file.Click(() => menu.Open(file))) { Spacing = 8 };
    }

    public static Visual Work() => Only(TreeWorkSample.Create, 0)();

    /// <summary>The first project, with as many rows as a card has room for.</summary>
    public static Visual WorkCard()
    {
        var work = Work();
        var tree = (TreeView<Work, Work>)((Panel)work).Children[0];
        var open = tree.Selection.Keys.Single();
        tree.Expanded.Clear();
        tree.Expanded.Add(open.Parent!);
        (tree.MinWidth, tree.Height) = (316, 230);
        return work;
    }

    public static Visual Tools() => new Plate(new ToolBar(
        [Tool("Write", IconList.Edit), Tool("Undo", IconList.Undo), Tool("Copy", IconList.Copy)],
        [Tool("Star", IconList.Star, isChecked: true), Tool("Search", IconList.Search)])) { Padding = new InsetsF64(5), HorizontalAlignment = HorizontalAlignment.Start };

    public static Visual MenuButton()
    {
        var menu = new Menu(
            new MenuItem("Copy", static () => { }).Icon(IconList.Copy), new MenuItem("Paste", static () => { }).Icon(IconList.Paste), new MenuSeparator(),
            new MenuItem("Send to", new MenuItem("Mail", static () => { }), new MenuItem("Printer", static () => { })), new MenuItem("Remove", static () => { }) { IsDanger = true, Icon = IconList.Trash });
        var button = new Button("Edit");
        return button.Click(() => menu.Open(button));
    }

    public static Visual Install() => new SplitButton("Install", new Menu(new MenuItem("Install for all users", static () => { }), new MenuItem("Download only", static () => { }))) { Kind = ButtonKind.Primary, MenuName = "More ways to install" };

    public static Visual Rate() => new HStack(
        new TextBlock("Sample rate") { VerticalAlignment = VerticalAlignment.Center },
        new Select<int>(new State<int>(48000), static rate => $"{rate / 1000.0} kHz", 44100, 48000, 96000, 192000) { Name = "Sample rate" }) { Spacing = 32 }; // The open list is wider than the control

    public static Visual Cities() => new ComboBox<string>(new State<string>("Kyoto"), ["Aachen", "Bergen", "Genève", "Kyoto", "Oslo"]) { Name = "City", Width = 220 };

    public static Visual Description() => new TextArea
    {
        Name = "Description", Width = 300, MinRows = 5, MaxLength = 280,
        Text = "Export asks where the file goes, and remembers it.\n\nDone when the last folder is there again after a restart.",
    };

    public static Visual Drop() => new DropZone("Drop files to send them") { Hint = "Of any kind, as many as you like", Width = 300, Height = 196 };

    public static Visual Day() => new DatePicker(new State<DateOnly>(new DateOnly(2027, 1, 7))) { Name = "From", Width = 250 };

    public static Visual Gauges() => new HStack(
        Ring("CPU", ThemeColor.Chart2, .34, Ring("Memory", ThemeColor.Chart1, .39, Ring("Disk", ThemeColor.Chart5, .71, null))).Width(150),
        new Gauge { Name = "Memory in use", Value = 12.4, Maximum = 32, Unit = "GiB", CautionFrom = 24, FaultFrom = 29, MarkDistance = 8, Width = 150 }) { Spacing = 24 };

    public static Visual Chart()
    {
        var (median, slowest) = (new ChartData(), new ChartData());
        for (var minute = 0; minute < 24 * 60; minute += 5)
        {
            var hour = minute / 60d;
            var traffic = .08 + (.55 * Bell(hour, 12.5, 3.2)) + (.7 * Bell(hour, 19.6, 1.9));
            var time = new DateTimeOffset(2026, 12, 30, 0, 0, 0, TimeSpan.Zero).AddMinutes(minute);
            median.Add(time, 40 + (90 * traffic));
            slowest.Add(time, 90 + (260 * traffic));
        }

        return new LineChart
        {
            Name = "Time of an answer", XAxis = new TimeAxis(), ValueAxis = { Unit = "ms" }, Width = 330, Height = 200,
            Series = { new LineSeries("median", median) { Color = ThemeColor.Chart6 }, new LineSeries("slowest", slowest) { Color = ThemeColor.Chart2, IsFilled = true } },
        };

        static double Bell(double hour, double at, double width) => Math.Exp(-Math.Pow((hour - at) / width, 2));
    }

    public static Visual Tasks()
    {
        var button = new Button("Copy 40 takes");
        button.Click(() => BackgroundTask.Start(button, "Copy 40 takes", static async task =>
        {
            task.Report(26, 40, "Take 27.wav");
            await Task.Delay(Timeout.Infinite, task.CancellationToken);
        }));
        return new VStack(button, new TaskList()) { Spacing = 12, Width = 300 };
    }

    public static Visual Switches() => new VStack(
        new Switch("Share with this network", "Others see this computer") { IsOn = true, HorizontalAlignment = HorizontalAlignment.Stretch },
        new Switch("Do not disturb") { HorizontalAlignment = HorizontalAlignment.Stretch },
        new Switch("Follow the system") { IsOn = true, HorizontalAlignment = HorizontalAlignment.Stretch }) { Spacing = 14, Width = 256 };

    public static Visual Sliders() => new VStack(
        new Slider(new State<double>(.72)) { Name = "Bass", Width = 250 },
        new Slider(new State<double>(.35)) { Name = "Middle", Width = 250, Color = ThemeColor.Chart1 },
        new Slider(new State<double>(.55)) { Name = "Treble", Width = 250, Color = ThemeColor.Chart6 }) { Spacing = 24 };

    public static Visual Colors() => new ColorPanel(new State<Color>(Color.Parse("#C25B3F"))) { Models = [ColorModel.Hsv], HasAlpha = false, Width = 240 };

    public static Visual Password()
    {
        var box = new PasswordBox { Name = "Password", Width = 240 };
        box.Set("correct horse");
        return box;
    }

    public static Visual Icons() => new WrapStack([.. ((IconData[])
    [
        IconList.Star, IconList.Sound, IconList.Palette, IconList.Mobile, IconList.Book,
        IconList.Bug, IconList.Flag, IconList.Card, IconList.Users, IconList.Settings,
        IconList.Message, IconList.Search, IconList.Wave, IconList.Lock, IconList.Folder,
    ]).Select(static icon => new Icon(icon) { Width = 30, Height = 30 })]) { Spacing = 24, LineSpacing = 22, Width = 250 };

    public static Visual Lamps() => new VStack(
        new Lamp("Running", LampState.Ok), new Lamp("Starting", LampState.Busy), new Lamp("Almost full", LampState.Caution), new Lamp("Failed", LampState.Fault)) { Spacing = 14 };

    public static Visual Progress() => new VStack(
        Bar(ProgressBarLooks.Wave, .64, ThemeColor.Chart2), Bar(ProgressBarLooks.Blocks, .78, ThemeColor.Chart1), Bar(ProgressBarLooks.Stripes, .42, ThemeColor.Chart4),
        Bar(ProgressBarLooks.Percent, .71, ThemeColor.Chart6)) { Spacing = 20, Width = 260 };

    public static Visual Spinners() => new VStack(
        Row(SpinnerLooks.Orbit, SpinnerLooks.Equalizer, SpinnerLooks.Grid, SpinnerLooks.Spokes),
        Row(SpinnerLooks.Ripple, SpinnerLooks.Wave, SpinnerLooks.Segments, SpinnerLooks.Voice)) { Spacing = 26 };

    private static HStack Row(params ReadOnlySpan<SpinnerLook> looks)
    {
        var row = new HStack { Spacing = 24 };
        foreach (var look in looks)
        {
            row.Add(new VStack(new Spinner { Look = look, Color = ThemeColor.Ink, HorizontalAlignment = HorizontalAlignment.Center }.Height(36)) { Width = 48 });
        }

        return row;
    }

    public static Visual Keys()
    {
        var voice = new SynthVoice();
        voice.Key.Value = 4;
        var keys = new Canvas { Name = "Keys", Extent = new RectF64(0, 0, 7 * PianoKey.Wide, PianoKey.Long), ShowsAll = true, Height = 150, Width = 280 };
        foreach (var isBlack in (bool[])[false, true])
        {
            for (var i = 0; i < 12; i++)
            {
                var number = i;
                if (i is 1 or 3 or 6 or 8 or 10 == isBlack)
                {
                    keys.Nodes.Add(new PianoKey(i, isBlack, voice).IsDown(() => voice.Key.Value == number));
                }
            }
        }

        return keys;
    }

    public static Visual Stacks() => new VStack(
        new HStack(Tile("1"), Tile("2"), Tile("3")) { Spacing = 8 },
        new HStack(Tile("4", 124), Tile("5")) { Spacing = 8 }) { Spacing = 8 };

    public static Visual Cells() => new Grid { ColumnSpacing = 8, RowSpacing = 8, Width = 256 }.Columns(Track.Share(1), Track.Share(1), Track.Share(1))
        .Cell(0, 0, 1, 2, Tile("Over two", double.NaN)).Cell(0, 2, 2, 1, Tile("Down two", double.NaN)).Cell(1, 0, Tile("1", double.NaN)).Cell(1, 1, Tile("2", double.NaN));

    public static Visual Letters() => InArea(new Window("Letters")
    {
        Width = 264, Height = 132, TitleBar = new TitleBar { Icon = new Icon(IconList.Message), Subtitle = "Inbox" }, Content = new TextBlock("Drag the window by its title.").Margin(16),
    });

    public static Visual Note() => InArea(new Window("Another name")
    {
        Width = 240, Height = 132, Content = new VStack(new TextBox { Name = "Name", Text = "Mika", Width = 200 }, new Button("Take it").Primary()) { Spacing = 12, Padding = new InsetsF64(16) },
    });

    public static Visual Sheets() => InArea(
        new Window("Sheet 1") { Width = 190, Height = 104, Content = new TextBlock("Drag my title.").Margin(12) },
        new Window("Sheet 2") { Width = 190, Height = 104, Content = new TextBlock("Drag my title.").Margin(12) });

    public static Visual Menus() => new MenuBar(new MenuBarItem("File"), new MenuBarItem("Edit"), new MenuBarItem("View"), new MenuBarItem("Help")) { UsesSystemMenu = false };

    public static Visual Message() => new Plate(new HStack(new TextBlock("The take is removed"), new Button("Undo").Kind(ButtonKind.Quiet)) { Spacing = 20 }) { Padding = new InsetsF64(16, 8) };

    private static ProgressBar Bar(ProgressBarLook look, double value, ThemeColor color) => new() { Name = "Copying", Look = look, Value = value, Color = color, HorizontalAlignment = HorizontalAlignment.Stretch };

    private static Gauge Ring(string name, ThemeColor color, double value, Gauge? inner)
        => new() { Name = name, Value = value, Color = color, Kind = GaugeKind.Band, Arc = GaugeArc.FromTop, ShowsName = true, Content = inner };

    private static Command Tool(string name, IconData icon, bool isChecked = false)
    {
        var tool = new Command(name, static () => { }) { Icon = icon };
        return isChecked ? new Command(name, static () => { }) { Icon = icon, CheckedWhen = static () => true } : tool;
    }

    private static Plate Tile(string text, double width = 58) => new(new TextBlock(text) { HorizontalAlignment = HorizontalAlignment.Center }) { Width = width, Padding = new InsetsF64(12), HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };

    private static WindowArea InArea(params ReadOnlySpan<Window> windows)
    {
        var area = new WindowArea { Width = 280, Height = 160 };
        foreach (var window in windows)
        {
            area.Show(window);
        }

        return area;
    }
}

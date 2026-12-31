// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Code;
using Gallery.Pages;
using Pictures;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace Shots;

/// <summary>A color of the website. A tile has it as its ground, and the page around the tile too, so the picture has no edge.</summary>
/// <param name="Dark">The ground in the dark mode.</param>
/// <param name="Light">The ground in the light mode.</param>
/// <param name="DarkAccent">The accent of the controls in the dark mode, which stands out from the ground.</param>
/// <param name="LightAccent">The accent of the controls in the light mode.</param>
internal sealed record Hue(string Dark, string Light, string DarkAccent, string LightAccent)
{
    // The same values are in site/.lunet/css/ui.scss.
    public static readonly Hue Azure = new("#0B46A8", "#8CC8FF", "#FFB52E", "#7A2BE0");
    public static readonly Hue Ember = new("#A83A00", "#FFB067", "#1A9BFF", "#0B5BE0");
    public static readonly Hue Rose = new("#9B1348", "#FFA3BD", "#1A9BFF", "#0B5BE0");

    // A dark yellow is a brown, so this one is bright in both modes, with light controls on it.
    public static readonly Hue Gold = new("#FFCB3D", "#FFD84D", "#8A3FE0", "#7A2BE0");
    public static readonly Hue Violet = new("#5426A6", "#CBB0FF", "#FF8A3B", "#D34A00");
    public static readonly Hue Mint = new("#07603F", "#84E3B5", "#FF5C9E", "#C81E68");
    public static readonly Hue Teal = new("#005A6E", "#7FDCEB", "#FFB52E", "#B3261E");
}

/// <summary>Controls on a colored ground, for the front page.</summary>
internal static class TileShots
{
    private static readonly ValueScale s_level = ValueScale.Decibels;

    public static IEnumerable<Shot> All =>
    [
        Create("tile-dials", Hue.Ember, 460, 300, static () => new HStack(
            Knob("Drive", new Dial(new State<double>(.62)) { Color = ThemeColor.Chart1, Width = 72 }, "62 %"),
            new Dial(new State<double>(-9)) { Name = "Volume", Minimum = -60, Maximum = 6, Scale = s_level, MarkDistance = 6, ShowsValue = true, Format = static value => $"{value:0.0} dB", Color = ThemeColor.Ink, Width = 176 },
            Knob("Balance", new Dial(new State<double>(24)) { Minimum = -100, Maximum = 100, FillFrom = 0, Color = ThemeColor.Chart1, Width = 72 }, "24 right")) { Spacing = 22 }),
        Create("tile-rings", Hue.Violet, 300, 300, static () => Ring("CPU", .62, ThemeColor.Chart2, Ring("Memory", .41, ThemeColor.Chart6, Ring("Disk", .83, ThemeColor.Chart4, null))).Width(236)),
        Create("tile-needles", Hue.Azure, 460, 300, static () => new HStack(
            new VStack(Needle("Left", -4), Needle("Right", -7.5)) { Spacing = 14 },
            Strip("L", -5), Strip("R", -9)) { Spacing = 20 }),
        Create("tile-keys", Hue.Rose, 620, 220, static () =>
        {
            var voice = new SynthVoice();
            voice.Key.Value = 7;
            var keys = new Canvas { Name = "Keys", Extent = new RectF64(0, 0, 14 * PianoKey.Wide, PianoKey.Long), ShowsAll = true, Height = 180, HorizontalAlignment = HorizontalAlignment.Stretch };
            foreach (var isBlack in (bool[])[false, true])
            {
                for (var i = 0; i < 24; i++)
                {
                    var number = i;
                    if (i % 12 is 1 or 3 or 6 or 8 or 10 == isBlack)
                    {
                        keys.Nodes.Add(new PianoKey(i, isBlack, voice).IsDown(() => voice.Key.Value == number));
                    }
                }
            }

            return keys;
        }),
        Create("tile-chart", Hue.Mint, 620, 300, static () => new LineChart
        {
            Name = "Visitors",
            XAxis = new TimeAxis(),
            Height = 250,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Series =
            {
                new LineSeries("this week", CreateVisitors(1, 820)) { IsFilled = true, Color = ThemeColor.Accent },
                new LineSeries("last week", CreateVisitors(5, 560)) { Color = ThemeColor.Ink },
            },
        }),
        Create("tile-progress", Hue.Gold, 460, 300, static () => new VStack(
            Bar(ProgressBarLooks.Wave, .64, ThemeColor.Chart5), Bar(ProgressBarLooks.Blocks, .78, ThemeColor.Chart1), Bar(ProgressBarLooks.Stripes, .42, ThemeColor.Chart3),
            Bar(ProgressBarLooks.Dots, .56, ThemeColor.Ink), Bar(ProgressBarLooks.Percent, .71, ThemeColor.Chart6)) { Spacing = 26, Width = 380 }),
        Create("tile-choices", Hue.Azure, 360, 300, static () => new VStack(
            new SegmentedControl<string>(new State<string>("Week"), "Day", "Week", "Month") { Name = "Show" },
            new Switch("Do not disturb").IsOn(new State<bool>(true)).HorizontalAlignment(HorizontalAlignment.Stretch),
            new Switch("Share with this network").IsOn(new State<bool>(false)).HorizontalAlignment(HorizontalAlignment.Stretch),
            new CheckBox("Remember this window").IsOn(new State<bool>(true)),
            new Slider(new State<double>(.66)) { Name = "Light", HorizontalAlignment = HorizontalAlignment.Stretch },
            new HStack(new Button("Save").Primary(), new Button("Cancel")) { Spacing = 8 }) { Spacing = 16, Width = 280 }),
        Create("tile-code", Hue.Violet, 620, 300, static () =>
        {
            const string Code = """
                var count = new State<int>(0);

                return new VStack(
                    new TextBlock(() => $"Clicked {count.Value} times"),
                    new Button("Click")
                        .Primary()
                        .Click(() => count.Value++))
                    .Spacing(12);
                """;
            return new Plate(new CodeEditor(new TextDocument(Code)) { Name = "Code", Height = 214, Colorizer = CSharpColorizer.Default }) { Padding = new InsetsF64(0, 8), Width = 550 };
        }),
        Create("tile-photos", Hue.Rose, 620, 420, static () => new TileView<SamplePhoto, string>(
            new BindableList<SamplePhoto>(SamplePhoto.All), static photo => photo.Path, static photo => new Image().Fit(ImageFit.Cover).Path(() => photo.Value.Path).Name(() => photo.Value.Description))
        {
            Name = "Photo wall", ItemText = static photo => photo.Name, ItemShape = static photo => photo.Shape, TilePadding = default, Spacing = 6, RowHeight = 126, Height = 420, Width = 620,
        }, padding: 0),
        Create("tile-date", Hue.Mint, 340, 420, static () => new VStack(new DatePicker(new State<DateOnly>(new DateOnly(2026, 7, 9))) { Name = "Day", Width = 260, HorizontalAlignment = HorizontalAlignment.Center }) { VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new InsetsF64(16) },
            static app =>
            {
                app.Find(Role.DatePicker, "Day").Expand();
            }),
        Create("tile-spinners", Hue.Ember, 460, 300, static () => new WrapStack([.. ((SpinnerLook[])
        [
            SpinnerLooks.Orbit, SpinnerLooks.Comet, SpinnerLooks.Equalizer, SpinnerLooks.Grid, SpinnerLooks.Spokes, SpinnerLooks.Ripple, SpinnerLooks.Wave, SpinnerLooks.Segments,
            SpinnerLooks.Metronome, SpinnerLooks.Fold, SpinnerLooks.Sweep, SpinnerLooks.Voice,
        ]).Select(static look => new Spinner { Look = look, Color = ThemeColor.Ink }.Height(56))]) { Spacing = 40, LineSpacing = 30, Width = 392 }, static app => app.Advance(TimeSpan.FromMilliseconds(620))),
        Create("tile-bars", Hue.Mint, 460, 300, static () => new BarChart<(string Name, double Value)>(
            new BindableList<(string Name, double Value)>([("Mon", 42), ("Tue", 58), ("Wed", 51), ("Thu", 77), ("Fri", 64), ("Sat", 31), ("Sun", 24)]), static day => day.Name)
        {
            Name = "Orders", Height = 240, HorizontalAlignment = HorizontalAlignment.Stretch, Series = { new BarSeries<(string Name, double Value)>("orders", static day => day.Value) { Color = ThemeColor.Accent } },
        }),
    ];

    private static Shot Create(string name, Hue hue, double width, double height, Func<Visual> create, Action<TestApplication>? steps = null, double padding = 24) => new Shot<bool>(name, () =>
    {
        var application = Application.Current;
        var isDark = application.Theme.Mode == ThemeMode.Dark;
        application.Use((hue == Hue.Gold ? Theme.Aubade : application.Theme).WithAccent(Color.Parse(isDark ? hue.DarkAccent : hue.LightAccent)));
        var content = create();
        return (new Window(name)
        {
            FrameKind = WindowFrameKind.None,
            Background = new ThemeColor(Color.Parse(isDark ? hue.Dark : hue.Light)),
            Content = new ZStack(content.HorizontalAlignment == HorizontalAlignment.Stretch ? content : content.HorizontalAlignment(HorizontalAlignment.Center).VerticalAlignment(VerticalAlignment.Center)) { Padding = new InsetsF64(padding), HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch },
        }, true);
    }, (app, _) => steps?.Invoke(app)) { Size = new SizeF64(width, height), Widths = [(int)width, (int)width * 2], Quality = 84 };

    private static VStack Knob(string name, Dial dial, string text) => new(
        new TextBlock(name).HorizontalAlignment(HorizontalAlignment.Center),
        dial.Name(name).HorizontalAlignment(HorizontalAlignment.Center),
        new TextBlock(text).Kind(TextKind.Numeric).HorizontalAlignment(HorizontalAlignment.Center)) { Spacing = 8, VerticalAlignment = VerticalAlignment.Center };

    private static Gauge Ring(string name, double value, ThemeColor color, Gauge? inner)
        => new() { Name = name, Value = value, Color = color, Kind = GaugeKind.Band, Arc = GaugeArc.FromTop, ShowsName = true, Content = inner };

    private static Gauge Needle(string name, double value)
        => new() { Name = name, Value = value, Minimum = -20, Maximum = 3, Unit = "VU", Kind = GaugeKind.Needle, Arc = GaugeArc.Flat, Scale = s_level, Marks = ValueMarks.At(-20, -10, -5, 0, 3), FaultFrom = 0, Width = 196 };

    private static VStack Strip(string sign, double value) => new(
        new Meter
        {
            Name = sign, Value = value, IsVertical = true, Minimum = -60, Maximum = 6, Unit = "dB", Scale = s_level, Height = 190, HorizontalAlignment = HorizontalAlignment.Center,
            Colors = ColorScale.Zones((-60, ThemeColor.Ok), (-12, ThemeColor.Caution), (0, ThemeColor.Fault)),
        },
        new TextBlock(sign).Kind(TextKind.Caption).HorizontalAlignment(HorizontalAlignment.Center)) { Spacing = 6 };

    private static ProgressBar Bar(ProgressBarLook look, double value, ThemeColor color) => new() { Name = "Copying", Look = look, Value = value, Color = color, HorizontalAlignment = HorizontalAlignment.Stretch };

    private static ChartData CreateVisitors(int seed, double most)
    {
        var (random, data) = (new Random(seed), new ChartData());
        for (var i = 0; i <= 7 * 24; i++)
        {
            var day = Math.Max(0, Math.Sin(((i % 24) - 6) / 18d * Math.PI));
            data.Add(new DateTimeOffset(2026, 7, 2, 0, 0, 0, TimeSpan.Zero).AddHours(i), most * (.12 + (.8 * day * (.7 + (.3 * Math.Sin(i / 31d))))) * (.94 + (.12 * random.NextDouble())));
        }

        return data;
    }
}

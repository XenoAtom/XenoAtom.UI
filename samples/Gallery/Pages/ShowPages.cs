// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Looks;
using Gallery.Samples;
using Gallery.Shell;
using Pictures;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Gallery.Pages;

/// <summary>What only shows something.</summary>
internal static class ShowPages
{
    private static readonly ColorScale s_zones = ColorScale.Zones((0, ThemeColor.Ok), (16, ThemeColor.Caution), (26, ThemeColor.Fault));
    private static readonly ColorScale s_blend = ColorScale.Blend((0, ThemeColor.Chart1), (16, ThemeColor.Chart5), (32, ThemeColor.Chart3));

    private const string Group = "Show";
    private const string Doc = "doc/display.md";
    private const string LiveDoc = "doc/live-values.md";

    public static GalleryPage[] All { get; } =
    [
        new("Image", Group, Icons.Image, "A photo or another image, from a file or from memory. It loads for the size in which it is shown, and the app never waits.")
        {
            Stage = CreateImageStage,
            Sample = ("ImageSample.cs", ImageSample.Create),
            Doc = Doc,
        },
        new("SVG", Group, Icons.Brush, "A drawing from an SVG file. It is made of shapes and not of pixels, so it is sharp at each size.")
        {
            Stage = SvgPage.CreateStage,
            Examples = SvgPage.Examples,
            Sample = ("SvgSample.cs", SvgSample.Create),
            Doc = Doc,
        },
        new("Lamp", Group, Icons.Power, "A small light with a word that says the state. The color is never alone.")
        {
            Stage = static () =>
            {
                var lamp = new Lamp("Running", LampState.Ok);
                return new Stage(lamp, Knob.Choice("State", lamp.Bind.State));
            },
            Examples =
            [
                new("All states", "Only a lamp for work that goes on shines.", static () => new WrapStack(
                    new Lamp("Stopped", LampState.Off),
                    new Lamp("Running", LampState.Ok),
                    new Lamp("Starting", LampState.Busy),
                    new Lamp("Almost full", LampState.Caution),
                    new Lamp("Failed", LampState.Fault)) { Spacing = 16, LineSpacing = 8 }),
            ],
            Sample = ("LampSample.cs", LampSample.Create),
            Doc = Doc,
        },
        new("Paragraph", Group, Icons.Text, "A text to read whose parts have different looks: strong, struck, code, a color, a link. All of it wraps as one text.")
        {
            Stage = static () =>
            {
                var paragraph = new Paragraph(
                    "Install the ",
                    new ParagraphRun("SDK") { IsStrong = true },
                    " and run ",
                    new ParagraphRun("dotnet build") { IsCode = true },
                    " once. The ",
                    new ParagraphRun("guide") { Link = new Uri("https://xenoatom.github.io") },
                    " says what to do when it ",
                    new ParagraphRun("fails") { Color = ThemeColor.Fault },
                    ".")
                {
                    Width = 260,
                    IsSelectable = true,
                };
                return new Stage(
                    paragraph,
                    Knob.Choice("Kind", paragraph.Bind.Kind),
                    Knob.Choice("TextAlign", paragraph.Bind.TextAlign),
                    Knob.Number("Width", paragraph.Bind.Width, 120, 360),
                    Knob.Switch("IsEnabled", paragraph.Bind.IsEnabled));
            },
            Sample = ("ParagraphSample.cs", ParagraphSample.Create),
            Keys = [("Tab", "Goes from link to link, and to a text that can be selected"), ("Enter, Space", "Opens the link"), ("Shift+arrows", "Selects"), ("Shift+Home, End", "Selects to the start or the end of the line"), ("Esc", "Selects nothing")],
            Doc = "doc/text.md",
        },
        new("Text selection area", Group, Icons.Text, "Lets the user select from any text in it to any other, as in a browser, and copy them.")
        {
            Stage = static () =>
            {
                var numbers = new VStack(new TextBlock("1"), new TextBlock("2")).SelectsText(false);
                var lines = new VStack(new TextBlock("dotnet restore"), new TextBlock("dotnet build"));
                var area = new TextSelectionArea(new VStack(
                    new Paragraph("Run both lines. The ", new ParagraphRun("guide") { Link = new Uri("https://xenoatom.github.io") }, " says what they do."),
                    new HStack(numbers, lines) { Spacing = 12 }) { Spacing = 8 }) { Width = 260 };
                return new Stage(
                    area,
                    Knob.Number("Width", area.Bind.Width, 160, 360),
                    Knob.Switch("IsEnabled", area.Bind.IsEnabled));
            },
            Examples =
            [
                new("Cells of a grid", "A tab stands between the texts of a row, so the copy fits into a spreadsheet.", static () => new TextSelectionArea(
                    new Grid { ColumnSpacing = 16, RowSpacing = 4 }
                        .Columns(Track.Auto, Track.Auto)
                        .Cell(0, 0, new TextBlock("Bass"))
                        .Cell(0, 1, new TextBlock("80 Hz"))
                        .Cell(1, 0, new TextBlock("Treble"))
                        .Cell(1, 1, new TextBlock("8 kHz")))),
                new("What uses the pointer keeps it", "The label of the button is not selected, and the text in the field alone.", static () => new TextSelectionArea(
                    new VStack(
                        new TextBlock("Before the button"),
                        new Button("Try it"),
                        new TextBox { Text = "A field", Name = "Name" },
                        new TextBlock("After the field")) { Spacing = 8, Width = 200 })),
            ],
            Sample = ("TextSelectionAreaSample.cs", TextSelectionAreaSample.Create),
            Keys = [("Tab", "Goes to the area, and to the links in it"), ("Shift+arrows", "Selects, from text to text"), ("Shift+Page up, Page down", "Selects by pages"), ("Esc", "Selects nothing")],
            Doc = "doc/text.md",
        },
        new("Key cap", Group, Icons.Keyboard, "Keys as a person finds them on the keyboard. A Mac shows signs, and the others words.")
        {
            Stage = static () => new Stage(new KeyCap(KeyGesture.Primary(Key.F, KeyModifiers.Alt))),
            Examples = [new("One after the other", null, static () => new KeyCap(KeyGesture.Primary(Key.K).Then(KeyGesture.Primary(Key.S))))],
            Sample = ("KeyCapSample.cs", KeyCapSample.Create),
            Doc = "doc/around.md",
        },
        new("Meter", Group, Icons.Battery, "A level against a limit as a bar, such as the memory in use. Its colors begin at fixed places, so the place alone says it too.")
        {
            Stage = static () =>
            {
                var meter = new Meter { Name = "Memory", Value = 12.4, Maximum = 32, Unit = "GiB", CautionFrom = 24, FaultFrom = 29, Width = 200 };
                return new Stage(
                    meter,
                    Knob.Number("Value", meter.Bind.Value, 0, 32),
                    Knob.Choice("CautionFrom", meter.Bind.CautionFrom, (Knob.NotSet, double.NaN), ("16", 16), ("24", 24)),
                    Knob.Choice("FaultFrom", meter.Bind.FaultFrom, (Knob.NotSet, double.NaN), ("20", 20), ("29", 29)),
                    Knob.Choice("FillFrom", meter.Bind.FillFrom, (Knob.NotSet, double.NaN), ("16", 16), ("32", 32)),
                    Knob.Choice("Target", meter.Bind.Target, (Knob.NotSet, double.NaN), ("20", 20)),
                    Knob.Switch("HoldsPeak", meter.Bind.HoldsPeak),
                    Knob.Choice("Trend", meter.Bind.Trend));
            },
            Examples =
            [
                new("Near the limit, and over it", "Only the marks that are over a limit have its color.", static () => new VStack(
                    new Meter { Name = "Disk of the system", Value = .42, CautionFrom = .75, FaultFrom = .9 },
                    new Meter { Name = "Disk of the photos", Value = .81, CautionFrom = .75, FaultFrom = .9 },
                    new Meter { Name = "Disk of the backups", Value = .97, CautionFrom = .75, FaultFrom = .9 }) { Spacing = 12, Width = 200 }),
                new("Nothing is measured", "Without a value it is empty, and a screen reader says so.", static () => new Meter { Name = "Disk that is gone", Value = double.NaN, Width = 200 }),
                new("A value that comes often", "A thin line stays for two seconds at the highest value.", static () =>
                {
                    var (level, step) = (new State<double>(.5), 0);
                    return new Measuring(
                        TimeSpan.FromMilliseconds(100),
                        () => level.Value = .45 + (.3 * Math.Sin(++step / 5d)) + (.2 * Math.Sin(step * 1.7)),
                        new Meter { Name = "Level", CautionFrom = .75, FaultFrom = .9, HoldsPeak = true, Width = 200 }.Value(() => level.Value));
                }),
                new("A strip of a mixing desk", "It goes up, with a zone for each color. The third one shows what a limiter takes away, from the top down.", static () =>
                {
                    var (level, step) = (new State<double>(-20), 0);
                    var zones = ColorScale.Zones((-60, ThemeColor.Ok), (-18, ThemeColor.Caution), (-3, ThemeColor.Fault));
                    Meter Up(string name, double less) => new Meter { Name = name, Minimum = -60, Maximum = 6, Unit = "dB", Colors = zones, HoldsPeak = true, IsVertical = true, Height = 120 }.Value(() => level.Value - less);
                    return new Measuring(
                        TimeSpan.FromMilliseconds(100),
                        () => level.Value = -14 + (12 * Math.Sin(++step / 6d)) + (7 * Math.Sin(step * 1.9)),
                        new HStack(
                            Up("Left", 0),
                            Up("Right", 3),
                            new Meter { Name = "Taken away", Minimum = -24, Maximum = 0, FillFrom = 0, Unit = "dB", Color = ThemeColor.Chart5, IsVertical = true, Height = 120 }.Value(() => Math.Min(0, -6 - level.Value))) { Spacing = 6 });
                }),
            ],
            Sample = ("MeterSample.cs", MeterSample.Create),
            Doc = LiveDoc,
        },
        new("Gauge", Group, Icons.Gauge, "A level against a limit on an arc, with the number in the middle. For a dashboard, or as a small arc in a row of a list.")
        {
            Stage = static () =>
            {
                var gauge = new Gauge { Name = "Memory", Value = 12.4, Maximum = 32, Unit = "GiB", CautionFrom = 24, FaultFrom = 29, MarkDistance = 4, Width = 200 };
                return new Stage(
                    gauge,
                    Knob.Choice("Kind", gauge.Bind.Kind),
                    Knob.Choice("Arc", gauge.Bind.Arc),
                    Knob.Number("Value", gauge.Bind.Value, 0, 32),
                    Knob.Choice("Colors", gauge.Bind.Colors, (Knob.NotSet, null), ("Zones", s_zones), ("Blend", s_blend)),
                    Knob.Choice("Width", gauge.Bind.Width, ("24", 24), ("64", 64), ("120", 120), ("200", 200)),
                    Knob.Choice("MarkDistance", gauge.Bind.MarkDistance, ("0", 0), ("4", 4), ("8", 8)),
                    Knob.Choice("CautionFrom", gauge.Bind.CautionFrom, (Knob.NotSet, double.NaN), ("16", 16), ("24", 24)),
                    Knob.Choice("FaultFrom", gauge.Bind.FaultFrom, (Knob.NotSet, double.NaN), ("20", 20), ("29", 29)),
                    Knob.Choice("FillFrom", gauge.Bind.FillFrom, (Knob.NotSet, double.NaN), ("16", 16)),
                    Knob.Choice("Target", gauge.Bind.Target, (Knob.NotSet, double.NaN), ("20", 20)),
                    Knob.Switch("ShowsName", gauge.Bind.ShowsName),
                    Knob.Switch("HoldsPeak", gauge.Bind.HoldsPeak));
            },
            Examples =
            [
                new("Several colors", "Zones begin at a value, and a blend goes over from one color into the next. Each zone has a line outside, so nobody has to know the colors.", static () => new WrapStack(
                    new Gauge { Name = "Air", Value = 83, Maximum = 300, Unit = "AQI", Colors = ColorScale.Zones((0, ThemeColor.Ok), (50, ThemeColor.Chart4), (100, ThemeColor.Chart2), (150, ThemeColor.Fault), (200, ThemeColor.Chart5)), Kind = GaugeKind.Band, ShowsName = true, Width = 140 },
                    new Gauge { Name = "Outside", Value = 21.5, Minimum = -20, Maximum = 40, Unit = "°C", Colors = ColorScale.Blend((-20, ThemeColor.Chart1), (10, ThemeColor.Chart6), (25, ThemeColor.Chart4), (40, ThemeColor.Fault)), Target = 24, ShowsName = true, Width = 140 }) { Spacing = 24, LineSpacing = 16 }),
                new("Rings in each other", "A gauge is the content of another one. Each has its name where it begins, and a screen reader finds each of them.", static () => new Gauge
                {
                    Name = "CPU", Value = .62, Kind = GaugeKind.Band, Arc = GaugeArc.FromTop, Color = ThemeColor.Chart2, ShowsName = true, Width = 180,
                    Content = new Gauge
                    {
                        Name = "Memory", Value = .41, Kind = GaugeKind.Band, Arc = GaugeArc.FromTop, Color = ThemeColor.Chart1, ShowsName = true,
                        Content = new Gauge { Name = "Disk", Value = .83, Kind = GaugeKind.Band, Arc = GaugeArc.FromTop, Color = ThemeColor.Chart5, ShowsName = true },
                    },
                }),
                new("A needle", "For a value that changes all the time. The eye sees where it goes, and all zones stay in sight.", static () =>
                {
                    var (level, step) = (new State<double>(-6), 0);
                    return new Measuring(
                        TimeSpan.FromMilliseconds(120),
                        () => level.Value = -6 + (5 * Math.Sin(++step / 4d)) + (3 * Math.Sin(step * 1.7)),
                        new WrapStack(
                            new Gauge { Name = "Left", Minimum = -20, Maximum = 3, FaultFrom = 0, Marks = ValueMarks.At(-20, -10, -5, 0, 3), Scale = ValueScale.Decibels, Unit = "VU", Kind = GaugeKind.Needle, Arc = GaugeArc.Flat, Width = 190 }.Value(() => level.Value),
                            new Gauge { Name = "Pressure", Maximum = 10, CautionFrom = 7, FaultFrom = 9, MarkDistance = 2, Unit = "bar", Kind = GaugeKind.Needle, Width = 180 }.Value(() => 5 + (level.Value / 4))) { Spacing = 24, LineSpacing = 16 });
                }),
                new("In a row of a grid", "A small one is a plain arc, and says at one look which row is nearly full. The number is beside it.", static () => new DataGrid<Drive, string>(new BindableList<Drive>([new("System", .42), new("Studio", .86), new("Archive", .97), new("Backup", .11)]), static drive => drive.Name)
                {
                    Name = "Drives",
                    Width = 300,
                    Height = 170,
                    Columns =
                    {
                        new TextColumn<Drive>("Drive", static drive => drive.Name) { Width = Track.Share(1) },
                        new VisualColumn<Drive>("Used", static drive => new Gauge { CautionFrom = .8, FaultFrom = .95, Width = 22 }.Name(() => $"{drive.Value.Name}, used").Value(() => drive.Value.Used), static _ => null) { Title = "", Width = Track.Fixed(40), CanSort = false, CanFilter = false },
                        new NumberColumn<Drive, double>("Part", static drive => drive.Used * 100) { Title = "Used", Format = "0", Unit = "%", Width = Track.Auto },
                    },
                }),
                new("From the middle", "The light begins at a value of its own, such as 0.", static () => new Gauge { Name = "Battery", Minimum = -50, Maximum = 50, FillFrom = 0, Value = -18, Unit = "W", Kind = GaugeKind.Band, Arc = GaugeArc.Half, Width = 160 }),
            ],
            Sample = ("GaugeSample.cs", GaugeSample.Create),
            Doc = LiveDoc,
        },
        new("Progress bar", Group, Icons.Download, "How far something is. A light runs over it when nobody knows.")
        {
            Stage = static () =>
            {
                var bar = new ProgressBar { Name = "Copying files", Value = .64, Width = 200 };
                return new Stage(
                    bar,
                    Knob.Choice("Value", bar.Bind.Value, ("Unknown", null), ("0", 0), ("0.3", .3), ("0.64", .64), ("1", 1)),
                    Knob.Switch("IsFailed", bar.Bind.IsFailed));
            },
            Examples =
            [
                new("Nobody knows how long", "A piece runs through the bar. With reduced motion it stands still in the middle.", static () => new ProgressBar { Name = "Looking for updates" }),
                new("It has stopped", "The bar stays where it was, and a text says why.", static () => new VStack(
                    new ProgressBar { Name = "Copying files", Value = .4, IsFailed = true },
                    new TextBlock("The disk is full.")) { Spacing = 4, Width = 200 }),
            ],
            Sample = ("ProgressBarSample.cs", ProgressBarSample.Create),
            Doc = Doc,
        },
        new("Task list", Group, Icons.List, "Work of the app that takes long, with how far it is and a button that cancels it. Without a list, each one shows a message.")
        {
            Examples =
            [
                new("It fails", "The error stays until the person has read it, and they can try again.", static () =>
                {
                    var button = new Button("Copy to a full disk");
                    return new VStack(
                        button.Click(() => BackgroundTask.Start(button, "Copy 40 takes", static async task =>
                        {
                            task.Report(.4, "Take 17.wav");
                            await Task.Delay(1000, task.CancellationToken);
                            throw new IOException("The disk is full.");
                        })),
                        new TextBlock("It is in the list of this page.") { Kind = TextKind.Caption }) { Spacing = 4 };
                }),
            ],
            Sample = ("TaskListSample.cs", TaskListSample.Create),
            Doc = "doc/long-work.md",
        },
        new("Scope", Group, Icons.Wave, "A curve that moves evenly with the display while the values come from another thread.")
        {
            Stage = static () =>
            {
                var history = CreateHistory(TimeSpan.FromMilliseconds(200), 60, GetLoad);
                var (scope, step) = (new Scope { Name = "Processor", Maximum = 100, Unit = "%", History = history, Height = 96 }, 0);
                return new Stage(
                    new Measuring(TimeSpan.FromMilliseconds(200), () => history.Add(GetLoad(step++)), scope),
                    Knob.Switch("IsPaused", scope.Bind.IsPaused),
                    Knob.Number("Minimum", scope.Bind.Minimum, 0, 40),
                    Knob.Number("Maximum", scope.Bind.Maximum, 60, 200),
                    Knob.Value("HasSignal", () => scope.HasSignal)) { FillsWidth = true };
            },
            Examples = [new("No signal", "After four intervals without a value the curve goes out, and then the words come.", static () => new Scope { Name = "Microphone", Width = 200, Height = 64 })],
            Sample = ("ScopeSample.cs", ScopeSample.Create),
            Doc = LiveDoc,
        },
        new("Sparkline", Group, Icons.ChartLine, "A small curve in a line of text or in a row: is it quiet, busy or rising?")
        {
            Stage = static () =>
            {
                var sparkline = new Sparkline { Name = "Processor", History = CreateHistory(TimeSpan.FromSeconds(1), 40, GetLoad), IsLive = true };
                return new Stage(
                    sparkline,
                    Knob.Switch("IsLive", sparkline.Bind.IsLive),
                    Knob.Choice("Minimum", sparkline.Bind.Minimum, ("Automatic", double.NaN), ("0", 0)),
                    Knob.Choice("Maximum", sparkline.Bind.Maximum, ("Automatic", double.NaN), ("100", 100), ("200", 200)));
            },
            Examples =
            [
                new("With the number", "The curve says how it goes, and the number how much it is.", static () => new HStack(
                    new TextBlock("Processor"),
                    new Sparkline { Name = "Processor", Minimum = 0, Maximum = 100, Unit = "%", History = CreateHistory(TimeSpan.FromSeconds(1), 40, GetLoad) },
                    new TextBlock($"{GetLoad(-1):0} %")) { Spacing = 8 }),
            ],
            Sample = ("SparklineSample.cs", SparklineSample.Create),
            Doc = LiveDoc,
        },
        new("Spinner", Group, Icons.Sync, "Something goes on, and it will not take long. It comes only when an answer takes longer than an eighth, so quick work does not flash. Choose one of the looks, or make your own.")
        {
            Stage = SpinnerPage.CreateStage,
            Sample = ("SpinnerSample.cs", SpinnerSample.Create),
            Doc = Doc,
        },
    ];

    private static Stage CreateImageStage()
    {
        var poppy = SamplePhoto.All.Single(static p => p.Name == "Poppy");
        var photo = new Select<SamplePhoto>(poppy, static p => p.Name, SamplePhoto.All) { Name = "Photo" };
        var image = Picture(ImageFit.Contain).Name(() => photo.Value.Description);
        var frame = new Plate(image)
        {
            Width = 420, Height = 216, Padding = new InsetsF64(6), HorizontalAlignment = HorizontalAlignment.Center,
        }.Use(CodePlate.Default);

        var compare = new Grid { ColumnSpacing = 8, Width = 420, HorizontalAlignment = HorizontalAlignment.Center }
            .Columns(Track.Share(1), Track.Share(1), Track.Share(1))
            .Cell(0, 0, Example(ImageFit.Contain))
            .Cell(0, 1, Example(ImageFit.Cover))
            .Cell(0, 2, Example(ImageFit.Fill));
        var room = new VStack(frame, compare) { Spacing = 16, HorizontalAlignment = HorizontalAlignment.Stretch };
        frame.MaxWidth(() => room.Size.Width);
        compare.MaxWidth(() => room.Size.Width);
        return new Stage(
            room,
            new Knob("Photo", photo),
            Knob.Choice("Fit", image.Bind.Fit),
            Knob.Number("Width", frame.Bind.Width, 32, 4096),
            Knob.Number("Height", frame.Bind.Height, 32, 4096)) { FillsWidth = true };

        Image Picture(ImageFit fit) => new Image
        {
            Fit = fit, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
        }.Path(() => photo.Value.Path);

        Visual Example(ImageFit fit) => new VStack(
            new Plate(Picture(fit)) { Height = 60, Padding = new InsetsF64(4) }.Use(CodePlate.Default),
            new TextBlock(fit.ToString()) { Kind = TextKind.Caption, HorizontalAlignment = HorizontalAlignment.Center })
            { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private static LiveHistory CreateHistory(TimeSpan interval, int count, Func<int, double> read)
    {
        var history = new LiveHistory(interval, count);
        history.Fill([.. Enumerable.Range(-count, count).Select(read)]);
        return history;
    }

    /// <summary>The load of a processor in percent, which nobody has measured.</summary>
    private static double GetLoad(int step) => 48 + (26 * Math.Sin(step / 9d)) + (12 * Math.Sin(step * .7)) + (6 * Math.Sin(step * 1.9));

    private sealed record Drive(string Name, double Used);
}

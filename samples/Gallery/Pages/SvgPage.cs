// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Looks;
using Gallery.Samples;
using Gallery.Shell;
using XenoAtom.Drawing;
using XenoAtom.Drawing.Svg;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Gallery.Pages;

/// <summary>A wall of SVG files. The chosen one is large, and can be enlarged much more.</summary>
internal static class SvgPage
{
    private const double TileWidth = 100;

    /// <summary>All drawings, in the order of the wall. <c>Svg/readme.md</c> says where they come from.</summary>
    public static SvgDrawing[] Drawings { get; } =
    [
        new("lighthouse.svg", "Lighthouse", "Gradients, masks and a blur", new PointF64(.69, .15), 1),
        new("tux.svg", "Tux", "By Larry Ewing and Garrett LeSage", new PointF64(.5, .24)),
        new("flowers.svg", "Flowers", "Patterns in the shape of a vase", new PointF64(.5, .74), 1),
        new("ferris.svg", "Ferris", "By Karen Rustad T\u00F6lva", new PointF64(.45, .53)),
        new("medal.svg", "Medal", "Light on metal, made with filters", new PointF64(.5, .65)),
        new("rocket.svg", "Rocket", "From the Fluent emoji of Microsoft", new PointF64(.62, .33)),
        new("clock.svg", "Clock", "One mark, repeated twelve times", new PointF64(.5, .5)),
        new("parrot.svg", "Parrot", "From the Fluent emoji of Microsoft", new PointF64(.4, .22)),
        new("visitors.svg", "Visitors", "A chart with a style sheet and texts", new PointF64(.81, .2)),
    ];

    public static Example[] Examples { get; } =
    [
        new("An icon in your color", "The file says currentColor, and the app decides: here the accent, and the color of the text beside it.", CreateIcons),
        new("One file, four sizes", null, static () =>
        {
            var ferris = SvgSample.CreateImage(SvgSample.Load("ferris.svg", Colors.Black));
            var row = new HStack { Spacing = 20 };
            foreach (var size in new[] { 16, 24, 48, 96 })
            {
                row.Add(new Image(ferris) { Name = $"Ferris, {size} units", Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center });
            }

            return row;
        }),
    ];

    public static Stage CreateStage()
    {
        var (chosen, zoom, hasPixels) = (new State<SvgDrawing>(Drawings[0]), new State<double>(100), new State<bool>(false));
        var wall = new Columns { ColumnWidth = TileWidth, IsTiled = true, Spacing = 4, LineSpacing = 4 }.FocusScope(FocusScope.Group);
        foreach (var drawing in Drawings)
        {
            wall.Add(new Button(new VStack(
                new Image(drawing.CreateImage(1, hasPixels: false)) { HorizontalAlignment = HorizontalAlignment.Center }.MaxWidth(static () => (TileWidth - 8) * Math.Max(1, Application.Current.Theme.TextScale)),
                new TextBlock(drawing.Name) { HorizontalAlignment = HorizontalAlignment.Center }).Spacing(4).HorizontalAlignment(HorizontalAlignment.Stretch))
                .Kind(ButtonKind.Quiet)
                .Name(drawing.Name)
                .IsChecked(() => chosen.Value == drawing)
                .Click(() => chosen.Value = drawing)
                .Use(PictureButton.Default));
        }

        var view = new ComputedVisual(() =>
        {
            var drawing = chosen.Value;
            return new Image { Name = drawing.Name, HorizontalAlignment = HorizontalAlignment.Center }.Source(() => drawing.CreateImage(zoom.Value / 100, hasPixels.Value));
        }).HorizontalAlignment(HorizontalAlignment.Stretch);

        var slider = new Slider(zoom) { Name = "Zoom", Minimum = 100, Maximum = 800, Step = 25, DefaultValue = 100, Width = 160, Format = static value => $"{value:0} %" };
        return new Stage(
            new VStack(
                wall,
                new VStack(view, new TextBlock(() => chosen.Value.Text) { Color = ThemeColor.InkSoft, HorizontalAlignment = HorizontalAlignment.Center }).Spacing(8).HorizontalAlignment(HorizontalAlignment.Stretch)).Spacing(20),
            new("Zoom", new HStack(slider, new TextBlock(() => $"{zoom.Value:0} %").Kind(TextKind.Numeric)).Spacing(12)),
            new("Made of", new SegmentedControl<bool>(hasPixels, static value => value ? "Pixels" : "Shapes", false, true) { Name = "Made of" }),
            Knob.Value("File", () => chosen.Value.File)) { FillsWidth = true };
    }

    /// <summary>Creates a bell in the accent, and three in the color of a text. The colors above them change the accent of all.</summary>
    private static Visual CreateIcons()
    {
        var accent = new State<string>(GalleryLook.Accents[0].Name);
        var swatches = new HStack().FocusScope(FocusScope.Group);
        foreach (var (name, color) in GalleryLook.Accents)
        {
            swatches.Add(new Button { Kind = ButtonKind.Quiet }.Name(name).Tooltip(name).IsChecked(() => accent.Value == name).Click(() => accent.Value = name).Use(new SwatchButton(color is { } value ? value : null)));
        }

        return new VStack(swatches, new ComputedVisual(() =>
        {
            var row = new WrapStack(
                new Image { Name = "A bell", Width = 32, Height = 32 }.Use(new SvgSample.SvgIcon("bell.svg", ThemeColor.AccentInk)),
                new Button(Label("Remind me")).Primary(),
                new Button(Label("Remind me")),
                Label("3 reminders")) { Spacing = 12, LineSpacing = 8 };
            return Array.Find(GalleryLook.Accents, choice => choice.Name == accent.Value).Color is { } color ? row.Use(Application.Current.Theme.WithAccent(color)) : row;
        })).Spacing(12);

        static Visual Label(string text) => new HStack(new Image().Use(new SvgSample.SvgIcon("bell.svg")), new TextBlock(text)) { Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
    }
}

/// <summary>
/// A drawing on a sheet of light paper, in each theme: most files are made for it. All sheets have one size, so nothing moves when another drawing is chosen.
/// </summary>
/// <param name="File">The name of the file in <c>Svg</c>.</param>
/// <param name="Name">What it is.</param>
/// <param name="Text">What to see in it, or who has made it.</param>
/// <param name="Focus">What stays in sight when the sheet is enlarged, from 0 to 1 in both directions.</param>
/// <param name="Fill">How much of the paper it fills, up to 1.</param>
internal sealed record SvgDrawing(string File, string Name, string Text, PointF64 Focus, double Fill = .86)
{
    // The size of the lighthouse, which covers its sheet.
    private static readonly RectF64 s_sheet = new(0, 0, 484, 276);

    // How large an image of it is where there is room.
    private static readonly Size32 s_size = new(640, 365);

    // The file is read when somebody comes to the page. It never changes, so all windows share it.
    private readonly Lazy<Drawn> _drawn = new(() => new Drawn(DrawSheet(SvgSample.Load(File, Colors.Black), Fill)));

    /// <summary>Gets the part of the sheet that is seen when it is enlarged.</summary>
    /// <param name="zoom">How much, from 1 on.</param>
    public RectF64 GetPart(double zoom)
    {
        var (width, height) = (s_sheet.Width / zoom, s_sheet.Height / zoom);
        return RectF64.FromSize((s_sheet.Width - width) * Focus.X, (s_sheet.Height - height) * Focus.Y, width, height);
    }

    /// <summary>Creates an image of the sheet.</summary>
    /// <param name="zoom">How much it is enlarged, from 1 on.</param>
    /// <param name="hasPixels">Whether it shows what a file with pixels would: as many as the sheet has units, and always the same ones.</param>
    public PictureImage CreateImage(double zoom, bool hasPixels)
        => new(hasPixels ? _drawn.Value.Pixels : _drawn.Value.Shapes, GetPart(zoom), s_size) { BlendSpace = BlendSpace.EncodedSrgb };

    private static Picture DrawSheet(SvgPicture file, double fill)
    {
        var scale = Math.Min(s_sheet.Width / file.Size.Width, s_sheet.Height / file.Size.Height) * fill;
        var (width, height) = (file.Size.Width * scale, file.Size.Height * scale);
        var place = RectF64.FromSize((s_sheet.Width - width) / 2, (s_sheet.Height - height) / 2, width, height);
        var recorder = new PictureRecorder();
        recorder.FillRect(s_sheet, Color.Parse("#f8f9fc"));
        recorder.Draw(file.Picture, Matrix3x2F64.CreateFromRects(new RectF64(PointF64.Zero, file.Size), place));
        return recorder.Finish();
    }

    /// <summary>A sheet in both forms.</summary>
    /// <param name="shapes">The sheet with its shapes.</param>
    private sealed class Drawn(Picture shapes)
    {
        public Picture Shapes => shapes;

        /// <summary>Gets a picture with nothing in it but an image of the sheet.</summary>
        public Picture Pixels { get; } = DrawPixels(shapes);

        private static Picture DrawPixels(Picture shapes)
        {
            var recorder = new PictureRecorder();
            recorder.DrawImage(new PictureImage(shapes, s_sheet, new Size32(484, 276)) { BlendSpace = BlendSpace.EncodedSrgb }, s_sheet);
            return recorder.Finish();
        }
    }
}

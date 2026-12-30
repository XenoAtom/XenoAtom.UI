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
        new("tux.svg", "Tux", "By Larry Ewing and Garrett LeSage", new PointF64(.5, .12)),
        new("flowers.svg", "Flowers", "Patterns in the shape of a vase", new PointF64(.5, .74), 1),
        new("ferris.svg", "Ferris", "By Karen Rustad T\u00F6lva", new PointF64(.42, .56)),
        new("medal.svg", "Medal", "Light on metal, made with filters", new PointF64(.5, .65)),
        new("rocket.svg", "Rocket", "From the Fluent emoji of Microsoft", new PointF64(.62, .33)),
        new("clock.svg", "Clock", "One mark, repeated twelve times", new PointF64(.5, .5)),
        new("parrot.svg", "Parrot", "From the Fluent emoji of Microsoft", new PointF64(.3, .15)),
        new("visitors.svg", "Visitors", "A chart with a style sheet and texts", new PointF64(.9, .08)),
    ];

    public static Example[] Examples { get; } =
    [
        new("An icon in your color", "The file says currentColor, and the app decides: here the accent, and the color of the text beside it.", CreateIcons),
        new("One file, four sizes", null, static () =>
        {
            var rocket = Array.Find(Drawings, static drawing => drawing.Name == "Rocket")!.Picture;
            var row = new HStack { Spacing = 20 };
            foreach (var size in new[] { 16, 24, 48, 96 })
            {
                row.Add(new Image { Name = $"A rocket, {size} units", Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center }.Use(new SvgSample.SvgRenderer(rocket)));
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
                new Image { HorizontalAlignment = HorizontalAlignment.Center }.MaxWidth(static () => (TileWidth - 8) * Math.Max(1, Application.Current.Theme.TextScale)).Use(new SvgPaper(drawing)),
                new TextBlock(drawing.Name) { HorizontalAlignment = HorizontalAlignment.Center }).Spacing(4).HorizontalAlignment(HorizontalAlignment.Stretch))
                .Name(drawing.Name)
                .IsChecked(() => chosen.Value == drawing)
                .Click(() => chosen.Value = drawing)
                .Use(PictureButton.Default));
        }

        var view = new ComputedVisual(() =>
        {
            var drawing = chosen.Value;
            return new Image { Name = drawing.Name, MaxWidth = 640, HorizontalAlignment = HorizontalAlignment.Center }.Use(new SvgPaper(drawing, zoom, hasPixels));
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
            swatches.Add(new Button().Name(name).Tooltip(name).IsChecked(() => accent.Value == name).Click(() => accent.Value = name).Use(new SwatchButton(color is { } value ? value : null)));
        }

        return new VStack(swatches, new ComputedVisual(() =>
        {
            var row = new WrapStack(
                new Image { Name = "A bell", Width = 32, Height = 32 }.Use(new SvgSample.SvgIconRenderer(ReadBell, ThemeColor.AccentInk)),
                new Button(Label("Remind me")).Primary(),
                new Button(Label("Remind me")),
                Label("3 reminders")) { Spacing = 12, LineSpacing = 8 };
            return Array.Find(GalleryLook.Accents, choice => choice.Name == accent.Value).Color is { } color ? row.Use(Application.Current.Theme.WithAccent(color)) : row;
        })).Spacing(12);

        static Visual Label(string text) => new HStack(new Image().Use(new SvgSample.SvgIconRenderer(ReadBell)), new TextBlock(text)) { Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        static SvgPicture ReadBell(Color ink) => SvgSample.Load("bell.svg", ink);
    }
}

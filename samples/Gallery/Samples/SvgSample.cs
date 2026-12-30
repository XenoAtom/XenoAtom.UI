// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.Drawing.Svg;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Gallery.Samples;

/// <summary>Two SVG files: a picture, and an icon in the color of the text beside it.</summary>
internal static class SvgSample
{
    public static Visual Create()
    {
        var flowers = Load("flowers.svg");
        return new HStack(
            new Image { Name = "A vase with flowers", Width = 96, Height = 96 }.Use(new SvgRenderer(flowers)),
            new Button(new HStack(
                new Image().Use(new SvgIconRenderer(static ink => Load("bell.svg", ink))),
                new TextBlock("Remind me")).Spacing(6)).VerticalAlignment(VerticalAlignment.Center)) { Spacing = 24 };
    }

    // The files are in the program. For one on the disk, write SvgPicture.Load("flowers.svg").
    // With a font of the app, the texts of a file look the same on each computer.
    private static readonly FontCollection s_fonts = FontCollection.FromFaces(FontFace.Load(Open("Recursive.ttf")));

    public static SvgPicture Load(string name) => Load(name, Colors.Black);

    public static SvgPicture Load(string name, Color ink)
    {
        using var file = Open(name);
        return SvgPicture.Load(file, new SvgOptions { Fonts = s_fonts, CurrentColor = ink, PatternScale = 4 });
    }

    private static Stream Open(string name) => typeof(SvgSample).Assembly.GetManifestResourceStream(name)!;

    /// <summary>
    /// Draws a file with as many pixels as it covers on the screen, and mixes its colors as a browser does.
    /// It keeps the pixels until something changes: the size, the scale of the screen or the file.
    /// </summary>
    internal sealed class SvgImage
    {
        private PictureImage? _image;

        public void Draw(DrawContext context, SvgPicture file, RectF64 part, RectF64 place, Size32 pixels)
        {
            if (_image is null || _image.Picture != file.Picture || _image.Area != part || _image.Size != pixels)
            {
                _image = new PictureImage(file.Picture, part, pixels) { BlendSpace = BlendSpace.EncodedSrgb };
            }

            context.Recorder.DrawImage(_image, place, context.Transform);
        }

        /// <summary>Draws the whole file in the middle, as large as there is room for. All edges are on whole pixels of the screen.</summary>
        public void Draw(DrawContext context, SvgPicture file, double screen)
        {
            var (room, size) = (context.Bounds.Size, file.Size);
            var scale = Math.Min(room.Width / size.Width, room.Height / size.Height) * screen;
            var pixels = new Size32((int)Math.Round(size.Width * scale), (int)Math.Round(size.Height * scale));
            if (pixels.Width > 0 && pixels.Height > 0)
            {
                var left = Math.Floor(((room.Width * screen) - pixels.Width) / 2) / screen;
                var top = Math.Floor(((room.Height * screen) - pixels.Height) / 2) / screen;
                Draw(context, file, new RectF64(PointF64.Zero, size), RectF64.FromSize(left, top, pixels.Width / screen, pixels.Height / screen), pixels);
            }
        }
    }

    internal sealed class SvgRenderer(SvgPicture file) : ControlRenderer<Image>
    {
        public override SizeHints Measure(Image control, MeasureContext context) => new SizeHints(context.RoundUp(file.Size)) { Min = default, ShrinkX = 1 };

        public override void Render(Image control, DrawContext context) => Keep(control, static () => new SvgImage()).Draw(context, file, control.Window!.Scale);
    }

    /// <summary>Draws a file as an icon, in the color of the text around it or in another one.</summary>
    internal sealed class SvgIconRenderer(Func<Color, SvgPicture> read, ThemeColor color = default) : ControlRenderer<Image>
    {
        public override SizeHints Measure(Image control, MeasureContext context)
        {
            var side = context.TextKind == TextKind.Label ? context.Sizes.SmallIcon : context.Sizes.Icon;
            return new SizeHints(new SizeF64(side, side));
        }

        public override void Render(Image control, DrawContext context)
        {
            var (kept, ink) = (Keep(control, static () => new Icon()), context.GetColor(color));
            if (kept.File is null || kept.Ink != ink)
            {
                (kept.Ink, kept.File) = (ink, read(ink));
            }

            kept.Image.Draw(context, kept.File, control.Window!.Scale);
        }

        private sealed class Icon
        {
            public Color Ink { get; set; }

            public SvgPicture? File { get; set; }

            public SvgImage Image { get; } = new();
        }
    }
}

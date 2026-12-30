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
        var flowers = Load("flowers.svg", ink: Colors.Black);
        return new HStack(
            new Image(CreateImage(flowers)) { Name = "A vase with flowers", Height = 96 },
            new Button(new HStack(
                new Image().Use(new SvgIcon("bell.svg")),
                new TextBlock("Remind me")).Spacing(6)).VerticalAlignment(VerticalAlignment.Center)) { Spacing = 24 };
    }

    /// <summary>Creates an image that is sharp at each size, with the colors that a browser gives the file.</summary>
    public static PictureImage CreateImage(SvgPicture file)
    {
        var size = new Size32((int)Math.Ceiling(file.Size.Width), (int)Math.Ceiling(file.Size.Height));
        return new PictureImage(file.Picture, new RectF64(PointF64.Zero, file.Size), size) { BlendSpace = BlendSpace.EncodedSrgb };
    }

    // With a font of the app, the texts of a file look the same on each computer.
    private static readonly FontCollection s_fonts = FontCollection.FromFaces(FontFace.Load(Open("Recursive.ttf")));

    /// <summary>Reads a file that is in the program. For one on the disk, write SvgPicture.Load("flowers.svg").</summary>
    public static SvgPicture Load(string name, Color ink)
    {
        using var file = Open(name);
        return SvgPicture.Load(file, new SvgOptions { Fonts = s_fonts, CurrentColor = ink, PatternScale = 4 });
    }

    private static Stream Open(string name) => typeof(SvgSample).Assembly.GetManifestResourceStream(name)!;

    /// <summary>Draws a file as an icon. What it calls currentColor is the color of the text around it, or another one.</summary>
    internal sealed class SvgIcon(string name, ThemeColor color = default) : ControlRenderer<Image>
    {
        public override SizeHints Measure(Image control, MeasureContext context)
        {
            var side = context.TextKind == TextKind.Label ? context.Sizes.SmallIcon : context.Sizes.Icon;
            return new SizeHints(new SizeF64(side, side));
        }

        public override void Render(Image control, DrawContext context)
        {
            var (kept, ink) = (Keep(control, static () => new Kept()), context.GetColor(color));
            if (kept.File is null || kept.Ink != ink)
            {
                (kept.File, kept.Ink) = (Load(name, ink), ink);
            }

            var place = Matrix3x2F64.CreateFromRects(new RectF64(PointF64.Zero, kept.File.Size), context.Bounds);
            context.Recorder.Draw(kept.File.Picture, place * context.Transform);
        }

        private sealed class Kept
        {
            public SvgPicture? File { get; set; }

            public Color Ink { get; set; }
        }
    }
}

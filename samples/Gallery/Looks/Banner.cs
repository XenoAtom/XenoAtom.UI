// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Linq;
using Gallery.Shell;
using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace Gallery.Looks;

/// <summary>
/// The logo and the name on the screen of a home computer from the 80s: five stripes that follow the edges of the logo, and letters of pixels. It has the colors of the logo
/// and not those of the theme. It stands still, and only while the pointer is over it, bars of color run through the letters.
/// </summary>
internal sealed class Banner(GalleryLook look) : ControlRenderer<Image>
{
    private const int Lines = 48;

    private static readonly Color[] s_rainbow = Parse("#F0443A", "#FF8A2A", "#FFD23F", "#3FC46F", "#34AFFF");
    private static readonly Color[] s_ground = Parse("#060A20", "#08102F", "#0B173F", "#0F1F51", "#132764", "#183078");
    private static readonly Color s_letters = Color.Parse("#FFFFFF");
    private static readonly Color s_prompt = Color.Parse("#A9C6FF");

    private static readonly PixelText s_name = new("XenoAtom.UI", 1), s_nameInDraft = new("XenoAtom.UI", .88);
    private static readonly PixelText s_ready = new("READY.", 1);

    /// <summary>Creates the banner. For a screen reader it is an image with the name.</summary>
    /// <remarks>The pointer finds an image only when it has something for it, such as a cursor.</remarks>
    public static Image Create(GalleryLook look) => new Image { Name = "XenoAtom.UI" }.Cursor(CursorShape.Default).Use(new Banner(look));

    public override SizeHints Measure(Image control, MeasureContext context)
    {
        var width = double.IsInfinity(context.Constraints.MaxWidth) ? 800 : context.Constraints.MaxWidth;
        return new SizeHints(new SizeF64(width, Places.Find(width, control.Window!.Scale, isRightToLeft: false).Height)) { GrowX = 1, ShrinkX = 1 };
    }

    public override void Render(Image control, DrawContext context)
    {
        var isDraft = look.Skin.Value == SkinChoice.Draft;
        var radius = isDraft ? 0 : context.Theme.Sizes.PlateRadius;
        var name = isDraft ? s_nameInDraft : s_name;
        var isPlain = isDraft || context.Theme.Mode == ThemeMode.HighContrast;
        var bounds = context.Bounds;
        var places = Places.Find(bounds.Width, control.Window!.Scale, control.IsRightToLeft);
        var nameTransform = Matrix3x2F64.CreateScale(places.Pixel, places.Pixel) * Matrix3x2F64.CreateTranslation(places.Name.X, places.Name.Y);
        using (context.Recorder.Clip(new RoundedRectF64(bounds, radius), context.Transform))
        {
            DrawGround(context, isPlain);
            DrawStripes(context, places, isDraft);
            Logo.Draw(context, places.Logo, places.LogoSize);
            if (!control.IsHovered)
            {
                context.Recorder.Fill(name.Path, s_letters, nameTransform * context.Transform);
            }

            context.Recorder.Fill(s_ready.Path, s_prompt, Matrix3x2F64.CreateScale(places.SmallPixel, places.SmallPixel) * Matrix3x2F64.CreateTranslation(places.Prompt.X, places.Prompt.Y) * context.Transform);
        }

        var side = places.SmallPixel * PixelText.Rows;
        var cursor = RectF64.FromSize(places.Prompt.X + (places.SmallPixel * (s_ready.Columns + 2)), places.Prompt.Y, side, side);
        if (control.IsHovered)
        {
            DrawBars(context, places, name, nameTransform, isPlain);
            using (context.Pulsing(Pulse.Blink(new Motion(TimeSpan.FromSeconds(1)))))
            {
                context.Fill(cursor, s_prompt);
            }
        }
        else
        {
            context.Fill(cursor, s_prompt);
        }

        if (isPlain)
        {
            context.Outline(bounds, radius, 1, ThemeColor.LineStrong);
        }
    }

    /// <summary>Draws a night that gets lighter to the ground, with few colors and mixed lines between them, as computers with 16 colors did.</summary>
    private static void DrawGround(DrawContext context, bool isPlain)
    {
        var bounds = context.Bounds;
        context.Fill(bounds, context.Theme.Mode == ThemeMode.HighContrast ? ThemeColor.Plate : s_ground[0]);
        if (isPlain)
        {
            return;
        }

        var height = bounds.Height / Lines;
        for (var line = 0; line < Lines; line++)
        {
            // From one color to the next, first one of four lines has it, then two, then three.
            var level = (line * (s_ground.Length - 1d) / Lines) + (((line * 2) % 4 + ((line / 2) % 2)) / 4d);
            if ((int)level > 0)
            {
                context.Fill(RectF64.FromSize(0, line * height, bounds.Width, height), s_ground[Math.Min((int)level, s_ground.Length - 1)]);
            }
        }
    }

    /// <summary>Draws the stripes. They go down to the lowest corner of the logo and up again with its slope.</summary>
    private static void DrawStripes(DrawContext context, in Places places, bool isDraft)
    {
        var (width, middle) = (context.Bounds.Width, places.Logo.X + (places.LogoSize / 2));
        var half = places.LogoSize * Places.Bend;
        var down = half * Logo.Slope;
        var thickness = isDraft ? places.Stripe / 2 : places.Stripe;
        var path = new PathBuilder();
        for (var i = 0; i < s_rainbow.Length; i++)
        {
            var top = places.Stripes + (i * places.Stripe);
            var bottom = top + thickness;
            path.Clear();
            path.AddPolygon(
                new(0, top), new(middle - half, top), new(middle, top + down), new(middle + half, top), new(width, top),
                new(width, bottom), new(middle + half, bottom), new(middle, bottom + down), new(middle - half, bottom), new(0, bottom));
            context.Recorder.Fill(path, s_rainbow[i], context.Transform);
        }
    }

    /// <summary>Lets bars of all colors run up behind the letters. What is around the letters is the ground again.</summary>
    private static void DrawBars(DrawContext context, in Places places, PixelText name, in Matrix3x2F64 nameTransform, bool isPlain)
    {
        var bar = Math.Max(4, places.Pixel * 2);
        var period = bar * s_rainbow.Length;
        var room = RectF64.FromSize(places.Name.X, places.Name.Y, places.Pixel * name.Columns, places.Pixel * PixelText.Rows);
        using (context.Clipping(room))
        using (context.Looping(default, new PointF64(0, -period), new Motion(TimeSpan.FromSeconds(2))))
        {
            for (var top = room.Top; top < room.Bottom + period; top += bar)
            {
                var color = s_rainbow[(int)Math.Round((top - room.Top) / bar) % s_rainbow.Length];
                context.Recorder.FillRect(RectF64.FromSize(room.Left, top, room.Width, bar), new LinearGradient(new(0, top), new(0, top + bar), [new(0, color), new(.5, s_letters), new(1, color)]), context.Transform);
            }
        }

        var around = new PathBuilder().AddRect(room).AddPath(name.Path, nameTransform);
        using (context.Recorder.Clip(around, FillRule.EvenOdd, context.Transform))
        {
            DrawGround(context, isPlain);
        }
    }

    private static Color[] Parse(params ReadOnlySpan<string> colors) => [.. colors.ToArray().Select(static color => Color.Parse(color))];

    /// <summary>Where everything stands. The sides of the letters and of the stripes are on whole pixels of the screen, so they are sharp.</summary>
    internal readonly record struct Places(double Height, PointF64 Logo, double LogoSize, double Stripes, double Stripe, PointF64 Name, double Pixel, PointF64 Prompt, double SmallPixel)
    {
        /// <summary>How far the stripes go up from the middle of the logo, for a logo of 1.</summary>
        public const double Bend = .75;

        // Below it, the name stands below the logo.
        private const double LeastWidth = 540;

        /// <summary>Gets the width of the name, which is the same in both skins.</summary>
        public double NameWidth => Pixel * s_name.Columns;

        /// <summary>Gets the width of the prompt with its cursor.</summary>
        public double PromptWidth => GetPromptWidth(SmallPixel);

        public static Places Find(double width, double scale, bool isRightToLeft)
        {
            var isColumn = width < LeastWidth;
            var height = Round(Math.Clamp(width * .25, 170, 300));
            var side = Round(isColumn ? Math.Clamp(width * .32, 60, 130) : height * .72);
            var edge = Round(isColumn ? 20 : height * .14);
            var stripe = Math.Max(1, Round(side * .072));

            // The upper stripe and a half are behind the logo. The slopes are the same, so the rest has one width.
            var stripes = Round(edge + (side * (1 - (Bend * Looks.Logo.Slope))) - (1.5 * stripe) - .5);
            var small = Math.Max(1, Round(Math.Max(side, 130) / 90));
            if (isColumn)
            {
                var pixel = GetPixel((width - (2 * edge)) / s_name.Columns);
                var name = new PointF64(Round((width - (pixel * s_name.Columns)) / 2), Round(stripes + (side * Bend * Looks.Logo.Slope) + (stripe * 5) + (side * .12)));
                var prompt = new PointF64(isRightToLeft ? name.X + (pixel * s_name.Columns) - GetPromptWidth(small) : name.X, name.Y + (pixel * PixelText.Rows) + Round(side * .1));
                return new Places(prompt.Y + (small * PixelText.Rows) + edge, new PointF64(Round((width - side) / 2), edge), side, stripes, stripe, name, pixel, prompt, small);
            }
            else
            {
                var gap = Round(side * (Bend - .5));
                var pixel = GetPixel(Math.Min((width - side - gap - (2 * edge)) / s_name.Columns, height * .38 / PixelText.Rows));
                var length = pixel * s_name.Columns;
                var top = Round((stripes - (pixel * PixelText.Rows)) * .58);
                var bottom = stripes + (stripe * 5);
                var promptTop = Round(bottom + ((height - bottom - (small * PixelText.Rows)) / 2));
                return isRightToLeft
                    ? new Places(height, new PointF64(width - edge - side, edge), side, stripes, stripe, new PointF64(width - edge - side - gap - length, top), pixel, new PointF64(width - edge - side - gap - GetPromptWidth(small), promptTop), small)
                    : new Places(height, new PointF64(edge, edge), side, stripes, stripe, new PointF64(edge + side + gap, top), pixel, new PointF64(edge + side + gap, promptTop), small);
            }

            double Round(double value) => Math.Round(value * scale) / scale;

            // The largest one that is not too large.
            double GetPixel(double most) => Math.Max(1, Math.Floor((most * scale) + 1e-3)) / scale;
        }

        private static double GetPromptWidth(double pixel) => pixel * (s_ready.Columns + 2 + PixelText.Rows);
    }
}

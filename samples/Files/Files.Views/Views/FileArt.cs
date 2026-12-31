// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Collections.Immutable;
using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Rendering;

namespace Files.Views;

/// <summary>
/// Draws folders, files, pictures and waves. The shapes are made once in a box of their own and then only scaled, and the same is true for the colors, so a list that scrolls costs no memory for them.
/// </summary>
internal static class FileArt
{
    /// <summary>Keeps a drawing in the upper part of a plate, whose upper corners are round. In a high contrast the plate has a line around it, which stays free.</summary>
    /// <param name="context">Where a visual at the top of a plate is drawn.</param>
    public static RecordingScope ClipToPlate(this DrawContext context)
    {
        var (bounds, line) = (context.Bounds, context.Theme.Mode == ThemeMode.HighContrast ? 1.5 : 0);
        return context.Recorder.Clip(new RoundedRectF64(new RectF64(line, line, bounds.Width - line, bounds.Height + 30), context.Theme.Sizes.PlateRadius - line), context.Transform);
    }

    /// <summary>The height of the box in which the shapes are made. A folder is 112 wide and a page 78.</summary>
    private const double Box = 100;
    private const double FolderWidth = 112;
    private const double PageWidth = 78;

    // More colors than all themes have together.
    private const int MostPaints = 256;

    private static readonly SizeF64 s_corner = new(10, 10);
    private static readonly GeometryPath s_folder = CreateFolder();
    private static readonly GeometryPath s_page = CreatePage();
    private static readonly GeometryPath s_ear = new PathBuilder().AddPolygon(new(PageWidth - 25, 0), new(PageWidth, 22), new(PageWidth - 25, 22)).Build();
    private static readonly ConcurrentDictionary<(Color Color, bool IsDark), ArtPaints> s_paints = new();

    /// <summary>Draws a folder in its color.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">Where it is. It keeps its shape and is in the middle.</param>
    /// <param name="hue">Its color.</param>
    /// <param name="picture">A picture that looks out of it, or <see langword="null"/>.</param>
    /// <param name="mark">A sign on its front, or <see langword="null"/>.</param>
    public static void DrawFolder(this DrawContext context, RectF64 place, ThemeColor hue, Bitmap? picture, IconData? mark)
    {
        var (box, scale) = Fit(place, FolderWidth);
        var (paints, transform) = (GetPaints(context, hue), GetTransform(context, box, scale));
        context.Recorder.Fill(s_folder, paints.Back, transform);
        if (picture is null)
        {
            context.Recorder.FillRoundedRect(new RoundedRectF64(new RectF64(8, 25, 104, 75), 3), paints.Sheet, transform);
        }
        else
        {
            context.DrawPicture(picture, new RectF64(box.Left + (9 * scale), box.Top + (24 * scale), box.Left + (103 * scale), box.Top + (76 * scale)), 2);
        }

        var top = picture is null ? 34 : 48;
        context.Recorder.FillRoundedRect(new RoundedRectF64(new RectF64(0, top, FolderWidth, 95), 10), picture is null ? paints.Front : paints.LowFront, transform);
        if (mark is not null)
        {
            var side = Math.Min((95 - top) * .6, 34) * scale;
            context.Icon(mark, RectF64.FromSize(box.Left + ((box.Width - side) / 2), box.Top + ((top + 95) / 2 * scale) - (side / 2), side, side), paints.Mark);
        }
    }

    /// <summary>Draws the page of a file in the color of its type. Its corner is cut with the slope of the marks of the theme.</summary>
    public static void DrawPage(this DrawContext context, RectF64 place, FileType type)
    {
        var (box, scale) = Fit(place, PageWidth);
        var (paints, transform) = (GetPaints(context, FileHues.Get(type)), GetTransform(context, box, scale));
        context.Recorder.Fill(s_page, paints.Page, transform);
        context.Recorder.Fill(s_ear, paints.Ear, transform);
        var side = 36 * scale;
        context.Icon(FileHues.GetIcon(type), RectF64.FromSize(box.Left + ((box.Width - side) / 2), box.Top + (36 * scale), side, side), paints.Mark);
    }

    /// <summary>Draws a sign on a small plate in its color.</summary>
    public static void DrawChip(this DrawContext context, RectF64 place, ThemeColor hue, IconData icon)
    {
        var paints = GetPaints(context, hue);
        var side = Math.Min(place.Width, place.Height);
        var box = RectF64.FromSize(place.Left + ((place.Width - side) / 2), place.Top + ((place.Height - side) / 2), side, side);
        context.Recorder.FillRoundedRect(new RoundedRectF64(new RectF64(0, 0, Box, Box), 28), paints.Page, GetTransform(context, box, side / Box));
        var inner = side * .62;
        context.Icon(icon, RectF64.FromSize(box.Left + ((side - inner) / 2), box.Top + ((side - inner) / 2), inner, inner), paints.Mark);
    }

    /// <summary>Draws a picture that fills its place. What is too much on two sides is cut off.</summary>
    public static void DrawPicture(this DrawContext context, Bitmap picture, RectF64 place, double radius)
    {
        if (place.Width <= 0 || place.Height <= 0)
        {
            return;
        }

        var scale = Math.Max(place.Width / picture.Width, place.Height / picture.Height);
        var (width, height) = (place.Width / scale, place.Height / scale);
        var options = new ImageOptions { Source = RectF64.FromSize((picture.Width - width) / 2, (picture.Height - height) / 2, width, height) };
        if (radius <= 0)
        {
            context.Recorder.DrawImage(picture, place, options, context.Transform);
            return;
        }

        using (context.Recorder.Clip(new RoundedRectF64(place, radius), context.Transform))
        {
            context.Recorder.DrawImage(picture, place, options, context.Transform);
        }
    }

    /// <summary>Draws how loud a sound is, from its start to its end.</summary>
    public static void DrawWave(this DrawContext context, RectF64 place, ImmutableArray<float> wave, ThemeColor hue)
    {
        const double Step = 4;
        const double Bar = 2.2;
        var count = Math.Min(wave.Length, (int)(place.Width / Step));
        for (var i = 0; i < count; i++)
        {
            var peak = 0f;
            for (var k = i * wave.Length / count; k < (i + 1) * wave.Length / count; k++)
            {
                peak = Math.Max(peak, wave[k]);
            }

            var half = Math.Max(1, peak * place.Height / 2);
            var left = place.Left + (i * place.Width / count);
            context.Fill(new RectF64(left, place.Top + (place.Height / 2) - half, left + Bar, place.Top + (place.Height / 2) + half), 1.1, hue);
        }
    }

    /// <summary>Draws a file or a folder: its picture when there is one, and otherwise its shape.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">Where it is.</param>
    /// <param name="entry">The file.</param>
    /// <param name="content">What was read of it, or <see langword="null"/>.</param>
    /// <param name="folder">The color of a folder.</param>
    /// <param name="radius">The corners of a picture.</param>
    public static void DrawEntry(this DrawContext context, RectF64 place, FileEntry entry, FileContent? content, ThemeColor folder, double radius)
    {
        if (entry.IsFolder)
        {
            context.DrawFolder(place, folder, content?.Picture, entry.Kind == FileKind.FolderLink ? Icons.Link : null);
        }
        else if (content?.Picture is { } picture)
        {
            context.DrawPicture(picture, place, radius);
        }
        else
        {
            context.DrawPage(place, FileTypes.Get(entry));
        }
    }

    private static (RectF64 Box, double Scale) Fit(RectF64 place, double width)
    {
        var scale = Math.Min(place.Width / width, place.Height / Box);
        var size = new SizeF64(width * scale, Box * scale);
        return (RectF64.FromSize(place.Left + ((place.Width - size.Width) / 2), place.Top + ((place.Height - size.Height) / 2), size.Width, size.Height), scale);
    }

    private static Matrix3x2F64 GetTransform(DrawContext context, RectF64 box, double scale)
        => Matrix3x2F64.CreateScale(scale, scale) * Matrix3x2F64.CreateTranslation(box.Left, box.Top) * context.Transform;

    private static ArtPaints GetPaints(DrawContext context, ThemeColor hue)
    {
        var key = (context.GetColor(hue), context.Theme.Mode != ThemeMode.Light);
        if (!s_paints.TryGetValue(key, out var paints))
        {
            if (s_paints.Count > MostPaints)
            {
                // Somebody tries many accents. The few that are used now are made again.
                s_paints.Clear();
            }

            s_paints[key] = paints = new ArtPaints(key.Item1, key.Item2);
        }

        return paints;
    }

    private static GeometryPath CreateFolder() => new PathBuilder()
        .MoveTo(new(0, 17)).ArcTo(s_corner, 0, ArcSize.Small, SweepDirection.Clockwise, new(10, 7)).LineTo(new(38, 7)).LineTo(new(50, 18)).LineTo(new(102, 18))
        .ArcTo(s_corner, 0, ArcSize.Small, SweepDirection.Clockwise, new(112, 28)).LineTo(new(112, 84)).LineTo(new(0, 84)).Close().Build();

    private static GeometryPath CreatePage()
    {
        var corner = new SizeF64(7, 7);
        return new PathBuilder().MoveTo(new(7, 0)).LineTo(new(PageWidth - 25, 0)).LineTo(new(PageWidth, 22)).LineTo(new(PageWidth, 93)).ArcTo(corner, 0, ArcSize.Small, SweepDirection.Clockwise, new(PageWidth - 7, 100))
            .LineTo(new(7, 100)).ArcTo(corner, 0, ArcSize.Small, SweepDirection.Clockwise, new(0, 93)).LineTo(new(0, 7)).ArcTo(corner, 0, ArcSize.Small, SweepDirection.Clockwise, new(7, 0)).Close().Build();
    }

    /// <summary>What one color becomes on the parts of a shape.</summary>
    private sealed class ArtPaints
    {
        public ArtPaints(Color color, bool isDark)
        {
            Back = Mix(color, Colors.Black, isDark ? .34 : .2);
            Sheet = Mix(color, Colors.White, .72);
            Ear = Mix(color, Colors.White, .55);
            Front = Gradient(color, 34, 95, .16, .06);
            LowFront = Gradient(color, 48, 95, .16, .06);
            Page = Gradient(color, 0, Box, .14, .1);

            // The sign has to be seen on a yellow page, too.
            Mark = GetLuminance(color) > .45 ? Mix(color, Colors.Black, .78) : Colors.White;
        }

        public Paint Back { get; }

        public Paint Sheet { get; }

        public Paint Ear { get; }

        public Paint Front { get; }

        public Paint LowFront { get; }

        public Paint Page { get; }

        public ThemeColor Mark { get; }

        private static Color Mix(Color color, Color other, double amount) => Color.Lerp(color, other, amount, ColorSpace.Oklab);

        private static double GetLuminance(Color color)
        {
            var linear = color.ToLinear();
            return (linear.X * .2126) + (linear.Y * .7152) + (linear.Z * .0722);
        }

        private static Paint Gradient(Color color, double top, double bottom, double light, double shade)
            => new LinearGradient(new(0, top), new(0, bottom), Mix(color, Colors.White, light), Mix(color, Colors.Black, shade));
    }
}

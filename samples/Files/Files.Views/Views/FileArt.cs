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
    private const double Band = 22;
    private const double SlimBand = 11;
    private const double FilmShape = 1.5;

    // The ending is only there when its letters have room in the band.
    private const double LettersInBand = 1.15;
    private const int LongestEnding = 5;

    // More colors than all themes have together.
    private const int MostPaints = 256;

    private static readonly SizeF64 s_corner = new(7, 7);
    private static readonly GeometryPath s_folder = CreateFolder();
    private static readonly GeometryPath s_page = CreatePage();
    private static readonly GeometryPath s_band = CreateBand(Band);
    private static readonly GeometryPath s_slimBand = CreateBand(SlimBand);
    private static readonly GeometryPath s_ear = new PathBuilder().AddPolygon(new(PageWidth - 22, 0), new(PageWidth, 22), new(PageWidth - 22, 22)).Build();
    private static readonly ConcurrentDictionary<(Color Color, Color Plate), FolderPaints> s_paints = new();

    /// <summary>Draws a folder.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">Where it is. It keeps its shape and is in the middle.</param>
    /// <param name="hue">The color that somebody has given it, or <see langword="null"/> for the one that all have, which follows the theme.</param>
    /// <param name="picture">A picture that looks out of it, or <see langword="null"/>.</param>
    /// <param name="mark">A sign on its front, or <see langword="null"/>.</param>
    public static void DrawFolder(this DrawContext context, RectF64 place, ThemeColor? hue, Bitmap? picture, IconData? mark)
    {
        var (box, scale) = Fit(place, FolderWidth);
        var (paints, transform) = (GetPaints(context, hue), GetTransform(context, box, scale));
        context.Recorder.Fill(s_folder, paints.Back, transform);
        var top = picture is null ? 32 : 50;
        if (picture is null)
        {
            context.Recorder.FillRoundedRect(new RoundedRectF64(new RectF64(7, 25, 105, 75), 3), paints.Sheet, transform);
        }
        else
        {
            context.DrawPicture(picture, new RectF64(box.Left + (7 * scale), box.Top + (23 * scale), box.Left + (105 * scale), box.Top + (76 * scale)), 3 * scale);
        }

        context.Recorder.FillRoundedRect(new RoundedRectF64(new RectF64(0, top, FolderWidth, 93), 7), paints.Edge, transform);
        context.Recorder.FillRoundedRect(new RoundedRectF64(new RectF64(0, top + Math.Min(1 / scale, 2), FolderWidth, 93), 7), paints.Front, transform);
        if (mark is not null)
        {
            var side = Math.Min((93 - top) * .5, 28) * scale;
            context.Icon(mark, RectF64.FromSize(box.Left + ((box.Width - side) / 2), box.Top + ((top + 93) / 2 * scale) - (side / 2), side, side), paints.Mark);
        }
    }

    /// <summary>The ground of a tile or a preview without a picture, on which a white sheet can be seen.</summary>
    public static ThemeColor GetGround(this Theme theme) => theme.Mode == ThemeMode.Light ? ThemeColor.Well : ThemeColor.PlateLow;

    /// <summary>Draws the page of a file: a sheet with the sign of its type and a band in the color of the type, with the ending of its name when there is room, and otherwise a slim one. A film is a piece of film.</summary>
    public static void DrawPage(this DrawContext context, RectF64 place, FileType type, ReadOnlySpan<char> name)
    {
        if (type == FileType.Film)
        {
            DrawFilm(context, place);
            return;
        }

        var (box, scale) = Fit(place, PageWidth);
        var transform = GetTransform(context, box, scale);
        var (line, stroke) = (context.GetColor(ThemeColor.LineStrong), new Stroke(1 / scale) { Join = LineJoin.Round });
        Span<char> ending = stackalloc char[LongestEnding];
        var letters = context.Sizes.GetText(TextKind.Overline);
        var count = Band * scale >= letters.Size * LettersInBand ? WriteEnding(name, ending) : 0;
        context.Recorder.Fill(s_page, context.GetColor(ThemeColor.Key), transform);
        context.Recorder.Fill(s_ear, context.GetColor(context.Theme.Mode == ThemeMode.Light ? ThemeColor.Plate : ThemeColor.KeyHover), transform);
        context.Recorder.Fill(count > 0 ? s_band : s_slimBand, context.GetColor(FileHues.Get(type)), transform);
        context.Recorder.Stroke(s_ear, stroke, line, transform);
        context.Recorder.Stroke(s_page, stroke, line, transform);

        // Without letters the sign has more room
        var side = (count > 0 ? 36 : 44) * scale;
        context.Icon(FileHues.GetIcon(type), RectF64.FromSize(box.Left + ((box.Width - side) / 2), box.Top + (50 * scale) - (side / 2), side, side), FileHues.Get(type));
        if (count > 0)
        {
            context.Text(ending[..count], new RectF64(box.Left, box.Bottom - (Band * scale / 2) - (letters.LineHeight / 2), box.Right, box.Bottom), TextKind.Overline, GetInk(context.GetColor(FileHues.Get(type))), TextAlign.Center);
        }
    }

    /// <summary>Draws a piece of film with the sign that plays it.</summary>
    private static void DrawFilm(DrawContext context, RectF64 place)
    {
        const int Holes = 7;
        var width = Math.Min(place.Width, place.Height * FilmShape);
        var (height, isLight) = (width / FilmShape, context.Theme.Mode == ThemeMode.Light);
        var box = RectF64.FromSize(place.Left + ((place.Width - width) / 2), place.Top + ((place.Height - height) / 2), width, height);
        var (band, step) = (height * .17, width / Holes);
        context.Fill(box, Math.Min(6, height * .09), isLight ? Mix(context.GetColor(ThemeColor.Plate), context.GetColor(ThemeColor.Ink), .68) : ThemeColor.Key);
        if (!isLight)
        {
            context.Outline(box, Math.Min(6, height * .09), 1, ThemeColor.LineStrong);
        }

        for (var i = 0; i < Holes; i++)
        {
            var left = box.Left + (i * step) + (step * .28);
            context.Fill(RectF64.FromSize(left, box.Top + (band * .32), step * .44, band * .42), band * .1, isLight ? ThemeColor.Plate : ThemeColor.PlateLow);
            context.Fill(RectF64.FromSize(left, box.Bottom - (band * .74), step * .44, band * .42), band * .1, isLight ? ThemeColor.Plate : ThemeColor.PlateLow);
        }

        var (disc, side) = (height * .44, height * .25);
        var hue = FileHues.Get(FileType.Film);
        context.Fill(RectF64.FromSize(box.Center.X - (disc / 2), box.Center.Y - (disc / 2), disc, disc), disc / 2, hue);
        context.Icon(Icons.Play, RectF64.FromSize(box.Center.X - (side * .43), box.Center.Y - (side / 2), side, side), GetMark(context.GetColor(hue)));
    }

    /// <summary>Writes the ending of a name in capitals. One that is long, or that is more than letters and digits, says nothing.</summary>
    internal static int WriteEnding(ReadOnlySpan<char> name, Span<char> ending)
    {
        // .gitignore is a name and no ending
        var dot = name.LastIndexOf('.');
        var text = name[(dot + 1)..];
        if (dot <= 0 || text.Length > ending.Length)
        {
            return 0;
        }

        for (var i = 0; i < text.Length; i++)
        {
            if (!char.IsAsciiLetterOrDigit(text[i]))
            {
                return 0;
            }

            ending[i] = char.ToUpperInvariant(text[i]);
        }

        return text.Length;
    }

    /// <summary>Draws a sign on a small plate in its color.</summary>
    public static void DrawChip(this DrawContext context, RectF64 place, ThemeColor hue, IconData icon)
    {
        var side = Math.Min(place.Width, place.Height);
        var box = RectF64.FromSize(place.Left + ((place.Width - side) / 2), place.Top + ((place.Height - side) / 2), side, side);
        context.Fill(box, side * .28, hue);
        var inner = side * .62;
        context.Icon(icon, RectF64.FromSize(box.Left + ((side - inner) / 2), box.Top + ((side - inner) / 2), inner, inner), GetMark(context.GetColor(hue)));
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
    /// <param name="folder">The color that somebody has given a folder, or <see langword="null"/>.</param>
    /// <param name="radius">The corners of a picture.</param>
    public static void DrawEntry(this DrawContext context, RectF64 place, FileEntry entry, FileContent? content, ThemeColor? folder, double radius)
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
            context.DrawPage(place, FileTypes.Get(entry), entry.Name);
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

    /// <summary>Gets the color of a folder to which nobody has given one. It is a quiet one that follows the accent.</summary>
    public static ThemeColor GetFolderColor(this DrawContext context) => Mix(context.GetColor(ThemeColor.InkFaint), context.GetColor(ThemeColor.Accent), .66);

    private static FolderPaints GetPaints(DrawContext context, ThemeColor? hue)
    {
        var color = context.GetColor(hue ?? context.GetFolderColor());
        var key = (color, context.GetColor(ThemeColor.Plate));
        if (!s_paints.TryGetValue(key, out var paints))
        {
            if (s_paints.Count > MostPaints)
            {
                // Somebody tries many accents. The few that are used now are made again.
                s_paints.Clear();
            }

            s_paints[key] = paints = new FolderPaints(color, key.Item2);
        }

        return paints;
    }

    private static GeometryPath CreateFolder() => new PathBuilder()
        .MoveTo(new(0, 16)).ArcTo(s_corner, 0, ArcSize.Small, SweepDirection.Clockwise, new(7, 9)).LineTo(new(36, 9)).LineTo(new(44, 17)).LineTo(new(105, 17))
        .ArcTo(s_corner, 0, ArcSize.Small, SweepDirection.Clockwise, new(112, 24)).LineTo(new(112, 84)).LineTo(new(0, 84)).Close().Build();

    private static GeometryPath CreatePage()
    {
        var corner = new SizeF64(6, 6);
        return new PathBuilder().MoveTo(new(6, 0)).LineTo(new(PageWidth - 22, 0)).LineTo(new(PageWidth, 22)).LineTo(new(PageWidth, 94)).ArcTo(corner, 0, ArcSize.Small, SweepDirection.Clockwise, new(PageWidth - 6, 100))
            .LineTo(new(6, 100)).ArcTo(corner, 0, ArcSize.Small, SweepDirection.Clockwise, new(0, 94)).LineTo(new(0, 6)).ArcTo(corner, 0, ArcSize.Small, SweepDirection.Clockwise, new(6, 0)).Close().Build();
    }

    private static GeometryPath CreateBand(double height)
    {
        var corner = new SizeF64(6, 6);
        return new PathBuilder().MoveTo(new(0, Box - height)).LineTo(new(PageWidth, Box - height)).LineTo(new(PageWidth, 94)).ArcTo(corner, 0, ArcSize.Small, SweepDirection.Clockwise, new(PageWidth - 6, 100))
            .LineTo(new(6, 100)).ArcTo(corner, 0, ArcSize.Small, SweepDirection.Clockwise, new(0, 94)).Close().Build();
    }

    private static Color Mix(Color color, Color other, double amount) => Color.Lerp(color, other, amount, ColorSpace.Oklab);

    private static double GetLuminance(Color color)
    {
        var linear = color.ToLinear();
        return (linear.X * .2126) + (linear.Y * .7152) + (linear.Z * .0722);
    }

    /// <summary>Gets the color of a sign on a color: white as long as it can be seen, and a dark one on yellow.</summary>
    private static Color GetMark(Color ground) => GetLuminance(ground) > .3 ? Mix(ground, Colors.Black, .74) : Colors.White;

    /// <summary>Gets the color of small letters on a color, white or dark, which needs more contrast than a sign.</summary>
    internal static Color GetInk(Color ground) => GetLuminance(ground) > .18 ? Mix(ground, Colors.Black, .9) : Colors.White;

    /// <summary>What one color becomes on the parts of a folder. It is mixed with the plate on which the folder lies, so that a page with many folders stays calm.</summary>
    private sealed class FolderPaints
    {
        public FolderPaints(Color color, Color plate)
        {
            var isDark = GetLuminance(plate) < .2;
            var front = Mix(color, plate, isDark ? .26 : .3);
            Front = front;
            Edge = Mix(front, Colors.White, isDark ? .22 : .4);
            Back = Mix(front, Colors.Black, isDark ? .24 : .2);
            Sheet = Mix(front, Colors.White, isDark ? .55 : .8);
            Mark = GetMark(front);
        }

        public Paint Back { get; }

        public Paint Sheet { get; }

        public Paint Edge { get; }

        public Paint Front { get; }

        public ThemeColor Mark { get; }
    }
}

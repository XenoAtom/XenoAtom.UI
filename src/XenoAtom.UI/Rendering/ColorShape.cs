// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws colors for all skins: a swatch, and the track of a <see cref="ColorFader"/>.</summary>
internal static class ColorShape
{
    // The squares behind a color through which something can be seen. They are the same in each theme, because the color is what counts.
    private const double Square = 4;
    private static readonly Color s_lightSquare = Color.FromSrgb(255, 255, 255);
    private static readonly Color s_darkSquare = Color.FromSrgb(196, 196, 196);

    /// <summary>For a surface of which only the edges are drawn.</summary>
    public static readonly Color None;

    // The lines over what the screen cannot show.
    private const double LineDistance = 5;
    private const double LineWidth = 1.5;
    private const double LineOpacity = .45;
    private const double AreaLineDistance = 7;
    private const double AreaLineOpacity = .3;
    private static readonly Color s_black = Color.FromSrgb(0, 0, 0);
    private static readonly Color s_white = Color.FromSrgb(255, 255, 255);

    /// <summary>Draws a surface with a color.</summary>
    public static void DrawSwatch(DrawContext context, RectF64 place, double radius, Color color)
    {
        if (color.A < 1)
        {
            using (context.Recorder.Clip(GetShape(place, radius), context.Transform))
            {
                DrawSquares(context, place);
                context.Fill(place, color);
            }
        }
        else
        {
            context.Fill(place, radius, color);
        }
    }

    /// <summary>Draws the colors to which a fader leads, each pixel for its own, with lines over those that the screen cannot show.</summary>
    public static void DrawTrack(ColorFader fader, DrawContext context, RectF64 place, double radius)
    {
        using var clip = context.Recorder.Clip(GetShape(place, radius), context.Transform);
        if (fader.Kind == ColorFaderKind.Alpha)
        {
            DrawSquares(context, place);
        }

        // The first and the last color go on to the ends, because the cap stays inside.
        var pixel = 1 / fader.SystemWindow!.Scale;
        var isVertical = fader.IsVertical;
        var count = (int)Math.Round((isVertical ? place.Height : place.Width) / pixel);
        var (start, lines) = (0, -1);
        var (shown, isKnown) = (default(ColorRgba8), false);
        for (var i = 0; i < count; i++)
        {
            var isOfScreen = fader.TryGetColor(GetValue(fader, (isVertical ? place.Top : place.Left) + ((i + .5) * pixel)), out var color);
            var next = (ColorRgba8)color;
            if (isKnown && next != shown)
            {
                Fill(context, GetPart(place, isVertical, pixel, start, i), shown);
                start = i;
            }

            (shown, isKnown) = (next, true);
            if (isOfScreen && lines >= 0)
            {
                Fill(context, GetPart(place, isVertical, pixel, start, i), shown);
                start = i;
                DrawLines(fader, context, place, GetPart(place, isVertical, pixel, lines, i));
                lines = -1;
            }
            else if (!isOfScreen && lines < 0)
            {
                lines = i;
            }
        }

        if (isKnown)
        {
            Fill(context, GetPart(place, isVertical, pixel, start, count), shown);
        }

        if (lines >= 0)
        {
            DrawLines(fader, context, place, GetPart(place, isVertical, pixel, lines, count));
        }
    }

    /// <summary>Draws the colors of an area, with lines over those that the screen cannot show.</summary>
    public static void DrawArea(ColorArea area, DrawContext context, double radius)
    {
        var (bounds, picture) = (context.Bounds, area.Picture);
        using var clip = context.Recorder.Clip(GetShape(bounds, radius), context.Transform);
        context.Recorder.DrawImage(picture.Get(area), bounds, context.Transform);
        if (picture.Beyond.IsEmpty)
        {
            return;
        }

        // A line goes over dark and light colors, so each is a dark and a light one.
        using var beyond = context.Recorder.Clip(picture.Beyond, context.Transform);
        var lean = LeaningMarks.GetLean(bounds.Height);
        for (var x = -lean; x < bounds.Width; x += AreaLineDistance)
        {
            LeaningMarks.Fill(context, RectF64.FromSize(x, 0, 1, bounds.Height), isRightToLeft: false, s_black.WithAlpha(AreaLineOpacity));
            LeaningMarks.Fill(context, RectF64.FromSize(x + 1, 0, 1, bounds.Height), isRightToLeft: false, s_white.WithAlpha(AreaLineOpacity));
        }
    }

    /// <summary>Draws the handle of an area: the color of now in a white and a dark ring, so that it is seen on each color.</summary>
    public static void DrawHandle(DrawContext context, RectF64 place, double radius, Color color)
    {
        Fill(context, place, s_black.WithAlpha(.55));
        Fill(context, place.Inflate(-1), s_white);
        Fill(context, place.Inflate(-3), color);

        void Fill(DrawContext context, RectF64 part, Color fill) => context.Fill(part, radius > 0 ? part.Width / 2 : 0, fill);
    }

    /// <summary>Gets black or white, whatever is seen better on a color.</summary>
    public static Color GetInk(Color color) => ThemeColors.GetContrast(color, s_black) > ThemeColors.GetContrast(color, s_white) ? s_black : s_white;

    /// <summary>Gets the value at a place of the track. Beyond the way of the cap it is the first or the last one.</summary>
    private static double GetValue(ColorFader fader, double x)
    {
        var (minimum, maximum) = (fader.Minimum, fader.Maximum);
        var (first, last) = (fader.GetPlace(minimum), fader.GetPlace(maximum));
        return last == first ? minimum : minimum + (Math.Clamp((x - first) / (last - first), 0, 1) * (maximum - minimum));
    }

    private static RoundedRectF64 GetShape(RectF64 place, double radius) => new(place, radius);

    private static RectF64 GetPart(RectF64 place, bool isVertical, double pixel, int from, int to)
        => isVertical
            ? new(place.Left, place.Top + (from * pixel), place.Right, place.Top + (to * pixel))
            : new(place.Left + (from * pixel), place.Top, place.Left + (to * pixel), place.Bottom);

    private static void Fill(DrawContext context, RectF64 part, ColorRgba8 color)
    {
        if (part is { Width: > 0, Height: > 0 })
        {
            context.Recorder.FillRect(part, (Color)color, context.Transform);
        }
    }

    private static void DrawSquares(DrawContext context, RectF64 place)
    {
        context.Fill(place, s_lightSquare);
        var (columns, rows) = ((int)Math.Ceiling(place.Width / Square), (int)Math.Ceiling(place.Height / Square));
        for (var row = 0; row < rows; row++)
        {
            for (var column = row & 1; column < columns; column += 2)
            {
                context.Fill(RectF64.FromSize(place.Left + (column * Square), place.Top + (row * Square), Square, Square), s_darkSquare);
            }
        }
    }

    /// <summary>Draws leaning lines over a part of a track. They stay where they are when the part begins somewhere else.</summary>
    private static void DrawLines(ColorFader fader, DrawContext context, RectF64 track, RectF64 part)
    {
        using var clip = context.Recorder.Clip(part, context.Transform);
        var lean = LeaningMarks.GetLean(track.Height);
        for (var i = (int)Math.Floor((part.Left - track.Left - lean) / LineDistance); track.Left + (i * LineDistance) < part.Right; i++)
        {
            var left = track.Left + (i * LineDistance);
            fader.TryGetColor(GetValue(fader, left + (lean / 2)), out var color);
            var ink = GetInk(color);
            LeaningMarks.Fill(context, RectF64.FromSize(left, track.Top, LineWidth, track.Height), isRightToLeft: false, ink.WithAlpha(LineOpacity));
        }
    }
}

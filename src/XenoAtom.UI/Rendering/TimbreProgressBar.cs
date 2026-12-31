// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>
/// Draws progress as a solid piece that lies over a row of marks. All of it leans as the logo does. The front of the piece shines, and is exactly where the work is. When nobody
/// knows how long it takes, a shorter piece runs over the marks.
/// </summary>
public class TimbreProgressBar : ControlRenderer<ProgressBar>
{
    private const double Height = 8;
    private const double Mark = 3;
    private const double Pitch = 5;

    /// <summary>Gets the renderer.</summary>
    public static TimbreProgressBar Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(ProgressBar control, MeasureContext context)
        => new(context.RoundUp(new SizeF64(120, Height))) { Min = new SizeF64(4 * Pitch, Height), ShrinkX = 1 };

    /// <inheritdoc/>
    public override void Render(ProgressBar control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var lean = LeaningMarks.GetLean(Height);
        var track = RectF64.FromSize(0, Visual.Round((context.Bounds.Height - Height) / 2, control.SystemWindow!.Scale), context.Bounds.Width - lean, Height);
        if (!(track.Width > 0))
        {
            return;
        }

        var (length, color) = (track.Width, ProgressShape.GetColor(control));
        var room = Math.Min(length, ProgressShape.GetSignRoom(control, Height));
        var sign = room > 0 ? ProgressShape.GetSignPlace(control, length, room, Mark, length / 4) : (Start: length, End: length);
        if (room > 0)
        {
            using (Open(control, context, track, 0, sign.Start, lean))
            {
                DrawMarks(control, context, track);
            }

            using (Open(control, context, track, GetNextMark(length, sign.End), length, lean))
            {
                DrawMarks(control, context, track);
            }
        }
        else
        {
            DrawMarks(control, context, track);
        }

        var (known, end) = control.GetMoments();
        var piece = RectF64.FromSize(0, track.Top, length / 4, Height);
        var full = new RectF64(ProgressShape.Start, track.Top, length, track.Bottom);

        var done = ProgressShape.GetDone(control, room);
        var ways = done is null ? default : ProgressShape.GetWays(done.Value, length, room, Mark);
        if (done is { } value)
        {
            // It goes with the piece also when it is not seen, so that it is at the front when it is.
            using (ProgressShape.Follow(control, context, ProgressShape.Light, value, ways.Sign))
            {
                if (value > 0 && room > 0)
                {
                    ProgressShape.DrawSign(control, context, ProgressShape.Mirror(control, context, RectF64.FromSize(lean / 2, track.Top, length, Height)), color);
                }
                else if (value > 0)
                {
                    DrawLight(control, context, track);
                }
            }
        }

        using (Open(control, context, track, 0, length, lean))
        {
            if (control.SecondDone is { } second)
            {
                using (room > 0 ? Open(control, context, track, sign.End, length, lean) : default)
                using (ProgressShape.Follow(control, context, ProgressShape.Second, second, length, Mark))
                {
                    DrawPiece(control, context, full, context.GetColor(color).WithAlpha(ProgressShape.SecondStrength));
                }
            }

            if (ProgressShape.RunsOut(control, context, known))
            {
                using (ProgressShape.RunOut(control, context, length, length / 4, known!.Value))
                {
                    DrawPiece(control, context, piece, color);
                }
            }

            if (done is null)
            {
                ProgressShape.Wait(control, context, ProgressShape.Light, length);
                ProgressShape.Wait(control, context, ProgressShape.Piece, length);
            }

            if (done is not null)
            {
                using (ProgressShape.Follow(control, context, ProgressShape.Piece, done.Value, ways.Piece))
                {
                    DrawPiece(control, context, full, color);
                }
            }
            else if (ProgressShape.Runs(control))
            {
                using (ProgressShape.Run(control, context, length, piece.Width))
                {
                    DrawPiece(control, context, piece, color);
                }
            }
            else
            {
                DrawPiece(control, context, RectF64.FromSize(ProgressShape.GetRest(length, piece.Width), track.Top, piece.Width - room, Height), color);
            }

            if (end is { } ended)
            {
                for (var i = 0; i < ProgressShape.Glints; i++)
                {
                    var light = color;
                    using (ProgressShape.Glint(control, context, RectF64.FromSize(0, track.Top, context.Bounds.Width, Height), ended, i, ref light))
                    {
                        DrawPiece(control, context, full, light);
                    }
                }
            }
        }

        // Over the edges of the opening, which leans.
        if (done is null && !ProgressShape.Runs(control) && room > 0)
        {
            ProgressShape.DrawSign(control, context, ProgressShape.Mirror(control, context, RectF64.FromSize(ProgressShape.GetRest(length, piece.Width) + (lean / 2), track.Top, piece.Width, Height)), color);
        }
    }

    // The marks after a sign begin with a whole one. It begins a little earlier, so that its smooth edge is not cut.
    private static double GetNextMark(double length, double place)
    {
        var gaps = Math.Round((length - Mark) / Pitch);
        return gaps > 0 ? Math.Min(length, (Math.Ceiling(place * gaps / (length - Mark)) * (length - Mark) / gaps) - .5) : length;
    }

    // Lets what is drawn be seen from one place of the track to another one, with the ends of the marks.
    private static PartScope Open(ProgressBar control, DrawContext context, RectF64 track, double start, double end, double lean)
        => context.Clipping(ProgressShape.Mirror(control, context, new RectF64(start, track.Top, Math.Max(start, end), track.Bottom)), control.IsRightToLeft ? -lean : lean);

    /// <summary>Draws the marks of what is left, on the whole track. They fill it from end to end.</summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="track">The place of the lower edge, from the start of the line of text, with its height.</param>
    protected virtual void DrawMarks(ProgressBar control, DrawContext context, RectF64 track)
    {
        ArgumentNullException.ThrowIfNull(control);
        var mark = Math.Min(Mark, track.Width);
        var gaps = Math.Round((track.Width - mark) / Pitch);
        for (var i = 0; i <= gaps; i++)
        {
            var left = track.Left + (gaps == 0 ? 0 : i * (track.Width - mark) / gaps);
            LeaningMarks.Fill(context, RectF64.FromSize(left, track.Top, mark, track.Height), control.IsRightToLeft, ThemeColor.Rest);
        }
    }

    /// <summary>Draws the solid piece. It moves, and only what is on the track is seen of it.</summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of its lower edge, from the start of the line of text, with its height.</param>
    /// <param name="color">The color.</param>
    protected virtual void DrawPiece(ProgressBar control, DrawContext context, RectF64 place, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(control);

        // It is higher than the track, and its sides go on in the same line. So the track alone decides about the upper and the lower edge.
        var more = LeaningMarks.GetLean(1);
        LeaningMarks.Fill(context, new RectF64(place.Left - more, place.Top - 1, place.Right - more, place.Bottom + 1), control.IsRightToLeft, color);
    }

    // The theme has a light for its own color. Another one is as strong as that.
    private static Color GetLight(DrawContext context, ThemeColor color)
    {
        var light = context.GetColor(ThemeColor.GlowSignal);
        return color == ThemeColor.Signal ? light : context.GetColor(color).WithAlpha(light.A);
    }

    /// <summary>Draws the light around the front of the piece. It moves with it.</summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the lower edge of the piece, from the start of the line of text, with its height.</param>
    protected virtual void DrawLight(ProgressBar control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var center = place.Right + ((LeaningMarks.GetLean(place.Height) - Mark) / 2);
        center = control.IsRightToLeft ? context.Bounds.Right - center : center;
        context.Shadow(RectF64.FromSize(center - 2, place.Top, 4, place.Height), 2, new Shadow { Color = GetLight(context, ProgressShape.GetColor(control)), Blur = 10 });
    }
}

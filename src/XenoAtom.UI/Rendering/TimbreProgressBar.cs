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

        DrawMarks(control, context, track);
        var (length, color) = (track.Width, control.IsFailed ? ThemeColor.Fault : ThemeColor.Signal);
        if (control.Done is { } value)
        {
            // It goes with the piece also when it is not seen, so that it is at the front when it is.
            using (ProgressShape.Follow(control, context, ProgressShape.Light, value, length, Mark))
            {
                if (value > 0 && !control.IsFailed)
                {
                    DrawLight(control, context, track);
                }
            }
        }

        var opening = control.IsRightToLeft ? RectF64.FromSize(lean, track.Top, length, Height) : track;
        using (context.Clipping(opening, control.IsRightToLeft ? -lean : lean))
        {
            if (control.Done is { } done)
            {
                using (ProgressShape.Follow(control, context, ProgressShape.Piece, done, length, Mark))
                {
                    DrawPiece(control, context, new RectF64(ProgressShape.Start, track.Top, length, track.Bottom), color);
                }
            }
            else if (control.IsFailed)
            {
                DrawPiece(control, context, track, color);
            }
            else
            {
                var piece = RectF64.FromSize(0, track.Top, length / 4, Height);
                using (ProgressShape.Run(control, context, length, piece.Width))
                {
                    DrawPiece(control, context, piece, color);
                }
            }
        }
    }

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

    /// <summary>Draws the light around the front of the piece. It moves with it.</summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the lower edge of the piece, from the start of the line of text, with its height.</param>
    protected virtual void DrawLight(ProgressBar control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var center = place.Right + ((LeaningMarks.GetLean(place.Height) - Mark) / 2);
        center = control.IsRightToLeft ? context.Bounds.Right - center : center;
        context.Shadow(RectF64.FromSize(center - 2, place.Top, 4, place.Height), 2, new Shadow { Color = context.GetColor(ThemeColor.GlowSignal), Blur = 10 });
    }
}

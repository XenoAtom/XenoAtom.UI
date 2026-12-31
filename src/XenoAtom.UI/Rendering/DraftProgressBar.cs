// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws progress as a line on a scale.</summary>
public class DraftProgressBar : ControlRenderer<ProgressBar>
{
    private const double Height = 8;
    private const double Line = 3;
    private const int Parts = 10;

    /// <summary>Gets the renderer.</summary>
    public static DraftProgressBar Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(ProgressBar control, MeasureContext context) => TimbreProgressBar.Default.Measure(control, context);

    /// <inheritdoc/>
    public override void Render(ProgressBar control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);

        // In a place that is higher, it is in the middle.
        var (width, top) = (context.Bounds.Width, Math.Floor((context.Bounds.Height - Height) / 2));
        if (!(width > 0))
        {
            return;
        }

        var (color, room) = (ProgressShape.GetColor(control), Math.Min(width, ProgressShape.GetSignRoom(control, Height)));
        var sign = room > 0 ? ProgressShape.GetSignPlace(control, width, room, Line, width / 4) : (Start: width, End: width);
        DrawRest(control, context, top, 0, sign.Start);
        DrawRest(control, context, top, sign.End, width);
        var (known, end) = control.GetMoments();

        var done = ProgressShape.GetDone(control, room);
        using (context.Clipping(RectF64.FromSize(0, top, width, Height)))
        {
            if (control.SecondDone is { } second)
            {
                using (room > 0 ? context.Clipping(ProgressShape.Mirror(control, context, new RectF64(sign.End, top, width, top + Height))) : default)
                using (ProgressShape.Follow(control, context, ProgressShape.Second, second, width, Line))
                {
                    DrawPiece(control, context, top, ProgressShape.Start, width, context.GetColor(color).WithAlpha(ProgressShape.SecondStrength));
                }
            }

            if (ProgressShape.RunsOut(control, context, known))
            {
                using (ProgressShape.RunOut(control, context, width, width / 4, known!.Value))
                {
                    DrawPiece(control, context, top, 0, width / 4, color);
                }
            }

            if (done is { } value)
            {
                var ways = ProgressShape.GetWays(value, width, room, Line);
                using (ProgressShape.Follow(control, context, ProgressShape.Piece, value, ways.Piece))
                {
                    DrawPiece(control, context, top, ProgressShape.Start, width, color);
                }

                using (ProgressShape.Follow(control, context, ProgressShape.Light, value, ways.Sign))
                {
                    if (value > 0)
                    {
                        ProgressShape.DrawSign(control, context, RectF64.FromSize(0, top, width, Height), color);
                    }
                }
            }
            else if (ProgressShape.Runs(control))
            {
                ProgressShape.Wait(control, context, ProgressShape.Piece, width);
                using (ProgressShape.Run(control, context, width, width / 4))
                {
                    DrawPiece(control, context, top, 0, width / 4, color);
                }
            }
            else
            {
                var start = ProgressShape.GetRest(width, width / 4);
                DrawPiece(control, context, top, start, start + (width / 4) - room, color);
                ProgressShape.DrawSign(control, context, RectF64.FromSize(start, top, width / 4, Height), color);
            }

            if (end is { } ended)
            {
                for (var i = 0; i < ProgressShape.Glints; i++)
                {
                    var light = color;
                    using (ProgressShape.Glint(control, context, RectF64.FromSize(0, top, width, Height), ended, i, ref light))
                    {
                        DrawPiece(control, context, top, ProgressShape.Start, width, light);
                    }
                }
            }
        }
    }

    // The line with its marks, from one place of the track to another one. The mark at the end belongs to it.
    private static void DrawRest(ProgressBar control, DrawContext context, double top, double start, double end)
    {
        if (!(end > start))
        {
            return;
        }

        context.Fill(ProgressShape.Mirror(control, context, new RectF64(start, top + ((Height - 1) / 2), end, top + ((Height + 1) / 2))), ThemeColor.Line);
        for (var i = 0; i <= Parts; i++)
        {
            var left = i * (context.Bounds.Width - 1) / Parts;
            if (left >= start && left + 1 <= end)
            {
                context.Fill(ProgressShape.Mirror(control, context, RectF64.FromSize(left, top, 1, Height)), ThemeColor.Line);
            }
        }
    }

    private static void DrawPiece(ProgressBar control, DrawContext context, double top, double start, double end, ThemeColor color)
    {
        var left = control.IsRightToLeft ? context.Bounds.Right - end : start;
        var place = RectF64.FromSize(left, top + ((Height - Line) / 2), end - start, Line);
        context.Fill(place, color);
    }
}

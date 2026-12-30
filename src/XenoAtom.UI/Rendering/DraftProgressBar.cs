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

        context.Fill(RectF64.FromSize(0, top + ((Height - 1) / 2), width, 1), ThemeColor.Line);
        for (var i = 0; i <= Parts; i++)
        {
            context.Fill(RectF64.FromSize(i * (width - 1) / Parts, top, 1, Height), ThemeColor.Line);
        }

        using (context.Clipping(RectF64.FromSize(0, top, width, Height)))
        {
            if (control.Done is { } done)
            {
                using (ProgressShape.Follow(control, context, ProgressShape.Piece, done, width, Line))
                {
                    DrawPiece(control, context, top, ProgressShape.Start, width);
                }
            }
            else if (control.IsFailed)
            {
                DrawPiece(control, context, top, 0, width);
            }
            else
            {
                using (ProgressShape.Run(control, context, width, width / 4))
                {
                    DrawPiece(control, context, top, 0, width / 4);
                }
            }
        }
    }

    private static void DrawPiece(ProgressBar control, DrawContext context, double top, double start, double end)
    {
        var left = control.IsRightToLeft ? context.Bounds.Right - end : start;
        var place = RectF64.FromSize(left, top + ((Height - Line) / 2), end - start, Line);
        context.Fill(place, control.IsFailed ? ThemeColor.Fault : ThemeColor.Signal);
    }
}

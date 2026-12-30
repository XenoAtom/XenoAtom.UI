// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws progress as a line on a scale.</summary>
public class DraftProgressBar : ControlRenderer<ProgressBar>
{
    private const double Height = 8;
    private const int Parts = 10;

    /// <summary>Gets the renderer.</summary>
    public static DraftProgressBar Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(ProgressBar control, MeasureContext context) => TimbreProgressBar.Default.Measure(control, context);

    /// <inheritdoc/>
    public override void Render(ProgressBar control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var width = context.Bounds.Width;
        DrawPart(control, context, 0, 1, 1, ThemeColor.Line);
        var top = GetTop(context);
        for (var i = 0; i <= Parts; i++)
        {
            var place = i * (width - 1) / Parts;
            context.Fill(RectF64.FromSize(place, top, 1, Height), ThemeColor.Line);
        }

        if (control.Done is { } done)
        {
            DrawPart(control, context, 0, done, 3, control.IsFailed ? ThemeColor.Fault : ThemeColor.Signal);
        }
        else if (control.IsFailed)
        {
            DrawPart(control, context, 0, 1, 3, ThemeColor.Fault);
        }
        else if (control.Window!.Application!.TracksReducedMotion)
        {
            DrawPart(control, context, .4, .6, 3, ThemeColor.Signal);
        }
        else
        {
            for (var i = 0; i < Parts; i++)
            {
                using (context.Pulsing(Pulse.Step(Motion.Quarter, i / (double)Parts, (i + 1) / (double)Parts, low: 0)))
                {
                    DrawPart(control, context, i / (double)Parts, (i + 1) / (double)Parts, 3, ThemeColor.Signal);
                }
            }
        }
    }

    private static void DrawPart(ProgressBar control, DrawContext context, double from, double to, double height, ThemeColor color)
    {
        var width = context.Bounds.Width;
        var (left, right) = control.IsRightToLeft ? (1 - to, 1 - from) : (from, to);
        var top = GetTop(context) + ((Height - height) / 2);
        context.Fill(new RectF64(left * width, top, right * width, top + height), color);
    }

    // In a place that is higher, it is in the middle.
    private static double GetTop(DrawContext context) => Math.Floor((context.Bounds.Height - Height) / 2);
}

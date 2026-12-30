// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a bar, or the small one in a legend, with the pattern of its series when it has one.</summary>
internal static class BarShape
{
    private const double Line = 1.5;
    private const double Step = 5;

    /// <summary>Gets the number of the pattern of a series, or 0 for none.</summary>
    public static int GetPattern(DrawContext context, ChartSeries series) => context.Theme.Mode == ThemeMode.HighContrast || series.Chart is BarChart { HasPatterns: true } ? series.Slot % ChartSeries.ColorCount : 0;

    /// <summary>Draws a bar.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="bar">Its shape.</param>
    /// <param name="color">Its color.</param>
    /// <param name="pattern">The number of its pattern. The first one is a plain bar.</param>
    public static void Draw(DrawContext context, in RoundedRectF64 bar, ThemeColor color, int pattern)
    {
        var (recorder, paint, place) = (context.Recorder, context.GetColor(color), bar.Rect);
        if (pattern == 0 || Math.Min(place.Width, place.Height) < 4)
        {
            recorder.FillRoundedRect(bar, paint, context.Transform);
            return;
        }

        Outline(context, bar, paint);
        var inner = place.Deflate(Line);
        switch (pattern)
        {
            case 1:
                // Lines across.
                for (var y = inner.Bottom - Step; y > inner.Top; y -= Step)
                {
                    recorder.FillRect(new RectF64(inner.Left, Math.Max(inner.Top, y), inner.Right, y + (Step / 2)), paint, context.Transform);
                }

                break;
            case 2:
                // Lines upwards.
                for (var x = inner.Left + (Step / 2); x < inner.Right; x += Step)
                {
                    recorder.FillRect(new RectF64(x, inner.Top, Math.Min(inner.Right, x + (Step / 2)), inner.Bottom), paint, context.Transform);
                }

                break;
            case 3:
                // Points.
                for (var y = inner.Bottom - Step + 1; y > inner.Top; y -= Step - 1)
                {
                    for (var x = inner.Left + 1; x + 2 <= inner.Right; x += Step - 1)
                    {
                        recorder.FillRect(new RectF64(x, Math.Max(inner.Top, y), x + 2, y + 2), paint, context.Transform);
                    }
                }

                break;
            case 4:
                // A smaller bar inside.
                recorder.FillRect(place.Deflate(2 * Line), paint, context.Transform);
                break;
        }
    }

    /// <summary>Draws only the edge.</summary>
    public static void Outline(DrawContext context, in RoundedRectF64 bar, Color color)
        => context.Recorder.StrokeRoundedRect(bar.Deflate(Line / 2), new Stroke(Line), color, context.Transform);
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the item that somebody looks at in a <see cref="BarChart"/>: a veil over it, and a plate with its values when they do not stand at the bars.</summary>
public class TimbreBarCursor : ControlRenderer<BarCursor>
{
    private const double Gap = 10;

    /// <summary>Gets the renderer.</summary>
    public static TimbreBarCursor Default { get; } = new();

    /// <inheritdoc/>
    public override void Render(BarCursor control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var chart = control.Chart;
        _ = chart.FrameVersion;
        var (frame, item) = (chart.Frame, chart.Current);
        if (item < frame.First || item >= frame.End || !chart.IsEffectivelyEnabled)
        {
            return;
        }

        var band = frame.GetBand(item);
        band = chart.IsHorizontal
            ? new RectF64(band.Left, Math.Max(band.Top, frame.Plot.Top), band.Right, Math.Min(band.Bottom, frame.Plot.Bottom))
            : new RectF64(Math.Max(band.Left, frame.Plot.Left), band.Top, Math.Min(band.Right, frame.Plot.Right), band.Bottom);
        DrawVeil(control, context, band);
        if (!frame.TellsAll)
        {
            var size = ChartPlate.Write(chart, control.Texts, item, chart.CurrentSeries, Math.Max(80, context.Bounds.Width / 2));
            var place = FindPlace(chart, context.Bounds, size, item, band);
            DrawFace(control, context, place);
            ChartPlate.Draw(context, chart, control.Texts, item, place);
        }
    }

    /// <summary>Draws the veil over an item. It lies over the bars, so they are not drawn again when the pointer moves. Light adds up, so on a dark plate very little is enough.</summary>
    /// <param name="control">What follows the pointer.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the item.</param>
    protected virtual void DrawVeil(BarCursor control, DrawContext context, RectF64 place)
        => context.Recorder.FillRoundedRect(new RoundedRectF64(place, Math.Min(context.Theme.Sizes.ChoiceRadius, place.Width / 2)), context.GetColor(ThemeColor.Ink).WithAlpha(context.Theme.Mode switch { ThemeMode.Light => .06, ThemeMode.HighContrast => .05, _ => .012 }), context.Transform);

    /// <summary>Draws the plate behind the values.</summary>
    /// <param name="control">What follows the pointer.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the plate.</param>
    protected virtual void DrawFace(BarCursor control, DrawContext context, RectF64 place) => ChartParts.DrawPlate(context, place);

    /// <summary>Finds a place for the values: beside a column at the side with more room, and behind the end of the longest bar to the side, or below or above the item when there is no room.</summary>
    private static RectF64 FindPlace(BarChart chart, RectF64 bounds, SizeF64 size, int item, RectF64 band)
    {
        var (frame, bars) = (chart.Frame, band);
        var (left, top) = (0d, 0d);
        if (!chart.IsHorizontal)
        {
            left = bounds.Right - band.Right >= band.Left ? band.Right + Gap : band.Left - Gap - size.Width;
            top = frame.Plot.Top + 6;
        }
        else
        {
            var isFirst = true;
            for (var i = 0; i < chart.SeriesCount; i++)
            {
                if (frame.TryGetBar(item, i, out var bar))
                {
                    bars = isFirst ? bar.Place : new RectF64(Math.Min(bars.Left, bar.Place.Left), bars.Top, Math.Max(bars.Right, bar.Place.Right), bars.Bottom);
                    isFirst = false;
                }
            }

            // Values at the bars have their room there too.
            var room = frame.HasLabels ? 64 : 0;
            left = chart.IsRightToLeft ? (isFirst ? frame.Inner.Right : bars.Left) - Gap - room - size.Width : (isFirst ? frame.Inner.Left : bars.Right) + Gap + room;
            var isBeside = left >= 0 && left + size.Width <= bounds.Right;
            top = isBeside ? band.Center.Y - (size.Height / 2) : bounds.Bottom - band.Bottom >= size.Height + Gap || band.Top < size.Height + Gap ? band.Bottom + (Gap / 2) : band.Top - (Gap / 2) - size.Height;
        }

        return RectF64.FromSize(
            Math.Round(Math.Clamp(left, 0, Math.Max(0, bounds.Right - size.Width))),
            Math.Round(Math.Clamp(top, 0, Math.Max(0, bounds.Bottom - size.Height))),
            size.Width,
            size.Height);
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a gauge as a line on a round scale, with a mark where each limit or each color begins. The end of the line is a line across, or a needle.</summary>
public class DraftGauge : ControlRenderer<Gauge>
{
    /// <summary>Gets the renderer.</summary>
    public static DraftGauge Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Gauge control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return GaugeShape.Measure(control, context);
    }

    /// <inheritdoc/>
    public override void Arrange(Gauge control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        GaugeShape.Arrange(control, context, GaugeShape.GetPlace(control, context.Bounds));
    }

    /// <inheritdoc/>
    public override void Render(Gauge control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var place = GaugeShape.GetPlace(control, context.Bounds);
        if (!(place.Radius > 2))
        {
            return;
        }

        var paint = Keep(control, static () => new ArcPaint());
        var (ink, line) = control.IsEffectivelyEnabled ? (ThemeColor.Ink, ThemeColor.LineStrong) : (ThemeColor.InkOff, ThemeColor.Line);
        var (middle, breadth) = (place.Radius - (place.Thickness / 2), Math.Min(place.Thickness, 3));
        paint.Stroke(context, place, middle + .5, 1, place.Start, place.Sweep, line);
        if (!place.IsRing)
        {
            place.DrawSpoke(context, place.Start, place.InnerRadius, place.Radius, 1, line);
            place.DrawSpoke(context, place.GetAngle(1), place.InnerRadius, place.Radius, 1, line);
        }

        var zones = LevelShape.GetZones(control, ofLimits: true);
        while (zones.MoveNext())
        {
            if (zones.From > 0)
            {
                place.DrawSpoke(context, place.GetAngle(zones.From), place.InnerRadius, place.Radius, 1, line);
            }
        }

        GaugeText.DrawScale(control, context, place, line);
        GaugeText.DrawName(control, context, place);
        if (LevelShape.TryGetTarget(control, out var target))
        {
            place.DrawSpoke(context, place.GetAngle(target), place.InnerRadius - 1, place.Radius + 3, 3, ink);
            place.DrawSpoke(context, place.GetAngle(target), place.InnerRadius, place.Radius + 2, 1, ThemeColor.Plate);
        }

        if (GaugeShape.TryHoldPeak(control, context, place, 1, out var scope))
        {
            using (scope)
            {
                paint.Stroke(context, place, place.Radius, place.Thickness, 0, Math.Tau, ink);
            }
        }

        if (control.Content is { } content)
        {
            context.Draw(content);
        }
        else
        {
            GaugeText.DrawNumber(control, context, place);
        }

        if (!double.IsFinite(control.Value))
        {
            return;
        }

        if (control.Kind == GaugeKind.Needle)
        {
            using (GaugeShape.Turn(control, context, place))
            {
                var tail = control.Arc == GaugeArc.Flat ? place.Radius * .3 : 0;
                context.Fill(RectF64.FromSize(place.Center.X + tail, place.Center.Y - .75, Math.Max(0, place.InnerRadius - tail), 1.5), ink);
            }

            return;
        }

        using (GaugeShape.Light(control, context, place))
        {
            paint.DrawLight(control, context, place, middle + (breadth / 2), breadth, gap: 0);
        }

        if (LevelShape.TryGetStart(control, out _))
        {
            using (GaugeShape.Light(control, context, place, isLow: true))
            {
                paint.DrawLight(control, context, place, middle + (breadth / 2), breadth, gap: 0);
            }
        }

        using (GaugeShape.Point(control, context, place, 1.5))
        {
            paint.Stroke(context, place, place.Radius, place.Thickness, 0, Math.Tau, ink);
        }
    }
}

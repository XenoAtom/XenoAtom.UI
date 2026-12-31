// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>
/// Draws a gauge as an instrument behind glass: marks that are lit, as a <see cref="TimbreMeter"/> that is bent, a thin band, or a needle. A thin line outside says where each limit
/// begins. A small one is a solid arc.
/// </summary>
public class TimbreGauge : ControlRenderer<Gauge>
{
    private const double LimitLine = 2;
    private const double PeakLine = 2;

    // The light beside the arc in the dark: how far it goes, in thin rings that lie over each other, and how much each of them has.
    private const double Glow = 9;
    private const int GlowRings = 6;
    private const double GlowPart = .045;

    /// <summary>Gets the renderer.</summary>
    public static TimbreGauge Default { get; } = new();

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

        var hasValue = double.IsFinite(control.Value);
        DrawFace(control, context, place);
        if (hasValue && control.Kind != GaugeKind.Needle)
        {
            using (GaugeShape.Light(control, context, place))
            {
                DrawFill(control, context, place);
            }

            if (LevelShape.TryGetStart(control, out var start))
            {
                using (GaugeShape.Light(control, context, place, isLow: true))
                {
                    DrawFill(control, context, place);
                }
            }

            if (control.Kind == GaugeKind.Band)
            {
                DrawStart(control, context, place, start);
            }
        }

        if (LevelShape.TryGetTarget(control, out var target))
        {
            DrawTarget(control, context, place, place.GetAngle(target));
        }

        var width = GaugeShape.HasDetails(place) ? Math.Clamp(place.Radius * .035, 2, 4) : 2;
        if (GaugeShape.TryHoldPeak(control, context, place, Math.Min(width, PeakLine), out var scope))
        {
            using (scope)
            {
                DrawPeak(control, context, place);
            }
        }

        if (hasValue && control.Kind == GaugeKind.Marks)
        {
            using (GaugeShape.Point(control, context, place, width))
            {
                DrawMark(control, context, place);
            }
        }
        else if (hasValue && control.Kind == GaugeKind.Band)
        {
            using (GaugeShape.Turn(control, context, place))
            {
                DrawEnd(control, context, place);
            }
        }

        if (control.Content is { } content)
        {
            context.Draw(content);
        }
        else
        {
            DrawNumber(control, context, place);
        }

        if (control.Kind == GaugeKind.Needle)
        {
            if (hasValue)
            {
                using (GaugeShape.Turn(control, context, place))
                {
                    DrawNeedle(control, context, place);
                }
            }

            DrawHub(control, context, place);
        }
    }

    /// <summary>Draws what stays: the arc without a light, the lines of the limits, the scale and the name. With a needle, it is the arc in all of its colors.</summary>
    /// <param name="control">The gauge.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the arc.</param>
    protected virtual void DrawFace(Gauge control, DrawContext context, in ArcPlace place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (paint, hasDetails) = (GetPaint(control), GaugeShape.HasDetails(place));
        if (control.Kind == GaugeKind.Needle && (control.Colors is not null || LevelShape.HasLimits(control)))
        {
            paint.DrawLight(control, context, place, place.Radius, place.Thickness, gap: 1.5);
        }
        else if (control.Kind == GaugeKind.Marks && hasDetails)
        {
            DrawMarks(control, context, place, isLit: false);
        }
        else
        {
            paint.DrawRest(control, context, place, gap: 1.5);
        }

        if (control.Kind == GaugeKind.Band && !place.IsRing)
        {
            place.DrawDot(context, place.Start, 0, ThemeColor.Rest);
            place.DrawDot(context, place.GetAngle(1), 0, ThemeColor.Rest);
        }

        if (hasDetails)
        {
            if (control.Kind != GaugeKind.Needle)
            {
                paint.DrawLimits(control, context, place, LimitLine);
            }

            GaugeText.DrawScale(control, context, place, control.IsEffectivelyEnabled ? ThemeColor.LineStrong : ThemeColor.Line);
        }

        GaugeText.DrawName(control, context, place);
    }

    /// <summary>Draws the light of the whole arc. Only what is before the value is seen of it.</summary>
    /// <inheritdoc cref="DrawFace"/>
    protected virtual void DrawFill(Gauge control, DrawContext context, in ArcPlace place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var paint = GetPaint(control);
        if (GaugeShape.HasDetails(place) && control.Kind == GaugeKind.Marks)
        {
            if (control.IsEffectivelyEnabled && context.GetColor(ThemeColor.GlowSignal).A > 0)
            {
                for (var i = 1; i <= GlowRings; i++)
                {
                    // Beside the marks and not between them, so that they stay clear.
                    var room = Math.Min(Glow, place.Thickness * .7) * i / GlowRings;
                    paint.DrawLight(control, context, place, place.Radius + room, room, gap: 0, GlowPart);
                    paint.DrawLight(control, context, place, place.InnerRadius, room, gap: 0, GlowPart);
                }
            }

            DrawMarks(control, context, place, isLit: true);
            return;
        }

        paint.DrawLight(control, context, place, place.Radius, place.Thickness, gap: 1.5);
    }

    /// <summary>Draws the round start of a band.</summary>
    /// <param name="control">The gauge.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the arc.</param>
    /// <param name="fraction">Where the light begins, from 0 to 1.</param>
    protected virtual void DrawStart(Gauge control, DrawContext context, in ArcPlace place, double fraction)
    {
        ArgumentNullException.ThrowIfNull(control);
        place.DrawDot(context, place.GetAngle(fraction), 0, LevelShape.GetColor(control, context.Theme, fraction));
    }

    /// <summary>Draws a ring in the color of the mark at the value. Only this mark is seen of it.</summary>
    /// <inheritdoc cref="DrawFace"/>
    protected virtual void DrawMark(Gauge control, DrawContext context, in ArcPlace place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var room = GaugeShape.HasDetails(place) ? 2 : 0;
        GetPaint(control).Stroke(context, place, place.Radius + room, place.Thickness + (2 * room), 0, Math.Tau, control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
    }

    /// <summary>Draws the round end of a band, to the right of the center. It is turned to the value.</summary>
    /// <inheritdoc cref="DrawFace"/>
    protected virtual void DrawEnd(Gauge control, DrawContext context, in ArcPlace place)
    {
        ArgumentNullException.ThrowIfNull(control);
        place.DrawDot(context, 0, 0, LevelShape.GetColor(control, context.Theme, control.Fraction));
        if (GaugeShape.HasDetails(place) && control.IsEffectivelyEnabled)
        {
            // A light point, so that the end is clear in each color.
            place.DrawDot(context, 0, -place.Thickness * .28, context.Theme.Mode == ThemeMode.Light ? ThemeColor.Plate : ThemeColor.Ink);
        }
    }

    /// <summary>Draws the needle, to the right of the center. It is turned to the value.</summary>
    /// <inheritdoc cref="DrawFace"/>
    protected virtual void DrawNeedle(Gauge control, DrawContext context, in ArcPlace place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (center, half) = (place.Center, Math.Clamp(place.Radius * .03, 1, 4));
        var (tail, tip) = (control.Arc == GaugeArc.Flat ? place.Radius * .3 : 0, place.InnerRadius - (GaugeShape.HasDetails(place) ? 2 : 0));
        var path = GetPaint(control).Path.Clear();
        path.MoveTo(new PointF64(center.X + tail, center.Y - half)).LineTo(new PointF64(center.X + tip, center.Y - .6)).LineTo(new PointF64(center.X + tip, center.Y + .6));
        path.LineTo(new PointF64(center.X + tail, center.Y + half)).Close();
        var color = !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.Colors is null ? control.Color : ThemeColor.Ink;
        context.Recorder.Fill(path, context.GetColor(color), context.Transform);
    }

    /// <summary>Draws the center on which the needle turns. A flat gauge has it below its edge.</summary>
    /// <inheritdoc cref="DrawFace"/>
    protected virtual void DrawHub(Gauge control, DrawContext context, in ArcPlace place)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Arc != GaugeArc.Flat)
        {
            var radius = Math.Clamp(place.Radius * .085, 2, 11);
            KnobLook.Draw(context, place.Center, radius, control.IsEffectivelyEnabled);
        }
    }

    /// <summary>Draws the mark of the value to reach. It points to the arc from outside.</summary>
    /// <param name="control">The gauge.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the arc.</param>
    /// <param name="angle">Where the mark is.</param>
    protected virtual void DrawTarget(Gauge control, DrawContext context, in ArcPlace place, double angle)
    {
        ArgumentNullException.ThrowIfNull(control);
        var ink = control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff;
        if (!GaugeShape.HasDetails(place))
        {
            place.DrawSpoke(context, angle, place.InnerRadius, place.Radius, 1.5, ink);
            return;
        }

        var (outer, half) = (place.Radius + GaugeShape.Outside + 2, 3.5 / place.Radius);
        var path = GetPaint(control).Path.Clear();
        path.MoveTo(place.GetPoint(angle - half, outer)).LineTo(place.GetPoint(angle + half, outer)).LineTo(place.GetPoint(angle, place.Radius - 3)).Close();
        context.Recorder.Fill(path, context.GetColor(ink), context.Transform);
    }

    /// <summary>Draws a ring in the color of the mark at the highest value. Only this mark is seen of it.</summary>
    /// <inheritdoc cref="DrawFace"/>
    protected virtual void DrawPeak(Gauge control, DrawContext context, in ArcPlace place)
    {
        ArgumentNullException.ThrowIfNull(control);
        GetPaint(control).Stroke(context, place, place.Radius, place.Thickness, 0, Math.Tau, control.IsEffectivelyEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff);
    }

    /// <summary>Draws the number and its unit in the middle, as large as there is room.</summary>
    /// <inheritdoc cref="DrawFace"/>
    protected virtual void DrawNumber(Gauge control, DrawContext context, in ArcPlace place)
    {
        ArgumentNullException.ThrowIfNull(control);
        GaugeText.DrawNumber(control, context, place);
    }

    private ArcPaint GetPaint(Gauge control) => Keep(control, static () => new ArcPaint());

    private void DrawMarks(Gauge control, DrawContext context, in ArcPlace place, bool isLit)
    {
        var path = GetPaint(control).Path;
        var radius = place.Radius - (place.Thickness / 2);
        var pitch = Math.Clamp(place.Radius * .06, 4.5, 8) / radius;
        var gap = pitch / 3;
        var count = Math.Max(1, (int)Math.Round((place.Sweep + (place.IsRing ? 0 : gap)) / pitch));
        pitch = (place.Sweep + (place.IsRing ? 0 : gap)) / count;
        var first = place.Start + (place.IsRing ? gap / 2 : 0);
        var last = ThemeColor.Inherited;
        path.Clear();
        for (var i = 0; i < count; i++)
        {
            // A mark has one color, the one of its middle.
            var angle = first + (i * pitch);
            var color = isLit ? LevelShape.GetColor(control, context.Theme, (angle + ((pitch - gap) / 2) - place.Start) / place.Sweep) : ThemeColor.Rest;
            if (color != last && !path.IsEmpty)
            {
                Flush(context, place, path, last);
            }

            last = color;
            path.MoveTo(place.GetPoint(angle, radius)).ArcAround(place.Center, radius, angle, pitch - gap);
        }

        Flush(context, place, path, last);

        static void Flush(DrawContext context, in ArcPlace place, PathBuilder path, ThemeColor color)
        {
            context.Recorder.Stroke(path, new Stroke(place.Thickness), context.GetColor(color), context.Transform);
            path.Clear();
        }
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a dial as a circle with a line from its edge. The scale around it is thick up to the value.</summary>
public class DraftDial : ControlRenderer<Dial>
{
    /// <summary>Gets the renderer.</summary>
    public static DraftDial Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Dial control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return DialShape.Measure(control, context);
    }

    /// <inheritdoc/>
    public override void Arrange(Dial control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DialShape.Arrange(control, context);
    }

    /// <inheritdoc/>
    public override void Render(Dial control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var place = DialShape.GetPlace(control, context.Bounds);
        var paint = Keep(control, static () => new ArcPaint());
        var (ink, line) = control.IsEffectivelyEnabled ? (ThemeColor.Ink, ThemeColor.LineStrong) : (ThemeColor.InkOff, ThemeColor.Line);
        var angle = place.GetAngle(control.Fraction);
        DialShape.DrawMarks(control, context, place, line);
        if (control.Kind == DialKind.Lights)
        {
            DrawPoints(control, context, place, line);
        }
        else
        {
            var middle = place with { Radius = place.Radius - (place.Thickness / 2) + 1.5, Thickness = 3 };
            paint.Stroke(context, place, middle.Radius - 1, 1, place.Start, place.Sweep, line);
            if (control.IsEffectivelyEnabled && (!control.IsEndless || !double.IsNaN(control.FillFrom)))
            {
                var (from, to) = DialShape.GetFill(control);
                paint.DrawFill(control, context, middle, from, to);
            }
        }

        DialShape.DrawModulation(control, context, paint.Path, place, ThemeColor.Signal, ink);
        if (control.Kind == DialKind.Ring)
        {
            var center = place.GetPoint(angle, place.Radius - (place.Thickness / 2));
            var radius = place.Thickness * (.5 + DialShape.Handle);
            DrawCircle(control, context, new RectF64(center.X - radius, center.Y - radius, center.X + radius, center.Y + radius), radius, ink);
        }
        else
        {
            var radius = DialShape.GetKnob(place);
            DrawCircle(control, context, DialShape.GetBounds(place, radius), radius, ink);
            place.DrawSpoke(context, angle, radius * (control.Content is null && !control.ShowsValue ? .3 : .8), radius, 1.5, ink);
        }

        if (control.Content is { } content)
        {
            context.Draw(content, ink);
        }
        else if (control.ShowsValue)
        {
            GaugeText.DrawValue(control, context, DialShape.GetRoom(control, place), ink);
        }
    }

    /// <inheritdoc/>
    protected override void DrawFocus(Dial control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var place = DialShape.GetPlace(control, context.Bounds);
        var radius = place.Radius + (control.Kind == DialKind.Ring ? place.Thickness * DialShape.Handle : 0) + 3;
        context.Outline(DialShape.GetBounds(place, radius), radius, 1, ThemeColor.Accent);
    }

    private static void DrawCircle(Dial control, DrawContext context, RectF64 bounds, double radius, ThemeColor ink)
    {
        context.Fill(bounds, radius, ThemeColor.Plate);
        if (control.IsEffectivelyEnabled && (control.IsHovered || control.IsPressed))
        {
            context.Fill(bounds, radius, control.IsPressed ? ThemeColor.KeyDown : ThemeColor.Choice);
        }

        context.Outline(bounds, radius, 1, ink);
    }

    /// <summary>Draws a small square for each light. One that is off is a frame.</summary>
    private static void DrawPoints(Dial control, DrawContext context, in ArcPlace place, ThemeColor line)
    {
        var lights = DialShape.GetLights(control, place);
        var (first, last) = DialShape.GetLit(control, place);
        var half = Math.Max(1, place.Thickness / 2);
        for (var i = 0; i < lights; i++)
        {
            var fraction = DialShape.GetLight(place, i, lights);
            var center = place.GetPoint(place.GetAngle(fraction), place.Radius - (place.Thickness / 2));
            var bounds = new RectF64(center.X - half, center.Y - half, center.X + half, center.Y + half);
            if (control.IsEffectivelyEnabled && i >= first && i <= last)
            {
                context.Fill(bounds, DialShape.GetColor(control, context.Theme, fraction));
            }
            else
            {
                context.Outline(bounds, 0, 1, line);
            }
        }
    }
}

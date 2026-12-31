// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a dial as a knob that stands on the plate, with a mark at its edge. The well around it is filled up to the value, or has lights.</summary>
public class TimbreDial : ControlRenderer<Dial>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreDial Default { get; } = new();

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
        DialShape.DrawMarks(control, context, place, control.IsEffectivelyEnabled ? ThemeColor.LineStrong : ThemeColor.Line);
        if (control.Kind == DialKind.Lights)
        {
            DrawLights(control, context, place);
        }
        else
        {
            DrawFace(control, context, place);
            DrawFill(control, context, place);
        }

        DrawModulation(control, context, place);
        if (control.Kind == DialKind.Ring)
        {
            DrawHandle(control, context, place);
        }
        else
        {
            DrawCap(control, context, place);
        }

        if (control.Content is { } content)
        {
            context.Draw(content, control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
        }
        else if (control.ShowsValue)
        {
            DrawValue(control, context, place);
        }
    }

    /// <summary>Draws the track.</summary>
    /// <param name="control">The dial.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the track.</param>
    protected virtual void DrawFace(Dial control, DrawContext context, in ArcPlace place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var color = control.IsEffectivelyEnabled ? ThemeColor.Rest : ThemeColor.Line;
        GetPaint(control).Stroke(context, place, place.Radius, place.Thickness, place.Start, place.Sweep, color);
        if (!place.IsRing)
        {
            place.DrawDot(context, place.Start, 0, color);
            place.DrawDot(context, place.GetAngle(1), 0, color);
        }
    }

    /// <summary>Draws the part of the track up to the value. An angle has none: it is a direction, and not much or little.</summary>
    /// <inheritdoc cref="DrawFace"/>
    protected virtual void DrawFill(Dial control, DrawContext context, in ArcPlace place)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (!control.IsEffectivelyEnabled || (control.IsEndless && double.IsNaN(control.FillFrom)))
        {
            return;
        }

        var (from, to) = DialShape.GetFill(control);
        GetPaint(control).DrawFill(control, context, place, from, to);
        if (to > from)
        {
            place.DrawDot(context, place.GetAngle(from), 0, DialShape.GetColor(control, context.Theme, from));
            place.DrawDot(context, place.GetAngle(to), 0, DialShape.GetColor(control, context.Theme, to));
        }
    }

    /// <summary>Draws lights around the knob. Those up to the value are on, and at least the one of the value.</summary>
    /// <inheritdoc cref="DrawFace"/>
    protected virtual void DrawLights(Dial control, DrawContext context, in ArcPlace place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var count = DialShape.GetLights(control, place);
        var (first, last) = DialShape.GetLit(control, place);
        for (var i = 0; i < count; i++)
        {
            var fraction = DialShape.GetLight(place, i, count);
            var color = !control.IsEffectivelyEnabled ? ThemeColor.Line : i >= first && i <= last ? DialShape.GetColor(control, context.Theme, fraction) : ThemeColor.Rest;
            place.DrawDot(context, place.GetAngle(fraction), 0, color);
        }
    }

    /// <summary>Draws how far something else moves the value, as a thin arc outside of the track, and a dot where the value is now.</summary>
    /// <inheritdoc cref="DrawFace"/>
    protected virtual void DrawModulation(Dial control, DrawContext context, in ArcPlace place)
    {
        ArgumentNullException.ThrowIfNull(control);
        DialShape.DrawModulation(control, context, GetPaint(control).Path, place, ThemeColor.Signal, ThemeColor.Ink);
    }

    /// <summary>Draws the knob with its mark.</summary>
    /// <inheritdoc cref="DrawFace"/>
    protected virtual void DrawCap(Dial control, DrawContext context, in ArcPlace place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (radius, angle) = (DialShape.GetKnob(place), place.GetAngle(control.Fraction));
        KnobLook.Draw(context, place.Center, radius, control.IsEffectivelyEnabled, GetPaint(control).Path, angle);

        // The mark begins at the edge. With something on the face it is short.
        var isFree = control.Content is null && !control.ShowsValue;
        var width = Math.Clamp(radius * .12, 2, 5);
        var color = !control.IsEffectivelyEnabled ? ThemeColor.InkOff
            : context.Theme.Mode == ThemeMode.HighContrast || (control.Colors is null && control.Color == ThemeColor.Accent) ? ThemeColor.CapValue
            : DialShape.GetColor(control, context.Theme, control.Fraction);
        place.DrawSpoke(context, angle, radius * (isFree ? .45 : .8), radius - 1, width, color);
    }

    /// <summary>Draws the handle on the track of a ring.</summary>
    /// <inheritdoc cref="DrawFace"/>
    protected virtual void DrawHandle(Dial control, DrawContext context, in ArcPlace place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var center = place.GetPoint(place.GetAngle(control.Fraction), place.Radius - (place.Thickness / 2));
        var radius = place.Thickness * (.5 + DialShape.Handle);
        KnobLook.Draw(context, center, radius, control.IsEffectivelyEnabled);
        if (control.IsEffectivelyEnabled)
        {
            var dot = Math.Max(1, radius * .36);
            context.Fill(RectF64.FromSize(center.X - dot, center.Y - dot, 2 * dot, 2 * dot), dot, DialShape.GetColor(control, context.Theme, control.Fraction));
        }
    }

    /// <summary>Draws the number, as large as there is room.</summary>
    /// <inheritdoc cref="DrawFace"/>
    protected virtual void DrawValue(Dial control, DrawContext context, in ArcPlace place)
    {
        ArgumentNullException.ThrowIfNull(control);

        // On a cap in high contrast only the color of its lines can be read.
        var ink = control.Kind != DialKind.Ring && context.Theme.Mode == ThemeMode.HighContrast ? ThemeColor.CapLine : ThemeColor.Ink;
        GaugeText.DrawValue(control, context, DialShape.GetRoom(control, place), control.IsEffectivelyEnabled ? ink : ThemeColor.InkOff);
    }

    /// <inheritdoc/>
    /// <remarks>The ring is around the knob and its track.</remarks>
    protected override void DrawFocus(Dial control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var place = DialShape.GetPlace(control, context.Bounds);
        var radius = place.Radius + (control.Kind == DialKind.Ring ? place.Thickness * DialShape.Handle : 0);
        context.FocusRing(DialShape.GetBounds(place, radius), radius);
    }

    private ArcPaint GetPaint(Dial control) => Keep(control, static () => new ArcPaint());
}

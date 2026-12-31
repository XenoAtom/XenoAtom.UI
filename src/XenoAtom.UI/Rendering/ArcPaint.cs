// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>What a renderer keeps to draw arcs: the memory for a shape, and the last blend of several colors.</summary>
internal sealed class ArcPaint
{
    private SweepGradient? _gradient;

    // What the blend was made of.
    private (ColorScale Colors, Theme Theme, ArcPlace Place, double Minimum, double Maximum) _key;

    /// <summary>Gets the memory for a shape.</summary>
    public PathBuilder Path { get; } = new();

    /// <summary>Gets colors that go over into each other along an arc.</summary>
    /// <param name="context">What it is drawn with.</param>
    /// <param name="colors">The colors.</param>
    /// <param name="place">The place of the arc.</param>
    /// <param name="minimum">The value at its start.</param>
    /// <param name="maximum">The value at its end.</param>
    public Paint GetBlend(DrawContext context, ColorScale colors, in ArcPlace place, double minimum, double maximum)
    {
        var key = (colors, context.Theme, place, minimum, maximum);
        if (_gradient is null || !ReferenceEquals(_key.Colors, colors) || !ReferenceEquals(_key.Theme, context.Theme) || !_key.Equals(key))
        {
            var stops = new List<GradientStop> { new(0, context.GetColor(LevelShape.GetColor(colors, context.Theme, 0, minimum, maximum))) };
            foreach (var (from, color) in colors.Stops)
            {
                if (LevelShape.GetStop(from, minimum, maximum) is > 0 and < 1 and var offset)
                {
                    stops.Add(new GradientStop(offset, context.GetColor(color)));
                }
            }

            stops.Add(new GradientStop(1, context.GetColor(LevelShape.GetColor(colors, context.Theme, 1, minimum, maximum))));
            _gradient = new SweepGradient(place.Center, place.Start, place.Start + place.Sweep, stops.ToArray()) { Interpolation = ColorSpace.Oklab };
            _key = key;
        }

        return _gradient;
    }

    /// <summary>Draws a part of a circle in one color.</summary>
    /// <inheritdoc cref="ArcPlace.Stroke(DrawContext, PathBuilder, double, double, double, double, Paint)"/>
    public void Stroke(DrawContext context, in ArcPlace place, double radius, double width, double start, double sweep, ThemeColor color)
        => place.Stroke(context, Path, radius, width, start, sweep, context.GetColor(color));

    /// <summary>Draws the colors of a gauge along a line around its center.</summary>
    /// <param name="control">The gauge.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the arc.</param>
    /// <param name="radius">The outer radius of the line.</param>
    /// <param name="width">The width of the line, inwards.</param>
    /// <param name="gap">The space before each color but the first one, so that they are apart without a color too.</param>
    /// <param name="opacity">How much of it is seen.</param>
    public void DrawLight(Gauge control, DrawContext context, in ArcPlace place, double radius, double width, double gap, double opacity = 1)
    {
        var zones = LevelShape.GetZones(control);
        while (zones.MoveNext())
        {
            var paint = !control.IsEffectivelyEnabled ? context.GetColor(ThemeColor.InkOff)
                : zones.Color.IsInherited ? GetBlend(context, control.Colors!, place, control.Minimum, control.Maximum)
                : context.GetColor(control.Kind == GaugeKind.Needle && zones.IsBase ? ThemeColor.Rest : zones.Color);
            DrawZone(context, place, radius, width, zones.From, zones.To, gap, opacity < 1 ? paint.MultiplyOpacity(opacity) : paint);
        }
    }

    /// <summary>Draws the colors of a dial along a part of its track.</summary>
    public void DrawFill(Dial control, DrawContext context, in ArcPlace place, double from, double to)
    {
        if (control.Colors is not { } colors)
        {
            DrawZone(context, place, place.Radius, place.Thickness, from, to, gap: 0, context.GetColor(control.Color));
            return;
        }

        var zones = new ZoneReader(colors, control.Minimum, control.Maximum);
        while (zones.MoveNext())
        {
            var (start, end) = (Math.Max(from, zones.From), Math.Min(to, zones.To));
            DrawZone(context, place, place.Radius, place.Thickness, start, end, gap: 0, zones.Color.IsInherited ? GetBlend(context, colors, place, control.Minimum, control.Maximum) : context.GetColor(zones.Color));
        }
    }

    /// <summary>Draws the arc without a light. It has a space where each limit or each color begins.</summary>
    public void DrawRest(Gauge control, DrawContext context, in ArcPlace place, double gap)
    {
        var zones = LevelShape.GetZones(control);
        while (zones.MoveNext())
        {
            DrawZone(context, place, place.Radius, place.Thickness, zones.From, zones.To, gap, context.GetColor(ThemeColor.Rest));
        }
    }

    /// <summary>Draws a thin line outside of the arc along each limit, or along each of several colors.</summary>
    public void DrawLimits(Gauge control, DrawContext context, in ArcPlace place, double width)
    {
        if (control.Colors is { IsBlend: true } && !LevelShape.HasLimits(control))
        {
            return;
        }

        var zones = LevelShape.GetZones(control, ofLimits: true);
        while (zones.MoveNext())
        {
            if (!zones.IsBase)
            {
                DrawZone(context, place, place.Radius + GaugeShape.Outside, width, zones.From, zones.To, 2, context.GetColor(control.IsEffectivelyEnabled ? zones.Color : ThemeColor.Line));
            }
        }
    }

    private void DrawZone(DrawContext context, in ArcPlace place, double radius, double width, double from, double to, double gap, Paint paint)
    {
        var space = from > 0 ? gap / Math.Max(1, place.Radius) : 0;
        place.Stroke(context, Path, radius, width, place.GetAngle(from) + space, ((to - from) * place.Sweep) - space, paint);
    }
}

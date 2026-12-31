// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a meter as a line on a scale, with a mark where each limit or each color begins.</summary>
public class DraftMeter : ControlRenderer<Meter>
{
    private const double Line = 3;

    // The length of a piece with one color, for colors that go over into each other.
    private const double Piece = 4;

    /// <summary>Gets the renderer.</summary>
    public static DraftMeter Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Meter control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return MeterShape.Measure(control, context);
    }

    /// <inheritdoc/>
    public override void Render(Meter control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var track = MeterShape.GetTrack(control, context);
        var length = MeterShape.GetLength(control, track);
        if (!(length > 1))
        {
            return;
        }

        Fill(control, context, track, 0, length, 1, ThemeColor.Line);
        Fill(control, context, track, 0, 1, Breadth(control, track), ThemeColor.Line);
        Fill(control, context, track, length - 1, length, Breadth(control, track), ThemeColor.Line);
        var zones = LevelShape.GetZones(control, ofLimits: true);
        while (zones.MoveNext())
        {
            DrawMark(control, context, track, zones.From, ThemeColor.LineStrong);
        }

        using (MeterShape.Light(control, context, track))
        {
            DrawFill(control, context, track);
        }

        if (double.IsFinite(control.Value) && LevelShape.TryGetStart(control, out _))
        {
            using (MeterShape.Light(control, context, track, isLow: true))
            {
                DrawFill(control, context, track);
            }
        }

        var ink = control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff;
        if (LevelShape.TryGetTarget(control, out var target))
        {
            // A frame, so that it is no line of the highest value.
            var place = target * (length - 5);
            context.Outline(MeterShape.GetPart(control, track, place, place + 5), 0, 1, ink);
        }

        if (MeterShape.TryHoldPeak(control, context, track, 1, out var scope))
        {
            using (scope)
            {
                context.Fill(MeterShape.GetPeak(control, track, 1, over: 0), ink);
            }
        }
    }

    private static double Breadth(Meter control, RectF64 track) => control.IsVertical ? track.Width : track.Height;

    private static void DrawFill(Meter control, DrawContext context, RectF64 track)
    {
        var length = MeterShape.GetLength(control, track);
        var zones = LevelShape.GetZones(control);
        while (zones.MoveNext())
        {
            if (!zones.Color.IsInherited)
            {
                Fill(control, context, track, zones.From * length, zones.To * length, Line, control.IsEffectivelyEnabled ? zones.Color : ThemeColor.InkOff);
                continue;
            }

            for (var start = 0d; start < length; start += Piece)
            {
                Fill(control, context, track, start, Math.Min(length, start + Piece + 1), Line, LevelShape.GetColor(control, context.Theme, (start + (Piece / 2)) / length));
            }
        }
    }

    private static void DrawMark(Meter control, DrawContext context, RectF64 track, double place, ThemeColor color)
    {
        if (place is > 0 and < 1)
        {
            var start = Visual.Round(place * MeterShape.GetLength(control, track), control.SystemWindow!.Scale);
            Fill(control, context, track, start, start + 1, Breadth(control, track), color);
        }
    }

    private static void Fill(Meter control, DrawContext context, RectF64 track, double start, double end, double breadth, ThemeColor color)
        => context.Fill(MeterShape.GetPart(control, track, start, end, over: (breadth - Breadth(control, track)) / 2), color);
}

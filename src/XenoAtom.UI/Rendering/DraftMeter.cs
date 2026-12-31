// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a meter as a line on a scale, with a mark where each limit begins.</summary>
public class DraftMeter : ControlRenderer<Meter>
{
    private const double Line = 3;

    /// <summary>Gets the renderer.</summary>
    public static DraftMeter Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Meter control, MeasureContext context) => MeterShape.Measure(context);

    /// <inheritdoc/>
    public override void Render(Meter control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var track = MeterShape.GetTrack(control, context);
        if (!(track.Width > 1))
        {
            return;
        }

        var (caution, fault) = (Math.Min(1, MeterShape.GetPlace(control, control.CautionFrom)), Math.Min(1, MeterShape.GetPlace(control, control.FaultFrom)));
        caution = Math.Min(caution, fault);
        Fill(control, context, track, 0, track.Width, 1, ThemeColor.Line);
        Fill(control, context, track, 0, 1, track.Height, ThemeColor.Line);
        Fill(control, context, track, track.Width - 1, track.Width, track.Height, ThemeColor.Line);
        DrawLimit(control, context, track, caution);
        DrawLimit(control, context, track, fault);
        using (MeterShape.Light(control, context, track))
        {
            Fill(control, context, track, 0, caution * track.Width, Line, MeterShape.GetColor(control, 0));
            Fill(control, context, track, caution * track.Width, fault * track.Width, Line, MeterShape.GetColor(control, caution));
            Fill(control, context, track, fault * track.Width, track.Width, Line, MeterShape.GetColor(control, fault));
        }

        if (MeterShape.TryHoldPeak(control, context, track, 1, out var scope))
        {
            using (scope)
            {
                context.Fill(RectF64.FromSize(0, track.Top, 1, track.Height), control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
            }
        }
    }

    private static void DrawLimit(Meter control, DrawContext context, RectF64 track, double place)
    {
        if (place is > 0 and < 1)
        {
            var left = Visual.Round(place * track.Width, control.SystemWindow!.Scale);
            Fill(control, context, track, left, left + 1, track.Height, ThemeColor.LineStrong);
        }
    }

    private static void Fill(Meter control, DrawContext context, RectF64 track, double start, double end, double height, ThemeColor color)
    {
        if (end > start)
        {
            var middle = (track.Top + track.Bottom) / 2;
            context.Fill(MeterShape.Mirror(control, context, new RectF64(start, middle - (height / 2), end, middle + (height / 2))), color);
        }
    }
}

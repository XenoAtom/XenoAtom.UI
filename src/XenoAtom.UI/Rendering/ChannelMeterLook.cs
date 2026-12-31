// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>
/// Draws a meter as the level of a channel of sound: a smooth light, and a lamp at the end that is lit when the value reaches the largest one. With <see cref="LevelControl.HoldsPeak"/> the lamp stays
/// for two seconds, so that somebody sees a moment of clipping.
/// </summary>
public class ChannelMeterLook : MeterLook
{
    private const double Space = 3;

    /// <summary>Initializes a new instance of the <see cref="ChannelMeterLook"/> class.</summary>
    public ChannelMeterLook() => (Radius, Color) = (2, ThemeColor.Ok);

    private protected override void DrawBar(Meter control, DrawContext context, RectF64 track)
    {
        var (length, side) = (MeterShape.GetLength(control, track), Math.Min(track.Width, track.Height));
        if (length < 4 * side)
        {
            base.DrawBar(control, context, track);
            return;
        }

        var bar = MeterShape.GetPart(control, track, 0, length - side - Space);
        base.DrawBar(control, context, bar);
        var lamp = MeterShape.GetPart(control, track, length - side, length);

        // An empty frame, and a full lamp: it is seen without a color too.
        context.Outline(lamp, GetRadius(lamp), 1, control.IsEffectivelyEnabled ? ThemeColor.LineStrong : ThemeColor.Line);
        if (TryGetClipping(control, out var until))
        {
            DrawLamp(control, context, lamp, until);
        }
    }

    // Gets whether the value is, or was in the last two seconds, at the end of the range, and until when that is seen.
    private static bool TryGetClipping(Meter control, out TimeSpan until)
    {
        until = TimeSpan.MaxValue;
        if (!(control.Maximum > control.Minimum) || !control.IsEffectivelyEnabled)
        {
            return false;
        }

        if (double.IsFinite(control.ShownValue) && control.ShownValue >= control.Maximum)
        {
            return true;
        }

        var peaks = control.GetPeaks();
        for (var i = peaks.Length - 1; i >= 0; i--)
        {
            if (peaks[i].Value >= control.Maximum)
            {
                until = peaks[i].Until;
                return true;
            }
        }

        return false;
    }

    private void DrawLamp(Meter control, DrawContext context, RectF64 lamp, TimeSpan until)
    {
        if (until == TimeSpan.MaxValue)
        {
            context.Fill(lamp, GetRadius(lamp), ThemeColor.Fault);
            return;
        }

        // It leaves its window at its time. The window thread does this, so the app has nothing to do for it.
        using (context.Clipping(lamp))
        using (context.Passing([new(TimeSpan.Zero, default), new(until, default), new(until, new PointF64(0, 2 * lamp.Height))]))
        {
            context.Fill(lamp, GetRadius(lamp), ThemeColor.Fault);
        }
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a meter as a thin line that has all of its colors, with a marker at the value. It says where a value lies among limits, such as a temperature.</summary>
public class MarkerMeterLook : MeterLook
{
    private const double Marker = 4;

    /// <summary>Initializes a new instance of the <see cref="MarkerMeterLook"/> class.</summary>
    public MarkerMeterLook() => Breadth = 4;

    private protected override double Over => 5;

    private protected override void DrawValue(Meter control, DrawContext context, RectF64 track)
    {
        if (!double.IsFinite(control.ShownValue))
        {
            return;
        }

        if (control.Colors is not null || LevelShape.HasLimits(control))
        {
            using (context.ClippingRound(track, GetWindowRadius(track)))
            {
                DrawLight(control, context, track);
            }
        }
        else
        {
            base.DrawValue(control, context, track);
        }
    }

    private protected override void DrawBar(Meter control, DrawContext context, RectF64 track)
    {
        base.DrawBar(control, context, track);
        if (!double.IsFinite(control.ShownValue))
        {
            return;
        }

        // It is over the other marks.
        using (MeterShape.Follow(control, context, MeterShape.FirstOwnPart, MeterShape.GetLength(control, track) - Marker))
        {
            DrawMarker(control, context, MeterShape.GetPart(control, track, 0, Marker, Over));
        }
    }

    /// <summary>Draws the marker, with a space around it.</summary>
    /// <param name="control">The meter.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">Its place at the smallest value. It is moved to the value.</param>
    protected virtual void DrawMarker(Meter control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Fill(control.IsVertical ? new RectF64(place.Left, place.Top - 2, place.Right, place.Bottom + 2) : new RectF64(place.Left - 2, place.Top, place.Right + 2, place.Bottom), ThemeColor.Plate);
        context.Fill(place, Math.Min(place.Width, place.Height) / 2, control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
    }
}

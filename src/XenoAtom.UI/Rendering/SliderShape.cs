// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The layout of a slider and the places of its marks, for all skins.</summary>
internal static class SliderShape
{
    // Marks that are nearer to each other say nothing.
    private const double MinMarkDistance = 3;

    public static SizeHints Measure(Slider control, MeasureContext context)
    {
        var (length, breadth) = Slider.GetCap(context.Sizes);
        var (along, across) = (control.IsVertical ? 104 : 160, breadth + 2);
        var (natural, min) = control.IsVertical ? (new SizeF64(across, along), new SizeF64(across, 3 * length)) : (new SizeF64(along, across), new SizeF64(5 * length, across));
        natural = context.RoundUp(natural);
        return new SizeHints
        {
            Natural = natural,
            Min = context.RoundUp(min),
            GrowX = control.IsVertical ? 0 : 1,
            GrowY = control.IsVertical ? 1 : 0,
            ShrinkX = control.IsVertical ? 0 : 1,
            ShrinkY = control.IsVertical ? 1 : 0,
            Baseline = control.IsVertical ? null : context.GetBaseline(natural.Height),
        };
    }

    /// <summary>Gets the track, from one end of the control to the other.</summary>
    public static RectF64 GetTrack(Slider control, RectF64 bounds, double thickness)
        => control.IsVertical
            ? RectF64.FromSize((bounds.Width - thickness) / 2, 0, thickness, bounds.Height)
            : RectF64.FromSize(0, (bounds.Height - thickness) / 2, bounds.Width, thickness);

    /// <summary>Gets the part of the track from the smallest value to the cap.</summary>
    public static RectF64 GetFill(Slider control, RectF64 track)
    {
        var place = control.GetPlace(control.Value);
        return control.IsVertical ? new RectF64(track.Left, place, track.Right, track.Bottom)
            : control.IsRightToLeft ? new RectF64(place, track.Top, track.Right, track.Bottom)
            : new RectF64(track.Left, track.Top, place, track.Bottom);
    }

    /// <summary>Draws the cap with a line across it.</summary>
    public static void DrawCap(Slider control, DrawContext context, RectF64 place, ThemeColor line)
    {
        var radius = context.Theme.Sizes.CapRadius;
        if (!control.IsEffectivelyEnabled)
        {
            context.Fill(place, radius, ThemeColor.Line);
            return;
        }

        context.Surface(place, radius, ThemeColor.Cap, Relief.Cap);
        var (center, length) = (place.Center, Math.Max(place.Width, place.Height) - 8);
        context.Fill(control.IsVertical ? RectF64.FromSize(center.X - (length / 2), center.Y - .75, length, 1.5) : RectF64.FromSize(center.X - .75, center.Y - (length / 2), 1.5, length), line);
    }

    /// <summary>Draws the cap as a frame.</summary>
    public static void DrawFlatCap(Slider control, DrawContext context, RectF64 place)
    {
        context.Fill(place, ThemeColor.Plate);
        if (control.IsEffectivelyEnabled && (control.IsHovered || control.IsPressed))
        {
            context.Fill(place, control.IsPressed ? ThemeColor.KeyDown : ThemeColor.Choice);
        }

        context.Outline(place, 0, 1, control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
    }

    /// <summary>Draws the marks beside the track: the default value, and those with the same distance.</summary>
    public static void DrawMarks(Slider control, DrawContext context, RectF64 track, ThemeColor color)
    {
        var (minimum, maximum, distance) = (control.Minimum, control.Maximum, control.MarkDistance);
        if (distance > 0 && maximum > minimum && Math.Abs(control.GetPlace(minimum + distance) - control.GetPlace(minimum)) >= MinMarkDistance)
        {
            // The distance in pixels says that there are not many. Half of each, because the range can be larger than the largest number.
            var last = Math.Floor((((maximum / 2) - (minimum / 2)) / distance * 2) + 1e-6);
            for (var i = 0; i <= last; i++)
            {
                DrawMark(control, context, track, color, ((minimum / 2) + (i * (distance / 2))) * 2, 3);
            }
        }

        if (control.DefaultValue is var value && value >= minimum && value <= maximum)
        {
            DrawMark(control, context, track, color, value, 5);
        }
    }

    private static void DrawMark(Slider control, DrawContext context, RectF64 track, ThemeColor color, double value, double length)
    {
        var place = Visual.Round(control.GetPlace(value) - .5, control.SystemWindow!.Scale);
        context.Fill(control.IsVertical ? RectF64.FromSize(track.Right + 2, place, length, 1) : RectF64.FromSize(place, track.Bottom + 2, 1, length), color);
    }
}

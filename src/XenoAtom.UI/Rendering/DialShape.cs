// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The places of a dial, the same in each skin.</summary>
internal static class DialShape
{
    /// <summary>So near to the center nobody can say in which direction the hand is.</summary>
    public const double Dead = 3;

    /// <summary>So far beside the mark the hand still takes it, along the circle.</summary>
    public const double Grip = 8;

    // Marks that are nearer to each other say nothing.
    private const double MinMarkDistance = 3;

    private const double Least = 16;

    /// <summary>How far the handle of a ring goes over its track, as a part of the thickness.</summary>
    public const double Handle = .45;

    public static SizeHints Measure(Dial control, MeasureContext context)
    {
        // As high as a button and a half, so that a thumb has room, and the knob is still a control in a row.
        var diameter = Math.Round(context.Sizes.Control * 1.6);
        if (control.Content is { } content)
        {
            var size = context.Measure(content, LayoutConstraints.Unbounded).Natural;
            diameter = Math.Max(diameter, (double.Hypot(size.Width, size.Height) / .6) + 4);
        }

        // It is round, so a width alone says the height too.
        var set = Math.Max(context.MinSize.Width, context.MinSize.Height);
        diameter = Math.Max(Least, Math.Min(set > 0 ? set : diameter, Math.Min(context.Constraints.MaxWidth, context.Constraints.MaxHeight)));
        return new SizeHints(context.RoundUp(new SizeF64(diameter, diameter))) { Min = new SizeF64(Least, Least), ShrinkX = 1, ShrinkY = 1, Baseline = context.GetBaseline(diameter) };
    }

    public static void Arrange(Dial control, ArrangeContext context)
    {
        if (control.Content is { } content)
        {
            var size = context.Measure(content, LayoutConstraints.Unbounded).Natural;
            context.Arrange(content, GetRoom(control, GetPlace(control, context.Bounds)).Place(size), HorizontalAlignment.Center, VerticalAlignment.Center);
        }
    }

    /// <summary>Gets where the track is. Its marks are outside of it.</summary>
    public static ArcPlace GetPlace(Dial control, RectF64 bounds)
    {
        var diameter = Math.Min(bounds.Width, bounds.Height);
        var thickness = control.Kind switch
        {
            DialKind.Ring => Math.Clamp(diameter * .085, 3, 12),
            DialKind.Lights => Math.Clamp(diameter * .07, 2, 6),
            _ => Math.Clamp(diameter * .07, 2.5, 8),
        };

        // The handle of a ring is wider than its track.
        var radius = Math.Max(0, (diameter / 2) - GetMarkRoom(control, diameter) - (control.Kind == DialKind.Ring ? thickness * Handle : 0));
        return control.IsEndless
            ? new ArcPlace(bounds.Center, radius, thickness, -.5 * Math.PI, Math.Tau)
            : new ArcPlace(bounds.Center, radius, thickness, .75 * Math.PI, 1.5 * Math.PI);
    }

    /// <summary>Gets the radius of the knob.</summary>
    public static double GetKnob(in ArcPlace place) => Math.Max(0, place.InnerRadius - Math.Clamp(place.Radius * .08, 1.5, 5));

    /// <summary>Gets the place for a number or a content.</summary>
    public static GaugeRoom GetRoom(Dial control, in ArcPlace place)
        => new(place.Center, control.Kind == DialKind.Ring ? place.InnerRadius * .9 : GetKnob(place) * .74, 0, Stands: false);

    /// <summary>Gets how many lights there are.</summary>
    public static int GetLights(Dial control, in ArcPlace place)
    {
        const int Most = 48;
        var most = (int)Math.Clamp((place.Sweep * (place.Radius - (place.Thickness / 2)) / (place.Thickness * 1.9)) + (place.IsRing ? 0 : 1), 3, Most);
        if (control.Step > 0 && Math.Round(((control.Maximum / 2) - (control.Minimum / 2)) / control.Step * 2) + (place.IsRing ? 0 : 1) is >= 2 and var steps && steps <= most)
        {
            return (int)steps;
        }

        // An odd number has one in the middle.
        return place.IsRing ? most : most - 1 + (most % 2);
    }

    /// <summary>Gets where a light is, from 0 to 1.</summary>
    public static double GetLight(in ArcPlace place, int index, int count) => (double)index / (place.IsRing ? count : count - 1);

    /// <summary>Gets the first and the last light that is on. It is at least the one of the value.</summary>
    public static (int First, int Last) GetLit(Dial control, in ArcPlace place)
    {
        var count = GetLights(control, place);
        var gaps = place.IsRing ? count : count - 1;
        var (from, to) = control.IsEndless && double.IsNaN(control.FillFrom) ? (control.Fraction, control.Fraction) : GetFill(control);
        var (first, last) = ((int)Math.Round(from * gaps), (int)Math.Round(to * gaps));

        // One without an end begins again.
        return first == last ? (first % count, last % count) : (first, last);
    }

    /// <summary>Gets the rectangle around the knob.</summary>
    public static RectF64 GetBounds(in ArcPlace place, double radius) => RectF64.FromSize(place.Center.X - radius, place.Center.Y - radius, 2 * radius, 2 * radius);

    /// <summary>Gets the part of the range that is filled.</summary>
    public static (double From, double To) GetFill(Dial control)
    {
        var (value, from) = (control.Fraction, double.IsNaN(control.FillFrom) ? 0 : control.GetFraction(control.FillFrom));
        return (Math.Min(value, from), Math.Max(value, from));
    }

    /// <summary>Gets the color of a place in the range.</summary>
    public static ThemeColor GetColor(Dial control, Theme theme, double fraction)
        => control.Colors is { } colors ? LevelShape.GetColor(colors, theme, fraction, control.Minimum, control.Maximum) : control.Color;

    /// <summary>Draws the marks outside of the track: the default value, and those with the same distance.</summary>
    public static void DrawMarks(Dial control, DrawContext context, in ArcPlace place, ThemeColor color)
    {
        var length = GetMarkRoom(control, Math.Min(context.Bounds.Width, context.Bounds.Height)) - 1.5;
        var (minimum, maximum, distance) = (control.Minimum, control.Maximum, control.MarkDistance);
        var range = (maximum / 2) - (minimum / 2);
        if (distance > 0 && range > 0 && double.IsFinite(range) && distance / 2 / range * place.Sweep * place.Radius >= MinMarkDistance)
        {
            // The distance in pixels says that there are not many. The end of one without an end is its start.
            var last = Math.Floor((range / distance * 2) + 1e-6);
            for (var i = 0; i <= last; i++)
            {
                var fraction = Math.Min(1, i * (distance / 2) / range);
                if (i == 0 || !place.IsRing || fraction < .999)
                {
                    place.DrawSpoke(context, place.GetAngle(fraction), place.Radius + 1.5, place.Radius + 1.5 + (length * .6), 1, color);
                }
            }
        }

        if (control.DefaultValue is var value && value >= minimum && value <= maximum)
        {
            place.DrawSpoke(context, place.GetAngle(control.GetFraction(value)), place.Radius + 1.5, place.Radius + 1.5 + length, 1.5, color);
        }
    }

    private static double GetMarkRoom(Dial control, double diameter) => control.MarkDistance > 0 || double.IsFinite(control.DefaultValue) ? Math.Clamp(diameter * .1, 3, 7) : 1;
}

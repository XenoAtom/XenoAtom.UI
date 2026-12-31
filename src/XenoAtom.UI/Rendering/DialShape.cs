// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Rendering;

/// <summary>The places of a dial, the same in each skin.</summary>
internal static class DialShape
{
    /// <summary>So near to the center nobody can say in which direction the hand is.</summary>
    public const double Dead = 3;

    /// <summary>So far beside the mark the hand still takes it, along the circle.</summary>
    public const double Grip = 8;

    private const double Least = 16;

    // With names around it a smaller knob could not be turned well, so there are none then.
    private const double LeastWithNames = 28;

    // Between the marks and the names.
    private const double NameSpace = 3;

    // The arc of the modulation, and the space before it.
    private const double ModulationWidth = 2.5;
    private const double ModulationSpace = 2;

    private const int LivePart = 1;

    /// <summary>How far the handle of a ring goes over its track, as a part of the thickness.</summary>
    public const double Handle = .45;

    public static SizeHints Measure(Dial control, MeasureContext context)
    {
        // As high as a button and a half, so that a thumb has room, and the knob is still a control in a row.
        var diameter = Math.Round(context.Sizes.Control * 1.6) + (2 * GetModulationRoom(control));
        if (control.Content is { } content)
        {
            var size = context.Measure(content, LayoutConstraints.Unbounded).Natural;
            diameter = Math.Max(diameter, (double.Hypot(size.Width, size.Height) / .6) + 4);
        }

        // It is round, so a width alone says the height too.
        var set = Math.Max(context.MinSize.Width, context.MinSize.Height);
        var (width, height) = (context.Constraints.MaxWidth, context.Constraints.MaxHeight);
        var room = new SizeF64(Math.Min(width, context.MinSize.Width > 0 ? context.MinSize.Width : width), Math.Min(height, context.MinSize.Height > 0 ? context.MinSize.Height : height));
        if (!HasNames(control) || 2 * GetOuter(control, room, double.PositiveInfinity) < LeastWithNames)
        {
            diameter = Math.Max(Least, Math.Min(set > 0 ? set : diameter, Math.Min(width, height)));
            return new SizeHints(context.RoundUp(new SizeF64(diameter, diameter))) { Min = new SizeF64(Least, Least), ShrinkX = 1, ShrinkY = 1, Baseline = context.GetBaseline(diameter) };
        }

        // The names are around it, so a size that is set is the one with them.
        diameter = 2 * GetOuter(control, room, set > 0 ? double.PositiveInfinity : diameter / 2);
        diameter = Math.Max(Least, double.IsFinite(diameter) ? diameter : set);
        var whole = GetSize(control, diameter / 2);
        return new SizeHints(context.RoundUp(whole)) { Min = new SizeF64(Least, Least), ShrinkX = 1, ShrinkY = 1, Baseline = context.GetBaseline(whole.Height) };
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
        var diameter = GetDiameter(control, bounds);
        var thickness = control.Kind switch
        {
            DialKind.Ring => Math.Clamp(diameter * .085, 3, 12),
            DialKind.Lights => Math.Clamp(diameter * .07, 2, 6),
            _ => Math.Clamp(diameter * .07, 2.5, 8),
        };

        // The handle of a ring is wider than its track.
        var radius = Math.Max(0, (diameter / 2) - GetOutside(control, diameter) - (control.Kind == DialKind.Ring ? thickness * Handle : 0));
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
        if (control.Step > 0 && control.Range.IsLinear)
        {
            // One for each value, unless the last step is shorter. Then the lights would not be where the values are.
            var steps = ((control.Maximum / 2) - (control.Minimum / 2)) / control.Step * 2;
            var count = Math.Round(steps);
            if (Math.Abs(steps - count) < 1e-6 && count + (place.IsRing ? 0 : 1) is >= 2 and var lights && lights <= most)
            {
                return (int)lights;
            }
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
        => control.Colors is { } colors ? LevelShape.GetColor(colors, theme, fraction, control.Range) : control.Color;

    /// <summary>Draws the marks outside of the track, with their names.</summary>
    public static void DrawMarks(Dial control, DrawContext context, in ArcPlace place, ThemeColor color)
    {
        var diameter = GetDiameter(control, context.Bounds);
        var (minimum, maximum) = (control.Minimum, control.Maximum);
        var inner = place.Radius + 1.5 + GetModulationRoom(control);
        var length = GetMarkRoom(control, diameter) - 1.5;
        var hasNames = ShowsNames(control, context.Bounds);
        var marks = new MarkList(control.Marks, control.MarkDistance, control.Range, place.Sweep * place.Radius);
        var last = double.NegativeInfinity;
        var (firstName, lastName) = (default(RectF64), default(RectF64));
        for (var i = 0; i < marks.Count; i++)
        {
            var (at, name) = marks[i];
            var fraction = control.Range.GetFraction(at);
            var way = fraction * place.Sweep * place.Radius;
            if (!(at >= minimum && at <= maximum) || (i > 0 && place.IsRing && fraction > .999) || way - last < MarkList.LeastSpace)
            {
                // It is outside of the range, the end of a whole ring, which is its start, or too near to the one before it.
                continue;
            }

            last = way;
            var angle = place.GetAngle(fraction);
            place.DrawSpoke(context, angle, inner, inner + (length * .6), 1, color);
            if (hasNames && name is not null && GetNamePlace(control, context.Bounds, angle, name) is var space && !space.IntersectsWith(lastName) && !space.IntersectsWith(firstName))
            {
                // One that would lie on another name is left out. On a whole ring the last one can be beside the first one.
                (firstName, lastName) = (firstName.IsEmpty ? space : firstName, space);
                var ink = !control.IsEffectivelyEnabled ? ThemeColor.InkOff : at == control.Value ? ThemeColor.Ink : ThemeColor.InkFaint;
                context.Text(name, space, TextKind.Caption, ink, TextAlign.Center);
            }
        }

        if (control.DefaultValue is var value && value >= minimum && value <= maximum)
        {
            place.DrawSpoke(context, place.GetAngle(control.GetFraction(value)), inner, inner + length, 1.5, color);
        }
    }

    /// <summary>Draws how far something else can move the value, and a dot where it is now.</summary>
    public static void DrawModulation(Dial control, DrawContext context, PathBuilder path, in ArcPlace place, ThemeColor arc, ThemeColor dot)
    {
        if (!control.IsEffectivelyEnabled || GetModulationRoom(control) == 0)
        {
            return;
        }

        var outer = place.Radius + ModulationSpace + ModulationWidth + (control.Kind == DialKind.Ring ? place.Thickness * Handle : 0);
        if (control.Modulation is not 0 and var part && double.IsFinite(part))
        {
            // One without an end goes over it.
            var from = control.Fraction;
            var to = control.IsEndless ? from + Math.Clamp(part, -1, 1) : Math.Clamp(from + part, 0, 1);
            place.Stroke(context, path, outer, ModulationWidth, place.GetAngle(Math.Min(from, to)), Math.Abs(to - from) * place.Sweep, context.GetColor(arc));
        }

        if (double.IsFinite(control.LiveValue))
        {
            var radius = outer - (ModulationWidth / 2);
            using (context.Turning(LivePart, place.Center, radius, place.GetAngle(control.GetLiveTurn()), Motion.Eighth))
            {
                context.Fill(RectF64.FromSize(place.Center.X + radius - ModulationWidth, place.Center.Y - ModulationWidth, 2 * ModulationWidth, 2 * ModulationWidth), ModulationWidth, dot);
            }
        }
    }

    /// <summary>Gets the room outside of the track: for the modulation, and then for the marks.</summary>
    private static double GetOutside(Dial control, double diameter) => GetModulationRoom(control) + GetMarkRoom(control, diameter);

    private static double GetModulationRoom(Dial control) => double.IsNaN(control.Modulation) && double.IsNaN(control.LiveValue) ? 0 : ModulationSpace + (1.5 * ModulationWidth);

    private static double GetMarkRoom(Dial control, double diameter) => control.MarkDistance > 0 || control.Marks is not null || double.IsFinite(control.DefaultValue) ? Math.Clamp(diameter * .1, 3, 7) : 1;

    private static bool HasNames(Dial control)
    {
        if (control.Marks is { } marks)
        {
            foreach (var (_, name) in marks.All)
            {
                if (name is not null)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Gets whether there are names, and room for them.</summary>
    internal static bool ShowsNames(Dial control, RectF64 bounds) => HasNames(control) && 2 * GetOuter(control, bounds.Size, double.PositiveInfinity) >= LeastWithNames;

    /// <summary>Gets the diameter of all but the names. Without room for them it is as large as there is room, and there are no names.</summary>
    private static double GetDiameter(Dial control, RectF64 bounds)
        => ShowsNames(control, bounds) ? 2 * GetOuter(control, bounds.Size, double.PositiveInfinity) : Math.Min(bounds.Width, bounds.Height);

    /// <summary>Gets the largest radius for which all names are in a room around the center.</summary>
    private static double GetOuter(Dial control, SizeF64 room, double most)
    {
        foreach (var (value, name) in control.Marks!.All)
        {
            if (name is not null && value >= control.Minimum && value <= control.Maximum)
            {
                var (size, (sin, cos)) = (MeasureName(control, name), GetDirection(control, value));
                var space = NameSpace + GetReach(size, sin, cos);
                if (size.Width > room.Width || size.Height > room.Height)
                {
                    return 0;
                }

                most = Math.Min(most, cos > .01 ? ((room.Width - size.Width) / 2 / cos) - space : double.PositiveInfinity);
                most = Math.Min(most, sin > .01 ? ((room.Height - size.Height) / 2 / sin) - space : double.PositiveInfinity);
            }
        }

        return Math.Min(most, Math.Min(room.Width, room.Height) / 2);
    }

    /// <summary>Gets the size with all names around a radius.</summary>
    private static SizeF64 GetSize(Dial control, double outer)
    {
        var (width, height) = (2 * outer, 2 * outer);
        foreach (var (value, name) in control.Marks!.All)
        {
            if (name is not null && value >= control.Minimum && value <= control.Maximum)
            {
                var (size, (sin, cos)) = (MeasureName(control, name), GetDirection(control, value));
                var distance = outer + NameSpace + GetReach(size, sin, cos);
                (width, height) = (Math.Max(width, (2 * cos * distance) + size.Width), Math.Max(height, (2 * sin * distance) + size.Height));
            }
        }

        return new SizeF64(width, height);
    }

    /// <summary>Gets how far to the side and how far up or down a value is from the center.</summary>
    private static (double Sin, double Cos) GetDirection(Dial control, double value)
    {
        var (sin, cos) = Math.SinCos(control.IsEndless ? (control.GetFraction(value) - .25) * Math.Tau : (.75 + (1.5 * control.GetFraction(value))) * Math.PI);
        return (Math.Abs(sin), Math.Abs(cos));
    }

    /// <summary>Gets the size of a name. It is not on whole pixels, because the size of the dial has it twice and more, and would differ by several pixels with each scale of a screen.</summary>
    private static SizeF64 MeasureName(Dial control, string name)
    {
        var style = control.Scope!.Sizes.GetText(TextKind.Caption);
        return new SizeF64(control.SystemWindow!.Application!.Texts.Measure(new TextParts(name, style)) + 1, style.LineHeight);
    }

    /// <summary>Gets how far a name reaches from its middle towards the center.</summary>
    private static double GetReach(SizeF64 size, double sin, double cos) => ((size.Width * Math.Abs(cos)) + (size.Height * Math.Abs(sin))) / 2;

    /// <summary>Gets where the name of a mark is written.</summary>
    internal static RectF64 GetNamePlace(Dial control, RectF64 bounds, double angle, string name)
    {
        var (size, (sin, cos)) = (MeasureName(control, name), Math.SinCos(angle));
        var distance = (GetDiameter(control, bounds) / 2) + NameSpace + GetReach(size, sin, cos);
        return RectF64.FromSize(bounds.Center.X + (cos * distance) - (size.Width / 2), bounds.Center.Y + (sin * distance) - (size.Height / 2), size.Width, size.Height);
    }
}

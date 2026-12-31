// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Rendering;

/// <summary>The texts of a gauge and of a dial, the same in each skin. A number never gets a second line: it is smaller, and where nobody could read it there is none.</summary>
internal static class GaugeText
{
    // Smaller letters cannot be read, so they are not there.
    private const double LeastNumber = 9;
    private const double LeastUnit = 9;

    // Of the size of a font: the height of a digit, the space between two lines, and the size of the lines around the number.
    private const double Digit = .7;
    private const double Space = .34;
    private const double SmallPart = .4;

    /// <summary>Writes the number and its unit into the middle, as large as there is room. The size does not change with the value.</summary>
    public static void DrawNumber(Gauge control, DrawContext context, in ArcPlace place)
    {
        var room = GaugeShape.GetRoom(control, place);
        var (value, minimum, maximum) = (control.Value, control.Minimum, control.Maximum);
        var (format, unit) = (control.Format, control.Unit);
        if (string.IsNullOrEmpty(unit))
        {
            // Without a unit it is a part of the range, as a screen reader says it.
            (value, minimum, maximum, format, unit) = (double.IsFinite(value) ? 100 * control.Fraction : double.NaN, 0, 100, "0", "%");
        }

        var name = control.ShowsName && control.Arc is not GaugeArc.FromTop ? control.Name : null;
        if (control.Arc == GaugeArc.ThreeQuarters && !string.IsNullOrEmpty(name))
        {
            DrawBelow(control, context, place, name);
            name = null;
        }

        if (control.Kind == GaugeKind.Needle && control.Arc is (GaugeArc.Half or GaugeArc.Flat))
        {
            // A number could not be read behind the needle. The unit is on the face, as on an instrument.
            DrawFace(control, context, place, room, string.IsNullOrEmpty(name) ? unit : name);
            return;
        }

        // Around the numbers of the scale there is less room.
        room = room with { Radius = room.Radius - (control.Kind != GaugeKind.Needle && HasLabels(control, context, place) ? GetLabelRoom(context) : 0) };
        using var text = Write(value, format);

        // A value with the most decimals can be longer than both ends of the range.
        var part = (maximum / 81) - (minimum / 81);
        var length = Math.Max(Math.Max(Count(minimum, format), Count(maximum, format)), Math.Max(Count(minimum + part, format), Count(maximum - part, format)));
        length = Math.Max(2, Math.Max(length, text.Characters.Length));
        var ink = !control.IsEffectivelyEnabled ? ThemeColor.InkOff : double.IsFinite(value) ? ThemeColor.Ink : ThemeColor.InkFaint;
        DrawLines(context, room, text.Characters, length, name, unit, ink, control.IsEffectivelyEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff);

        static int Count(double value, string? format)
        {
            using var text = Write(value, format);
            return text.Characters.Length;
        }
    }

    /// <summary>Writes the value of a dial into a round place.</summary>
    public static void DrawValue(Dial control, DrawContext context, GaugeRoom room, ThemeColor color)
    {
        var length = Math.Max(2, Math.Max(Count(control, control.Minimum), Count(control, control.Maximum)));
        if (control.Format is { } format)
        {
            var words = format(control.Value);
            DrawLines(context, room, words, Math.Max(length, words.Length), name: null, unit: null, color, color);
            return;
        }

        using var text = Write(control.Value, "#,0.##");
        DrawLines(context, room, text.Characters, Math.Max(length, text.Characters.Length), name: null, unit: null, color, color);

        static int Count(Dial control, double value)
        {
            if (control.Format is { } format)
            {
                return format(value).Length;
            }

            using var text = Write(value, "#,0.##");
            return text.Characters.Length;
        }
    }

    /// <summary>Writes the name of a ring beside its start, in the open corner.</summary>
    public static void DrawName(Gauge control, DrawContext context, in ArcPlace place)
    {
        var small = context.Sizes.GetText(TextKind.Caption);
        var size = Math.Min(small.Size, place.Thickness + 3);
        if (!control.ShowsName || control.Arc != GaugeArc.FromTop || control.Name is not { Length: > 0 } name || size < LeastUnit)
        {
            return;
        }

        var style = small with { Size = size, LineHeight = Math.Ceiling(size * 1.3) };
        var baseline = place.Center.Y - place.Radius + (place.Thickness / 2) + (size * Digit / 2);
        var top = baseline - context.GetBaseline(style);
        var gap = (control.Kind == GaugeKind.Band ? place.Thickness / 2 : 0) + 6;
        context.Text(name, new RectF64(place.Center.X - place.Radius, top, place.Center.X - gap, top + style.LineHeight), style, control.IsEffectivelyEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff, control.IsRightToLeft ? TextAlign.Start : TextAlign.End);
    }

    /// <summary>Draws the marks of the scale inside of the arc, with their numbers where there is room.</summary>
    public static void DrawScale(Gauge control, DrawContext context, in ArcPlace place, ThemeColor color)
    {
        if (!TryGetMarks(control, place, out var count))
        {
            return;
        }

        var hasLabels = HasLabels(control, context, place);
        var ink = control.IsEffectivelyEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff;
        var small = context.Sizes.GetText(TextKind.Caption);
        for (var i = 0; i <= count; i++)
        {
            var value = control.Minimum + (i * control.MarkDistance);
            var fraction = control.GetFraction(value);
            if (place.IsRing && i > 0 && fraction > .999)
            {
                // The end of a ring is its start.
                break;
            }

            var angle = place.GetAngle(fraction);
            place.DrawSpoke(context, angle, place.InnerRadius - GaugeShape.MarkRoom + 1, place.InnerRadius - 2, 1, color);
            if (hasLabels)
            {
                using var text = Write(value, "#,0.##");
                var center = place.GetPoint(angle, place.InnerRadius - GaugeShape.MarkRoom - (GetLabelRoom(context) / 2));
                DrawLine(context, text.Characters, center.X, center.Y + (small.Size * Digit / 2), GetLabelRoom(context) * 2, small, ink);
            }
        }
    }

    /// <summary>Writes up to three lines into a round place: a name, the number and its unit.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="room">The place.</param>
    /// <param name="number">The number.</param>
    /// <param name="length">How many letters it has at most.</param>
    /// <param name="name">The line above it, or <see langword="null"/>.</param>
    /// <param name="unit">The line below it, or <see langword="null"/>.</param>
    /// <param name="ink">The color of the number.</param>
    /// <param name="soft">The color of the other lines.</param>
    private static void DrawLines(DrawContext context, GaugeRoom room, ReadOnlySpan<char> number, int length, string? name, string? unit, ThemeColor ink, ThemeColor soft)
    {
        // The font of a readout has one width for all letters.
        var style = context.Sizes.GetText(TextKind.Readout);
        var width = length * context.MeasureText("0", TextKind.Readout).Width / style.Size;
        var size = GetSize(room, width, GetHeight(name, unit));
        while (size * SmallPart < LeastUnit && (name ?? unit) is not null)
        {
            // Without a small line the number has more room.
            (name, unit) = (null, name is null ? null : unit);
            size = GetSize(room, width, GetHeight(name, unit));
        }

        if (!(size >= LeastNumber))
        {
            return;
        }

        var small = context.Sizes.GetText(TextKind.Caption) with { Size = size * SmallPart, LineHeight = Math.Ceiling(size * SmallPart * 1.3) };
        var height = size * GetHeight(name, unit);
        var baseline = room.Stands ? room.Center.Y - room.Floor - height : room.Center.Y - (height / 2);
        if (!string.IsNullOrEmpty(name))
        {
            baseline += small.Size * Digit;
            DrawLine(context, name, room.Center.X, baseline, room.Radius, small, soft);
            baseline += size * Space;
        }

        baseline += size * Digit;
        DrawLine(context, number, room.Center.X, baseline, room.Radius, style with { Size = size, LineHeight = Math.Ceiling(size * 1.2), LetterSpacing = -.01 * size }, ink);
        if (!string.IsNullOrEmpty(unit))
        {
            DrawLine(context, unit, room.Center.X, baseline + (size * (Space + (SmallPart * Digit))), room.Radius, small, soft);
        }

        static double GetHeight(string? name, string? unit)
            => Digit + (string.IsNullOrEmpty(name) ? 0 : Space + (SmallPart * Digit)) + (string.IsNullOrEmpty(unit) ? 0 : Space + (SmallPart * Digit));

        static double GetSize(GaugeRoom room, double width, double height) => Math.Floor(Math.Min(.94 * room.GetScale(width, height), (room.Stands ? .6 : .8) * room.Radius));
    }

    /// <summary>Writes the name below an arc that is open there.</summary>
    private static void DrawBelow(Gauge control, DrawContext context, in ArcPlace place, string name)
    {
        var small = context.Sizes.GetText(TextKind.Caption);
        var size = Math.Clamp(place.Radius * .16, LeastUnit, small.Size * 1.5);
        if (GaugeShape.HasDetails(place) && place.Radius > 3 * size)
        {
            // The ends of the arc are as far down.
            var baseline = place.Center.Y + (place.Radius * Math.Sqrt(.5));
            var room = (place.InnerRadius * Math.Sqrt(.5)) - (control.MarkDistance > 0 ? GaugeShape.MarkRoom : 0) - 2;
            DrawLine(context, name, place.Center.X, baseline, room, small with { Size = size, LineHeight = Math.Ceiling(size * 1.3) }, control.IsEffectivelyEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff);
        }
    }

    /// <summary>Writes a word on the face of an instrument.</summary>
    private static void DrawFace(Gauge control, DrawContext context, in ArcPlace place, in GaugeRoom room, string? text)
    {
        var small = context.Sizes.GetText(TextKind.Label);
        var size = Math.Clamp(place.Radius * .13, LeastUnit, small.Size * 1.6);
        if (!string.IsNullOrEmpty(text) && room.Radius > 1.1 * size)
        {
            DrawLine(context, text, room.Center.X, room.Center.Y + (size * Digit / 2), 2.4 * room.Radius, small with { Size = size, LineHeight = Math.Ceiling(size * 1.3) }, control.IsEffectivelyEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff);
        }
    }

    private static UIText Write(double value, string? format)
    {
        var text = new UIText(0, 1);
        if (double.IsFinite(value))
        {
            text.AppendFormatted(value, format);
        }
        else
        {
            text.AppendLiteral("–");
        }

        return text;
    }

    /// <summary>Writes a line around a place.</summary>
    private static void DrawLine(DrawContext context, ReadOnlySpan<char> text, double center, double baseline, double room, in ThemeText style, ThemeColor color)
    {
        var top = baseline - context.GetBaseline(style);
        context.Text(text, new RectF64(center - room, top, center + room, top + style.LineHeight), style, color, TextAlign.Center);
    }

    private static bool TryGetMarks(Gauge control, in ArcPlace place, out int count)
    {
        var (range, distance) = (control.Maximum - control.Minimum, control.MarkDistance);
        count = 0;
        if (!(distance > 0) || !(range > 0) || !double.IsFinite(range) || distance / range * place.Sweep * place.InnerRadius < 3)
        {
            return false;
        }

        count = (int)Math.Floor((range / distance) + 1e-6);
        return true;
    }

    private static bool HasLabels(Gauge control, DrawContext context, in ArcPlace place)
    {
        if (!TryGetMarks(control, place, out _))
        {
            return false;
        }

        // A label is about as wide as four digits, and the number in the middle comes first.
        var room = GetLabelRoom(context);
        var radius = place.InnerRadius - GaugeShape.MarkRoom - room;
        return radius > 1.6 * room && control.MarkDistance / (control.Maximum - control.Minimum) * place.Sweep * radius > room;
    }

    private static double GetLabelRoom(DrawContext context) => 2.2 * context.Sizes.GetText(TextKind.Caption).Size;
}

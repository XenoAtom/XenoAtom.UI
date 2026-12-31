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
            (value, minimum, maximum, format, unit) = (double.IsFinite(value) ? 100 * RangeMath.GetFraction(value, minimum, maximum) : double.NaN, 0, 100, "0", "%");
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
        if (control.GetWords(control.Value) is { } words)
        {
            DrawLines(context, room, words, Math.Max(length, words.Length), name: null, unit: null, color, color);
            return;
        }

        using var text = Write(control.Value, "#,0.##");
        DrawLines(context, room, text.Characters, Math.Max(length, text.Characters.Length), name: null, unit: null, color, color);

        static int Count(Dial control, double value)
        {
            if (control.GetWords(value) is { } words)
            {
                return words.Length;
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

    /// <summary>Draws the marks of the scale inside of the arc, with their names or numbers where there is room: outside of the arc of a needle, and inside of another one.</summary>
    public static void DrawScale(Gauge control, DrawContext context, in ArcPlace place, ThemeColor color)
    {
        var marks = GetMarks(control, place);
        var ink = control.IsEffectivelyEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff;
        var small = context.Sizes.GetText(TextKind.Caption);
        var room = place.LabelRoom;
        var radius = GetLabelRadius(control, place, room);

        // From the end on, because there are the values that matter on a scale whose marks come nearer to each other.
        var (last, lastLabel) = (double.PositiveInfinity, double.PositiveInfinity);
        for (var i = marks.Count - 1; i >= 0; i--)
        {
            var (value, name) = marks[i];
            var fraction = control.GetFraction(value);
            var way = fraction * place.Sweep;
            if (!(value >= control.Minimum && value <= control.Maximum) || (place.IsRing && i > 0 && fraction > .999) || (last - way) * place.InnerRadius < MarkList.LeastSpace)
            {
                // It is outside of the range, the end of a ring, which is its start, or too near to the next one.
                continue;
            }

            last = way;
            var angle = place.GetAngle(fraction);
            place.DrawSpoke(context, angle, place.InnerRadius - GaugeShape.MarkRoom + 1, place.InnerRadius - 2, 1, color);
            if (room > 0 && (lastLabel - way) * radius >= room * .9)
            {
                lastLabel = way;
                using var text = Write(value, "#,0.##");
                var center = place.GetPoint(angle, radius);
                DrawLine(context, name ?? text.Characters, center.X, center.Y + (small.Size * Digit / 2), room * 2, small, ink);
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
        var (size, part) = Fit(room, width, name, unit);
        while (size < LeastNumber * 1.4 && (name ?? unit) is not null)
        {
            // Without a small line the number has more room.
            (name, unit) = (null, name is null ? null : unit);
            (size, part) = Fit(room, width, name, unit);
        }

        if (!(size >= LeastNumber))
        {
            return;
        }

        var small = context.Sizes.GetText(TextKind.Caption) with { Size = size * part, LineHeight = Math.Ceiling(size * part * 1.3) };
        var height = size * GetHeight(name, unit, part);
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
            DrawLine(context, unit, room.Center.X, baseline + (size * (Space + (part * Digit))), room.Radius, small, soft);
        }

        // The small lines are a part of the number, but never too small to read. Then the number gives them a little of its room.
        static (double Size, double Part) Fit(GaugeRoom room, double width, string? name, string? unit)
        {
            var size = GetSize(room, width, GetHeight(name, unit, SmallPart));
            if ((name ?? unit) is null || size * SmallPart >= LeastUnit || size < LeastUnit)
            {
                return (size, SmallPart);
            }

            size = GetSize(room, width, GetHeight(name, unit, LeastUnit / size));
            return (size, LeastUnit / Math.Max(1, size));
        }

        static double GetHeight(string? name, string? unit, double part)
            => Digit + (string.IsNullOrEmpty(name) ? 0 : Space + (part * Digit)) + (string.IsNullOrEmpty(unit) ? 0 : Space + (part * Digit));

        static double GetSize(GaugeRoom room, double width, double height) => Math.Floor(Math.Min(.94 * room.GetScale(width, height), (room.Stands ? .6 : .8) * room.Radius));
    }

    /// <summary>Writes the name below an arc that is open there.</summary>
    private static void DrawBelow(Gauge control, DrawContext context, in ArcPlace place, string name)
    {
        var small = context.Sizes.GetText(TextKind.Caption);
        var size = GetSmallSize(place.Radius * .16, small.Size * 1.5);
        if (GaugeShape.HasDetails(place) && place.Radius > 3 * size)
        {
            // The ends of the arc are as far down.
            var baseline = place.Center.Y + (place.Radius * Math.Sqrt(.5));
            var room = (place.InnerRadius * Math.Sqrt(.5)) - (control.HasScale ? GaugeShape.MarkRoom : 0) - 2;
            DrawLine(context, name, place.Center.X, baseline, room, small with { Size = size, LineHeight = Math.Ceiling(size * 1.3) }, control.IsEffectivelyEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff);
        }
    }

    /// <summary>Writes a word on the face of an instrument.</summary>
    private static void DrawFace(Gauge control, DrawContext context, in ArcPlace place, in GaugeRoom room, string? text)
    {
        var small = context.Sizes.GetText(TextKind.Label);
        var size = GetSmallSize(place.Radius * .13, small.Size * 1.6);
        if (!string.IsNullOrEmpty(text) && room.Radius > size)
        {
            DrawLine(context, text, room.Center.X, room.Center.Y + (size * Digit / 2), 2.4 * room.Radius, small with { Size = size, LineHeight = Math.Ceiling(size * 1.3) }, control.IsEffectivelyEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff);
        }
    }

    /// <summary>Gets the size of a word beside the number. It can be read also when the texts of the app are very small.</summary>
    private static double GetSmallSize(double size, double most) => Math.Max(LeastUnit, Math.Min(size, most));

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

    private static MarkList GetMarks(Gauge control, in ArcPlace place) => new(control.Marks, control.MarkDistance, control.Range, place.Sweep * place.InnerRadius);

    /// <summary>Gets whether there is room for the numbers of the scale.</summary>
    public static bool HasLabels(Gauge control, in ArcPlace place)
    {
        var count = GetMarks(control, place).Count;
        if (count == 0)
        {
            return false;
        }

        // A label is about as wide as four digits, and the number in the middle comes first. Equal steps have all of their labels or none.
        var room = GetLabelRoom(control.Scope!.Sizes);
        var radius = GetLabelRadius(control, place, room) - (room / 2);
        return radius > 1.6 * room && (control.Marks is not null || !control.Range.IsLinear || place.Sweep * radius / Math.Max(1, count - 1) > room);
    }

    public static double GetLabelRoom(ThemeSizes sizes) => 2 * sizes.GetText(TextKind.Caption).Size;

    /// <summary>Gets how far the middle of a number is from the center.</summary>
    private static double GetLabelRadius(Gauge control, in ArcPlace place, double room)
        => control.Kind == GaugeKind.Needle ? place.Radius + 3 + (room / 2) : place.InnerRadius - GaugeShape.MarkRoom - (room / 2);
}

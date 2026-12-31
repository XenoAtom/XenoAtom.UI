// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>
/// Draws the <see cref="Meter.Parts"/> of a meter one after the other, with their names below. A vertical one, and one that is too low for them, has no names. With a <see cref="LevelControl.Value"/>
/// the light ends there: what is more than the sum of the parts belongs to none of them and is grey, and what is less cuts them.
/// </summary>
public class PartMeterLook : MeterLook
{
    private const double Space = 6;
    private const double Dot = 8;
    private const double Beside = 5;
    private const double Between = 14;

    /// <summary>Initializes a new instance of the <see cref="PartMeterLook"/> class.</summary>
    public PartMeterLook() => (Breadth, Radius) = (12, 4);

    /// <summary>Gets whether the names of the parts are below the bar, in the same order. By default <see langword="true"/>. Without them, write beside it which one is which.</summary>
    public bool ShowsNames { get; init; } = true;

    /// <inheritdoc/>
    public override SizeHints Measure(Meter control, MeasureContext context)
    {
        var size = base.Measure(control, context);
        return !WantsNames(control) ? size
            : MeterShape.Measure(control, context, Breadth + (2 * Over) + Space + context.MeasureText("Ag", TextKind.Caption).Height);
    }

    /// <inheritdoc/>
    public override void Render(Meter control, DrawContext context)
    {
        base.Render(control, context);
        if (HasNames(control))
        {
            DrawNames(control, context, GetTrack(control, context.Bounds).Bottom + Over + Space);
        }
    }

    /// <inheritdoc/>
    protected override RectF64 GetTrack(Meter control, RectF64 bounds)
    {
        ArgumentNullException.ThrowIfNull(control);
        return HasNames(control) ? RectF64.FromSize(bounds.Left, bounds.Top + Over, bounds.Width, Math.Min(Breadth, Math.Max(0, bounds.Height - (2 * Over)))) : base.GetTrack(control, bounds);
    }

    private protected override void DrawValue(Meter control, DrawContext context, RectF64 track)
    {
        if (control.Parts is not { Count: > 0 } parts)
        {
            base.DrawValue(control, context, track);
            return;
        }

        var sum = control.Minimum;
        var length = MeterShape.GetLength(control, track);
        var level = control.Fraction * length;
        var last = 0.0;
        using (context.ClippingRound(track, GetWindowRadius(track)))
        {
            for (var i = 0; i < parts.Count; i++)
            {
                if (!parts[i].IsShown)
                {
                    continue;
                }

                // The space belongs to the end of each part, so that the first one begins at the edge. One at the end of the bar needs none. A small part is still seen.
                var start = control.GetFraction(sum) * length;
                sum += parts[i].Value;
                var end = Math.Min(level, control.GetFraction(sum) * length);
                if (start >= level)
                {
                    break;
                }

                last = end;
                context.Fill(MeterShape.GetPart(control, track, start, Math.Max(start + 1, end < length - .5 ? end - Gap : length)), GetPartColor(control, i));
            }

            if (level > last + 1)
            {
                context.Fill(MeterShape.GetPart(control, track, last, level), control.IsEffectivelyEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff);
            }
        }
    }

    private bool WantsNames(Meter control) => ShowsNames && !control.IsVertical && control.Parts is { Count: > 0 };

    private bool HasNames(Meter control)
        => WantsNames(control) && control.Size.Height + .5 >= Breadth + (2 * Over) + Space + control.Scope!.Sizes.GetText(TextKind.Caption).LineHeight;

    private static ThemeColor GetPartColor(Meter control, int index)
        => !control.IsEffectivelyEnabled ? ThemeColor.InkOff
            : !control.Parts![index].Color.IsInherited ? control.Parts[index].Color
            : (index % 6) switch
            {
                0 => ThemeColor.Chart1,
                1 => ThemeColor.Chart2,
                2 => ThemeColor.Chart3,
                3 => ThemeColor.Chart4,
                4 => ThemeColor.Chart5,
                _ => ThemeColor.Chart6,
            };

    private static void DrawNames(Meter control, DrawContext context, double top)
    {
        var parts = control.Parts!;
        Span<char> text = stackalloc char[64];

        // With the numbers when all fit, otherwise the names alone, and of these as many as there is room for.
        var width = -Between;
        for (var i = 0; i < parts.Count; i++)
        {
            width += parts[i].IsShown ? Dot + Beside + context.MeasureText(parts[i].Name, TextKind.Caption).Width + GetNumberWidth(context, Write(control, parts[i].Value, text)) + Between : 0;
        }

        var hasNumbers = Visual.FitsInto(width, context.Bounds.Width);
        var (left, isRightToLeft) = (0d, control.IsRightToLeft);
        for (var i = 0; i < parts.Count; i++)
        {
            if (!parts[i].IsShown)
            {
                continue;
            }

            var name = context.MeasureText(parts[i].Name, TextKind.Caption);
            var number = hasNumbers ? Write(control, parts[i].Value, text) : default;
            var end = left + Dot + Beside + name.Width + GetNumberWidth(context, number);
            if (end > context.Bounds.Width + 1)
            {
                return;
            }

            context.Fill(Place(left, Dot, (name.Height - Dot) / 2, Dot), 2, GetPartColor(control, i));
            context.Text(parts[i].Name, Place(left + Dot + Beside, name.Width + 1, 0, name.Height), TextKind.Caption, control.IsEffectivelyEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff);
            if (!number.IsEmpty)
            {
                var size = context.MeasureText(number, TextKind.Caption);
                context.Text(number, Place(end - size.Width, size.Width + 1, 0, size.Height), TextKind.Caption, control.IsEffectivelyEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff);
            }

            left = end + Between;
        }

        RectF64 Place(double start, double length, double down, double height)
            => RectF64.FromSize(isRightToLeft ? control.Size.Width - start - length : start, top + down, length, height);
    }

    private static double GetNumberWidth(DrawContext context, ReadOnlySpan<char> number) => number.IsEmpty ? 0 : Beside + context.MeasureText(number, TextKind.Caption).Width;

    // Without a unit the number alone says nothing.
    private static ReadOnlySpan<char> Write(Meter control, double value, Span<char> text)
    {
        if (string.IsNullOrEmpty(control.Unit) || !value.TryFormat(text, out var length, control.Format, CultureInfo.CurrentCulture) || length + 1 + control.Unit.Length > text.Length)
        {
            return default;
        }

        text[length++] = ' ';
        control.Unit.CopyTo(text[length..]);
        return text[..(length + control.Unit.Length)];
    }
}

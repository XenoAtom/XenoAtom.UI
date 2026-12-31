// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a meter as a battery. All of its light changes the color when little is left, and a bolt is on it while the <see cref="LevelControl.Trend"/> is <see cref="ValueTrend.Rising"/>.</summary>
/// <remarks>
/// It keeps its proportions, and stands at the start of a longer place. It is red up to <see cref="Low"/>. Limits and <see cref="LevelControl.Colors"/> of the meter take the place of this.
/// <see cref="LevelControl.CautionFrom"/> and <see cref="LevelControl.FaultFrom"/> are for a value that is bad when it is large, so for more colors of a battery use zones:
/// <code>
/// var meter = new Meter
/// {
///     Look = MeterLooks.Battery,
///     Colors = ColorScale.Zones((0, ThemeColor.Fault), (.2, ThemeColor.Caution), (.4, ThemeColor.Ok)),
/// };
/// </code>
/// </remarks>
public class BatteryMeterLook : MeterLook
{
    private const double Ratio = 2.1;

    /// <summary>Initializes a new instance of the <see cref="BatteryMeterLook"/> class.</summary>
    public BatteryMeterLook() => (Breadth, Radius, Color) = (16, 4, ThemeColor.Ok);

    /// <summary>Gets up to which part of the range little is left, from 0 to 1. By default .2.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not from 0 to 1.</exception>
    public double Low
    {
        get;
        init => field = value is >= 0 and <= 1 ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The part is from 0 to 1.");
    } = .2;

    /// <inheritdoc/>
    public override SizeHints Measure(Meter control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var breadth = control.IsVertical ? control.Width : control.Height;
        var length = Ratio * (double.IsNaN(breadth) ? Breadth : breadth);
        var size = context.RoundUp(control.IsVertical ? new SizeF64(Breadth, length) : new SizeF64(length, Breadth));
        return new SizeHints(size) { Min = size };
    }

    /// <inheritdoc/>
    protected override RectF64 GetTrack(Meter control, RectF64 bounds)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (side, room) = control.IsVertical ? (bounds.Width, bounds.Height) : (bounds.Height, bounds.Width);
        var isSet = !double.IsNaN(control.IsVertical ? control.Width : control.Height);
        var breadth = Math.Min(isSet ? side : Math.Min(Breadth, side), room / Ratio);
        var length = Ratio * breadth;
        return control.IsVertical
            ? RectF64.FromSize(bounds.Center.X - (breadth / 2), bounds.Bottom - length, breadth, length)
            : RectF64.FromSize(control.IsRightToLeft ? bounds.Right - length : bounds.Left, bounds.Center.Y - (breadth / 2), length, breadth);
    }

    private protected override void DrawBar(Meter control, DrawContext context, RectF64 track)
    {
        var (length, breadth) = (MeterShape.GetLength(control, track), Math.Min(track.Width, track.Height));
        var (ink, line, cap) = (control.IsEffectivelyEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff, Math.Max(1, breadth / 12), breadth / 8);
        var body = MeterShape.GetPart(control, track, 0, length - cap - line);
        var radius = GetRadius(body) * breadth / Breadth;
        context.Outline(body, radius, line, ink);
        context.Fill(MeterShape.GetPart(control, track, length - cap, length, -breadth * .3), cap / 2, ink);
        var isKnown = double.IsFinite(control.ShownValue);
        var inner = body.Deflate(2 * line);
        if (isKnown)
        {
            // All of the light has one color, the one of the value. So with another color it is at its new place at once: on its way it would be red while it is still full. A blend changes only a little.
            var color = GetLevelColor(control, context);
            var last = Keep(control, static () => new LastColor());
            var isAtOnce = last.Color != color && control.Colors is not { IsBlend: true };
            last.Color = color;
            using (MeterShape.Light(control, context, inner, isLow: false, Math.Max(0, radius - (2 * line)), isFromMinimum: true, isAtOnce))
            {
                context.Fill(inner, color);
            }
        }

        if (!isKnown || control.Trend == ValueTrend.Rising)
        {
            var side = breadth * (isKnown ? .8 : .5);
            var square = RectF64.FromSize(body.Center.X - (side / 2), body.Center.Y - (side / 2), side, side);
            if (!isKnown)
            {
                ProgressShape.DrawSign(isFailed: true, context, square, ink);
                return;
            }

            // The light ends anywhere behind it, so it has an edge of its own.
            context.Icon(Icons.Bolt, square.Inflate(side * .22), ThemeColor.Plate);
            context.Icon(Icons.Bolt, square, control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
        }
    }

    private ThemeColor GetLevelColor(Meter control, DrawContext context)
        => control.IsEffectivelyEnabled && control.Colors is null && !LevelShape.HasLimits(control) && control.Fraction <= Low ? ThemeColor.Fault
            : GetColor(control, context, control.Fraction);

    private sealed class LastColor
    {
        public ThemeColor? Color { get; set; }
    }
}

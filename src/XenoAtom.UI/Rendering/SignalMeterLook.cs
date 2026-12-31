// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a meter as bars that rise, as for the strength of a radio signal. Without a value there is a cross.</summary>
/// <remarks>It keeps its proportions, and stands at the start of a longer place. It is the same when the meter is vertical.</remarks>
public class SignalMeterLook : MeterLook
{
    /// <summary>Initializes a new instance of the <see cref="SignalMeterLook"/> class.</summary>
    public SignalMeterLook() => (Breadth, Radius, Color) = (16, 1.5, ThemeColor.Ink);

    /// <summary>Gets how many bars there are. By default 4.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not from 2 to 10.</exception>
    public int Bars
    {
        get;
        init => field = value is >= 2 and <= 10 ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "There are 2 to 10 bars.");
    } = 4;

    // The width of all bars for a height of 1. The space is half as wide as a bar.
    private double Ratio => (Bars + ((Bars - 1) * .5)) * .22;

    /// <inheritdoc/>
    public override SizeHints Measure(Meter control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var height = double.IsNaN(control.Height) ? Breadth : control.Height;
        var size = context.RoundUp(new SizeF64(Ratio * height, height));
        return new SizeHints(size) { Min = size };
    }

    /// <inheritdoc/>
    protected override RectF64 GetTrack(Meter control, RectF64 bounds)
    {
        ArgumentNullException.ThrowIfNull(control);
        var height = Math.Min(double.IsNaN(control.Height) ? Math.Min(Breadth, bounds.Height) : bounds.Height, bounds.Width / Ratio);
        var width = Ratio * height;
        return RectF64.FromSize(control.IsRightToLeft ? bounds.Right - width : bounds.Left, bounds.Center.Y - (height / 2), width, height);
    }

    private protected override void DrawBar(Meter control, DrawContext context, RectF64 track)
    {
        var isKnown = double.IsFinite(control.ShownValue);
        var lit = isKnown ? (int)Math.Ceiling(control.Fraction * Bars) : 0;
        var bar = track.Width / (Bars + ((Bars - 1) * .5));
        for (var i = 0; i < Bars; i++)
        {
            var height = track.Height * (.3 + (.7 * i / (Bars - 1)));
            var start = i * 1.5 * bar;
            var place = new RectF64(track.Left + (control.IsRightToLeft ? track.Width - start - bar : start), track.Bottom - height, track.Left + (control.IsRightToLeft ? track.Width - start : start + bar), track.Bottom);
            context.Fill(place, Math.Min(GetRadius(place), bar / 2), i < lit ? GetColor(control, context, control.Fraction) : RestColor);
        }

        if (!isKnown)
        {
            var side = track.Height * .5;
            ProgressShape.DrawSign(isFailed: true, context, RectF64.FromSize(control.IsRightToLeft ? track.Right - side : track.Left, track.Top, side, side), control.IsEffectivelyEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff);
        }
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws progress as a bar with stripes that travel while it is at work. They stand still when it waits.</summary>
public class StripedProgressLook : ProgressBarLook
{
    /// <summary>Initializes a new instance of the <see cref="StripedProgressLook"/> class.</summary>
    public StripedProgressLook() => Height = 12;

    /// <summary>Gets the distance from one stripe to the next. A stripe is half as wide. By default 16.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 4, or not finite.</exception>
    public double Pitch
    {
        get;
        init => field = value >= 4 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The distance is at least 4.");
    } = 16;

    // As strong on a light color as on a dark one.
    private static Color GetStripe(DrawContext context, ThemeColor color)
    {
        var ink = context.GetColor(GetInkOn(context, color));
        return ink.WithAlpha((float)LoopPainter.GetAlpha(.16, LoopPainter.GetContrast(ink, context.GetColor(color))));
    }

    /// <inheritdoc/>
    protected override void DrawFill(ProgressBar control, DrawContext context, RectF64 track, ThemeColor color)
    {
        context.Fill(track, color);
        if (control.Done == 1)
        {
            return;
        }

        using (Travel(control, context, Pitch, TimeSpan.FromMilliseconds(Pitch * 50)))
        {
            var stripe = GetStripe(context, color);
            for (var left = -2 * Pitch; left < track.Width + Pitch; left += Pitch)
            {
                LeaningMarks.Fill(context, RectF64.FromSize(left, track.Top, Pitch / 2, track.Height), control.IsRightToLeft, stripe, slope: .7);
            }
        }
    }
}

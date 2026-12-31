// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws progress as a bar that is high enough for its number, which can be read on what is done and on what is left.</summary>
public class PercentProgressLook : ProgressBarLook
{
    /// <summary>Initializes a new instance of the <see cref="PercentProgressLook"/> class.</summary>
    public PercentProgressLook() => (Height, Radius) = (22, 6);

    /// <inheritdoc/>
    protected override void DrawRest(ProgressBar control, DrawContext context, RectF64 track)
    {
        base.DrawRest(control, context, track);
        DrawNumber(control, context, track, control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
    }

    /// <inheritdoc/>
    protected override void DrawSecond(ProgressBar control, DrawContext context, RectF64 track, ThemeColor color)
    {
        base.DrawSecond(control, context, track, color);
        DrawNumber(control, context, track, control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
    }

    /// <inheritdoc/>
    protected override void DrawFill(ProgressBar control, DrawContext context, RectF64 track, ThemeColor color)
    {
        base.DrawFill(control, context, track, color);
        DrawNumber(control, context, track, GetInkOn(context, color));
    }

    // The sign stands beside the number.
    private protected override bool HasSign => false;

    private static void DrawNumber(ProgressBar control, DrawContext context, RectF64 track, ThemeColor ink)
    {
        const double Space = 6;
        Span<char> text = stackalloc char[16];
        var length = 0;
        if (control.Done is { } done)
        {
            ProgressShape.TryWrite(done, text, out length);
        }

        var size = context.MeasureText(text[..length], TextKind.Label);
        if (size.Height > track.Height + 4)
        {
            return;
        }

        // A picture of its own, so that the bar below it stays when the number changes.
        context.BeginPicture();
        var hasSign = control.IsPaused || control.IsFailed;
        var side = hasSign ? Math.Min(10, track.Height - 6) : 0;
        var width = side + size.Width + (hasSign && length > 0 ? Space : 0);
        var left = track.Center.X - (width / 2);
        if (hasSign && side > 0)
        {
            var place = RectF64.FromSize(control.IsRightToLeft ? left + width - side : left, track.Center.Y - (side / 2), side, side);
            ProgressShape.DrawSign(control.IsFailed, context, place, ink);
        }

        context.Text(text[..length], RectF64.FromSize(control.IsRightToLeft ? left : left + width - size.Width, track.Top + ((track.Height - size.Height) / 2), size.Width + 1, size.Height), TextKind.Label, ink);
    }
}

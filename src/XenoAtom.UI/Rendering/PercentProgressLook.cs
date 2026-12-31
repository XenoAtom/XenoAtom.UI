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
    public override SizeHints Measure(ProgressBar control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var size = base.Measure(control, context);
        return size with { Natural = context.RoundUp(new SizeF64(size.Natural.Width, GetHeight(control))) };
    }

    /// <inheritdoc/>
    protected override RectF64 GetTrack(ProgressBar control, RectF64 bounds)
    {
        ArgumentNullException.ThrowIfNull(control);
        var height = double.IsNaN(control.Height) ? Math.Min(GetHeight(control), bounds.Height) : bounds.Height;
        return RectF64.FromSize(bounds.Left, Visual.Round(bounds.Top + ((bounds.Height - height) / 2), control.SystemWindow!.Scale), bounds.Width, height);
    }

    // The number must fit when the texts are large.
    private double GetHeight(ProgressBar control) => Math.Max(Height, control.Scope!.Sizes.GetText(TextKind.Label).LineHeight + 2);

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
    private protected override bool HasSign(ProgressBar control) => false;

    /// <summary>
    /// Gets where the sign and the number begin in a bar that stands still, from the start of the line of text: in the middle, or as near to it as the end of the filling lets them be in one piece.
    /// While the bar is at work, the number stays in the middle and the front goes through it. Otherwise it would jump.
    /// </summary>
    /// <param name="length">The length of the bar.</param>
    /// <param name="width">The width of both.</param>
    /// <param name="front">Where the filling ends.</param>
    internal static double GetStart(double length, double width, double front)
    {
        const double Beside = 8;
        var middle = (length - width) / 2;
        if (front <= middle - Beside || front >= middle + width + Beside)
        {
            return middle;
        }

        var (on, after) = (front - Beside - width, front + Beside);
        var (fitsOn, fitsAfter) = (on >= Beside, after + width <= length - Beside);
        return fitsOn && (!fitsAfter || middle - on <= after - middle) ? on : fitsAfter ? after : middle;
    }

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

        // In a narrow bar the sign counts more than the number.
        var hasSign = control.IsPaused || control.IsFailed;
        var side = hasSign ? Math.Min(10, track.Height - 6) : 0;
        if (side + size.Width + (hasSign ? Space : 0) > track.Width)
        {
            (length, size) = (0, default);
        }

        if (side > track.Width || (length == 0 && side <= 0))
        {
            return;
        }

        // A picture of its own, so that the bar below it stays when the number changes.
        context.BeginPicture();
        var width = side + size.Width + (hasSign && length > 0 ? Space : 0);
        var left = (track.Width - width) / 2;
        if (hasSign && control.Done is { } front)
        {
            left = GetStart(track.Width, width, front * track.Width);
        }

        left = track.Left + (control.IsRightToLeft ? track.Width - left - width : left);
        if (hasSign && side > 0)
        {
            var place = RectF64.FromSize(control.IsRightToLeft ? left + width - side : left, track.Center.Y - (side / 2), side, side);
            ProgressShape.DrawSign(control.IsFailed, context, place, ink);
        }

        context.Text(text[..length], RectF64.FromSize(control.IsRightToLeft ? left : left + width - size.Width, track.Top + ((track.Height - size.Height) / 2), size.Width + 1, size.Height), TextKind.Label, ink);
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a <see cref="ProgressBar"/> with <see cref="ProgressBar.Steps"/>: a piece for each step with its name below, and a mark for each that is done.</summary>
public class StepProgressLook : ProgressBarLook
{
    private const double Space = 6;
    private const double Icon = 12;
    private const double Beside = 4;

    /// <summary>Initializes a new instance of the <see cref="StepProgressLook"/> class.</summary>
    public StepProgressLook() => Height = 6;

    /// <inheritdoc/>
    public override SizeHints Measure(ProgressBar control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Steps is not { Count: > 0 } steps)
        {
            return base.Measure(control, context);
        }

        var (width, height) = (0.0, 0.0);
        for (var i = 0; i < steps.Count; i++)
        {
            var size = context.MeasureText(steps[i], TextKind.Caption);
            (width, height) = (Math.Max(width, size.Width + Icon + Beside), size.Height);
        }

        height += Height + Space;
        return new SizeHints(context.RoundUp(new SizeF64(steps.Count * (width + Space), height))) { Min = new SizeF64(steps.Count * 2 * Space, height), ShrinkX = 1 };
    }

    /// <inheritdoc/>
    public override void Render(ProgressBar control, DrawContext context)
    {
        base.Render(control, context);
        if (!HasNames(control))
        {
            return;
        }

        var steps = control.Steps!;
        context.BeginPicture();
        var top = GetTrack(control, context.Bounds).Bottom + Space;

        // Work that waits or has failed at its end does so in the last step.
        var last = control.IsPaused || control.IsFailed ? steps.Count - 1 : steps.Count;
        var current = control.Done is { } done ? (int)Math.Min(last, Math.Floor((done * steps.Count) + 1e-9)) : -1;
        var hasRoom = true;
        for (var i = 0; i < steps.Count; i++)
        {
            hasRoom &= Visual.FitsInto(context.MeasureText(steps[i], TextKind.Caption).Width + Icon + Beside, GetPiece(control, context.Bounds, i, steps.Count).Width);
        }

        // Without room for all names, only the one of the step at work is there, and the signs of the others that it leaves free.
        var free = hasRoom || current < 0 || current == steps.Count ? default : DrawStep(control, context, steps[current], current, current, top, hasRoom: false);
        for (var i = 0; i < steps.Count; i++)
        {
            if (hasRoom || i != current)
            {
                var place = GetPiece(control, context.Bounds, i, steps.Count);
                var sign = control.IsRightToLeft ? place.Right - Icon : place.Left;
                if (sign + Icon + Beside <= free.Left || sign >= free.Right + Beside || free.IsEmpty)
                {
                    DrawStep(control, context, hasRoom ? steps[i] : "", i, current, top, hasRoom);
                }
            }
        }
    }

    private static RectF64 DrawStep(ProgressBar control, DrawContext context, string name, int index, int current, double top, bool hasRoom)
    {
        var count = control.Steps!.Count;
        var (place, isRightToLeft, isEnabled) = (GetPiece(control, context.Bounds, index, count), control.IsRightToLeft, control.IsEffectivelyEnabled);
        var size = context.MeasureText(name, TextKind.Caption);
        var (isDone, isCurrent) = (index < current, index == current);
        var hasSign = isDone || (isCurrent && (control.IsFailed || control.IsPaused));
        var signRoom = hasSign ? Icon + Beside : 0;
        if (!hasRoom)
        {
            // It begins at its step, and before it when the name is longer than the rest of the bar.
            var width = Math.Min(context.Bounds.Width, signRoom + size.Width + 1);
            var left = Math.Clamp(isRightToLeft ? place.Right - width : place.Left, 0, context.Bounds.Width - width);
            place = RectF64.FromSize(left, top, width, size.Height);
        }

        var ink = !isEnabled ? ThemeColor.InkOff
            : isCurrent ? control.IsFailed ? ThemeColor.FaultInk : ThemeColor.Ink
            : isDone ? ThemeColor.InkSoft : ThemeColor.InkFaint;
        if (hasSign)
        {
            var square = RectF64.FromSize(isRightToLeft ? place.Right - Icon : place.Left, top + ((size.Height - Icon) / 2), Icon, Icon);
            if (isDone)
            {
                context.Icon(Icons.Check, square, isEnabled ? ThemeColor.OkInk : ThemeColor.InkOff);
            }
            else
            {
                ProgressShape.DrawSign(control.IsFailed, context, square.Deflate(2), ink);
            }
        }

        context.Text(name, isRightToLeft ? new RectF64(place.Left, top, place.Right - signRoom, top + size.Height) : new RectF64(place.Left + signRoom, top, place.Right, top + size.Height), TextKind.Caption, ink);
        return new RectF64(place.Left, top, place.Right, top + size.Height);
    }

    // The signs stand beside the names. Without names, or when nobody knows which step it is, the sign is in the bar.
    private protected override bool HasSign(ProgressBar control) => !HasNames(control) || control.Done is null;

    // In a place that is too low for them there is only the bar.
    private bool HasNames(ProgressBar control)
        => control.Steps is { Count: > 0 } && control.Size.Height + .5 >= Height + Space + control.Scope!.Sizes.GetText(TextKind.Caption).LineHeight;

    /// <inheritdoc/>
    protected override RectF64 GetTrack(ProgressBar control, RectF64 bounds)
    {
        ArgumentNullException.ThrowIfNull(control);
        return HasNames(control) ? RectF64.FromSize(bounds.Left, bounds.Top, bounds.Width, Math.Min(Height, bounds.Height)) : base.GetTrack(control, bounds);
    }

    /// <inheritdoc/>
    protected override void DrawRest(ProgressBar control, DrawContext context, RectF64 track) => DrawPieces(control, context, track, RestColor);

    /// <inheritdoc/>
    protected override void DrawFill(ProgressBar control, DrawContext context, RectF64 track, ThemeColor color) => DrawPieces(control, context, track, color);

    /// <inheritdoc/>
    protected override void DrawSecond(ProgressBar control, DrawContext context, RectF64 track, ThemeColor color) => DrawPieces(control, context, track, color);

    private void DrawPieces(ProgressBar control, DrawContext context, RectF64 track, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(control);
        var count = Math.Max(1, control.Steps?.Count ?? 1);
        for (var i = 0; i < count; i++)
        {
            var piece = GetPiece(control, track, i, count);
            context.Fill(piece, GetRadius(piece), color);
        }
    }

    // Each step has the same part of the whole width, and the space is at the end of its part. So the front is always where the value is.
    private static RectF64 GetPiece(ProgressBar control, RectF64 track, int index, int count)
    {
        var part = track.Width / count;
        var (from, to) = (index * part, ((index + 1) * part) - (index == count - 1 ? 0 : Math.Min(Space, part / 2)));
        return control.IsRightToLeft ? new RectF64(track.Right - to, track.Top, track.Right - from, track.Bottom) : new RectF64(track.Left + from, track.Top, track.Left + to, track.Bottom);
    }
}

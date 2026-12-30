// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a row whose item is on its way as a quiet bar in the place of the text. One that could not be loaded has a sign.</summary>
public class TimbreWaitingRow : ControlRenderer<WaitingRow>
{
    private const double Bar = 8;

    // The bars are not all as long as each other, as names are not.
    private static ReadOnlySpan<byte> Lengths => [52, 38, 60, 44, 34, 56, 48];

    /// <summary>Gets the renderer.</summary>
    public static TimbreWaitingRow Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(WaitingRow control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return new SizeHints(context.RoundUp(new SizeF64(0, context.Sizes.Row)));
    }

    /// <inheritdoc/>
    public override void Render(WaitingRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        RowShape.DrawFace(context, control);
        var bounds = context.Bounds;
        if (control.HasFailed)
        {
            var side = context.Theme.Sizes.SmallIcon;
            var left = control.IsRightToLeft ? bounds.Width - RowShape.Side - side : RowShape.Side;
            context.Icon(Icons.Warning, RectF64.FromSize(left, (bounds.Height - side) / 2, side, side), control.IsEffectivelyEnabled ? ThemeColor.CautionInk : ThemeColor.InkOff);
        }
        else
        {
            var width = Math.Max(0, bounds.Width - (2 * RowShape.Side)) * Lengths[Math.Max(0, control.Index) % Lengths.Length] / 100;
            var left = control.IsRightToLeft ? bounds.Width - RowShape.Side - width : RowShape.Side;
            DrawBar(control, context, RectF64.FromSize(left, (bounds.Height - Bar) / 2, width, Bar));
        }

        if (control.ShowsCurrent)
        {
            context.Outline(bounds, context.Theme.Sizes.ControlRadius, 1, ThemeColor.Accent);
        }
    }

    /// <summary>Draws what stands in the place of the text.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="bounds">The place.</param>
    protected virtual void DrawBar(WaitingRow control, DrawContext context, RectF64 bounds)
    {
        context.Fill(bounds, bounds.Height / 2, ThemeColor.Rest);
    }

    /// <inheritdoc/>
    /// <remarks>The list has the keyboard, and not the row.</remarks>
    protected override void DrawFocus(WaitingRow control, DrawContext context)
    {
    }
}

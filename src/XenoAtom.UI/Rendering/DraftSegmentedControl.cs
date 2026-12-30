// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a segmented control as a frame, with a thick line below the chosen segment. With <see cref="Theme.AnimatesControls"/> the line glides to its new place.</summary>
public class DraftSegmentedControl : ControlRenderer<SegmentedControl>
{
    private const int Mark = 1;

    /// <summary>Gets the renderer.</summary>
    public static DraftSegmentedControl Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(SegmentedControl control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return SegmentRow.Measure(control, context);
    }

    /// <inheritdoc/>
    public override void Arrange(SegmentedControl control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        SegmentRow.Arrange(control, context);
    }

    /// <inheritdoc/>
    public override void Render(SegmentedControl control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        if (SegmentRow.GetChosen(control) is { } place)
        {
            // Its center glides, because the next one can have another width. It can also be in another row.
            using (context.Moving(Mark, new PointF64(place.Center.X, place.Top), control.TakeMarkMotion()))
            {
                DrawMark(control, context, RectF64.FromSize(-place.Width / 2, 0, place.Width, place.Height));
            }
        }

        context.Content(control, ThemeColor.Inherited);
    }

    /// <summary>Draws the frame.</summary>
    /// <param name="control">The control.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(SegmentedControl control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Outline(context.Bounds, 0, 1, control.IsEffectivelyEnabled ? ThemeColor.LineStrong : ThemeColor.Line);
    }

    /// <summary>Draws the line below the chosen segment.</summary>
    /// <param name="control">The control.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the segment. The framework moves it.</param>
    protected virtual void DrawMark(SegmentedControl control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Fill(new RectF64(place.Left, place.Bottom - 2, place.Right, place.Bottom), control.IsEffectivelyEnabled ? ThemeColor.Accent : ThemeColor.InkOff);
    }

    /// <inheritdoc/>
    protected override void DrawFocus(SegmentedControl control, DrawContext context) => context.Outline(context.Bounds.Inflate(3), 0, 1, ThemeColor.Accent);
}

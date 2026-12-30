// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a segmented control as a well, in which the chosen segment stands as a key. With <see cref="Theme.AnimatesControls"/> the key glides to its new place.</summary>
public class TimbreSegmentedControl : ControlRenderer<SegmentedControl>
{
    private const int Mark = 1;

    /// <summary>Gets the renderer.</summary>
    public static TimbreSegmentedControl Default { get; } = new();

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

    /// <summary>Draws the well.</summary>
    /// <param name="control">The control.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(SegmentedControl control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var radius = context.Theme.Sizes.ControlRadius;
        if (control.IsEffectivelyEnabled)
        {
            context.Surface(context.Bounds, radius, ThemeColor.Well, Relief.Well);
        }
        else
        {
            context.Outline(context.Bounds, radius, 1, ThemeColor.Line);
        }
    }

    /// <summary>Draws the key below what is on the chosen segment.</summary>
    /// <param name="control">The control.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">Where to draw it. The framework moves it.</param>
    protected virtual void DrawMark(SegmentedControl control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var radius = context.Theme.Sizes.ChoiceRadius;
        if (control.IsEffectivelyEnabled)
        {
            context.Surface(place, radius, ThemeColor.Key, Relief.Key);
        }
        else
        {
            context.Outline(place, radius, 1, ThemeColor.Line);
        }
    }

    /// <inheritdoc/>
    protected override void DrawFocus(SegmentedControl control, DrawContext context) => context.FocusRing(context.Bounds, context.Theme.Sizes.ControlRadius);
}

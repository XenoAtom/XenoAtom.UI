// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a row of a <see cref="SelectionList{T, TKey}"/>: a check box, and the content of the item beside it.</summary>
public class TimbreCheckRow : ControlRenderer<CheckRow>
{
    /// <summary>Gets the radius of the box.</summary>
    protected virtual double BoxRadius => 4;

    /// <summary>Gets the renderer.</summary>
    public static TimbreCheckRow Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(CheckRow control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return context.Content(control, context.Round(GetPadding(context.Sizes, above: 3)), TextKind.Body).AtLeast(context.RoundUp(new SizeF64(0, context.Sizes.Row)));
    }

    /// <inheritdoc/>
    public override void Arrange(CheckRow control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Content is { } content)
        {
            context.Arrange(content, context.Bounds.Deflate(context.Round(GetPadding(context.Sizes, above: 0))), HorizontalAlignment.Stretch, VerticalAlignment.Center);
        }

        RowShape.ArrangeActions(context, control);
    }

    /// <inheritdoc/>
    public override void Render(CheckRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        var (bounds, size) = (context.Bounds, context.Theme.Sizes.Icon);
        var place = RectF64.FromSize(control.IsRightToLeft ? bounds.Right - RowShape.Side - size : RowShape.Side, (bounds.Height - size) / 2, size, size);
        DrawBox(control, context, place);
        if (control.IsChecked)
        {
            DrawMark(control, context, place);
        }

        if (control.Content is { } content)
        {
            context.Draw(content, control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
        }

        if (control.ShowsCurrent)
        {
            DrawCurrent(control, context);
        }

        RowShape.DrawActions(context, control);
    }

    /// <summary>Draws what is behind the row.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(CheckRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        RowShape.DrawFace(context, control);
    }

    /// <summary>Draws the box without its mark.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the box.</param>
    protected virtual void DrawBox(CheckRow control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        ChoiceMark.DrawFace(context, place, BoxRadius, control.IsChecked, control.IsEffectivelyEnabled, control.IsHovered, isPressed: false);
    }

    /// <summary>Draws the tick.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the box.</param>
    protected virtual void DrawMark(CheckRow control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Icon(TimbreCheckBox.Check, place.Deflate(place.Width / 8), control.IsEffectivelyEnabled ? ThemeColor.OnAccent : ThemeColor.InkOff);
    }

    /// <summary>Draws a mark around the row to which the keys have gone, see <see cref="ItemRow.ShowsCurrent"/>.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawCurrent(CheckRow control, DrawContext context) => context.Outline(context.Bounds, context.Theme.Sizes.ControlRadius, 1, ThemeColor.Accent);

    /// <inheritdoc/>
    /// <remarks>The list has the keyboard, and not the row.</remarks>
    protected override void DrawFocus(CheckRow control, DrawContext context)
    {
    }

    // The text begins where the one of a check box does.
    private static InsetsF64 GetPadding(ThemeSizes sizes, double above) => new(RowShape.Side + sizes.Icon + LabeledMark.Gap, above, RowShape.Side, above);
}

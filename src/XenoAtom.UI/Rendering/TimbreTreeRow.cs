// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a row of a tree: an arrow that says whether the item is open, its icon and its content. Each level begins a little later.</summary>
public class TimbreTreeRow : ControlRenderer<TreeRow>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreTreeRow Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(TreeRow control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var padding = context.Round(GetPadding(control, context.Sizes, context.Constraints.MaxWidth));
        return (context.Measure(control.Content!, context.Constraints.Deflate(padding), TextKind.Body).Inflate(padding) with { ShrinkY = 0 }).AtLeast(context.RoundUp(new SizeF64(0, context.Sizes.Row)));
    }

    /// <inheritdoc/>
    public override void Arrange(TreeRow control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        var start = TreeShape.GetStart(control.Level, control.DeepestLevel, bounds.Width, context.Sizes);
        control.ArrowPlace = TreeShape.GetArrowTarget(start, bounds.Height, context.Sizes);
        var place = bounds.Deflate(context.Round(GetPadding(control, context.Sizes, bounds.Width)));
        if (control.Editor is { } editor)
        {
            // Its text begins where the name has begun.
            context.Arrange(editor, new RectF64(Math.Max(0, place.Left - 6), 1, bounds.Right - 2, bounds.Height - 1), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
        else
        {
            context.Arrange(control.Content!, place, HorizontalAlignment.Stretch, VerticalAlignment.Center);
        }

        if (control.SpinnerPart is { } spinner)
        {
            // It is wider than the arrow.
            context.Arrange(spinner, control.ArrowPlace, HorizontalAlignment.Center, VerticalAlignment.Center);
        }
    }

    /// <inheritdoc/>
    public override void Render(TreeRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        var bounds = context.Bounds;
        var isEnabled = control.IsEffectivelyEnabled;
        var start = TreeShape.GetStart(control.Level, control.DeepestLevel, bounds.Width, context.Theme.Sizes);
        if (control.SpinnerPart is { IsShown: true } spinner)
        {
            context.Draw(spinner);
        }
        else if (control.HasChildren)
        {
            DrawArrow(control, context, TreeShape.Mirror(TreeShape.GetArrowPlace(start, bounds.Height, context.Theme.Sizes), bounds.Width, control.IsRightToLeft));
        }

        if (control.Icon is { } icon)
        {
            var size = context.Theme.Sizes.Icon;
            var place = RectF64.FromSize(TreeShape.GetIconStart(start, context.Theme.Sizes), (bounds.Height - size) / 2, size, size);
            context.Icon(icon, TreeShape.Mirror(place, bounds.Width, control.IsRightToLeft), !isEnabled ? ThemeColor.InkOff : control.IsSelected ? ThemeColor.Ink : ThemeColor.InkSoft);
        }

        if (control.Editor is { } editor)
        {
            context.Draw(editor);
        }
        else
        {
            context.Draw(control.Content!, isEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
        }

        if (control.ShowsCurrent)
        {
            DrawCurrent(control, context);
        }
    }

    /// <summary>Draws what is behind the row.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(TreeRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        RowShape.DrawFace(context, control);
    }

    /// <summary>Draws the arrow of an item that can be opened.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the arrow.</param>
    protected virtual void DrawArrow(TreeRow control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Icon(GetArrow(control), place, !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsSelected ? ThemeColor.InkSoft : ThemeColor.InkFaint);
    }

    /// <summary>Gets the arrow: down for an open item, and otherwise to where the text goes.</summary>
    /// <param name="control">The row.</param>
    /// <returns>The arrow.</returns>
    protected static IconData GetArrow(TreeRow control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.IsExpanded ? Icons.ChevronDown : Icons.ChevronRight;
    }

    /// <summary>Draws a mark around the row to which the keys have gone, see <see cref="ItemRow.ShowsCurrent"/>.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawCurrent(TreeRow control, DrawContext context)
        => context.Outline(context.Bounds, context.Theme.Sizes.ControlRadius, 1, ThemeColor.Accent);

    /// <inheritdoc/>
    /// <remarks>The tree has the keyboard, and not the row.</remarks>
    protected override void DrawFocus(TreeRow control, DrawContext context)
    {
    }

    private static InsetsF64 GetPadding(TreeRow control, ThemeSizes sizes, double width)
        => new(TreeShape.GetContentStart(TreeShape.GetStart(control.Level, control.DeepestLevel, width, sizes), control.HasIconRoom, sizes), 0, RowShape.Side, 0);
}

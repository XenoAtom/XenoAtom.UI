// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the row of a tree that says why nobody could read what is in an item: a sign, the reason, and a button that tries it again.</summary>
public class TimbreTreeFailureRow : ControlRenderer<TreeFailureRow>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreTreeFailureRow Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(TreeFailureRow control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var button = context.Measure(control.TryAgainPart, LayoutConstraints.Unbounded).Natural;
        var padding = context.Round(GetPadding(control, context.Sizes, context.Constraints.MaxWidth, button.Width));
        var label = context.Measure(control.Label, context.Constraints.Deflate(padding), TextKind.Body).Inflate(padding);
        return (label with { ShrinkY = 0 }).AtLeast(context.RoundUp(new SizeF64(0, context.Sizes.Row)));
    }

    /// <inheritdoc/>
    public override void Arrange(TreeFailureRow control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        var button = context.Measure(control.TryAgainPart, LayoutConstraints.Unbounded).Natural.Width;
        context.Arrange(control.Label, bounds.Deflate(context.Round(GetPadding(control, context.Sizes, bounds.Width, button))), HorizontalAlignment.Start, VerticalAlignment.Center);

        // It is not higher than the row, which is not higher than the others.
        context.Arrange(control.TryAgainPart, bounds.Deflate(new InsetsF64(0, 1, 1, 1)), HorizontalAlignment.End, VerticalAlignment.Stretch);
    }

    /// <inheritdoc/>
    public override void Render(TreeFailureRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        var (bounds, size, isEnabled) = (context.Bounds, context.Theme.Sizes.SmallIcon, control.IsEffectivelyEnabled);
        var start = TreeShape.GetIconStart(TreeShape.GetStart(control.Level, control.DeepestLevel, bounds.Width, context.Theme.Sizes), context.Theme.Sizes);
        var place = RectF64.FromSize(start, (bounds.Height - size) / 2, size, size);
        context.Icon(Icons.Warning, TreeShape.Mirror(place, bounds.Width, control.IsRightToLeft), isEnabled ? ThemeColor.CautionInk : ThemeColor.InkOff);
        context.Draw(control.Label, isEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff);
        context.Draw(control.TryAgainPart);
        if (control.ShowsCurrent)
        {
            DrawCurrent(control, context);
        }
    }

    /// <summary>Draws what is behind the row.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(TreeFailureRow control, DrawContext context)
    {
    }

    /// <summary>Draws a mark around the row to which the keys have gone, see <see cref="ItemRow.ShowsCurrent"/>.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawCurrent(TreeFailureRow control, DrawContext context)
        => context.Outline(context.Bounds, context.Theme.Sizes.ControlRadius, 1, ThemeColor.Accent);

    /// <inheritdoc/>
    /// <remarks>The tree has the keyboard, and not the row.</remarks>
    protected override void DrawFocus(TreeFailureRow control, DrawContext context)
    {
    }

    private static InsetsF64 GetPadding(TreeFailureRow control, ThemeSizes sizes, double width, double button)
        => new(TreeShape.GetIconStart(TreeShape.GetStart(control.Level, control.DeepestLevel, width, sizes), sizes) + sizes.SmallIcon + RowShape.Gap, 0, button + RowShape.Gap, 0);
}

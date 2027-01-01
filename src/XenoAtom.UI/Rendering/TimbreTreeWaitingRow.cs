// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a row of a tree without an item: a quiet bar while the item is on its way, and otherwise a sign, the reason, and a button that tries it again.</summary>
public class TimbreTreeWaitingRow : ControlRenderer<TreeWaitingRow>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreTreeWaitingRow Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(TreeWaitingRow control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var button = context.Measure(control.RetryPart, LayoutConstraints.Unbounded).Natural;
        var padding = context.Round(GetPadding(control, context.Sizes, context.Constraints.MaxWidth, button.Width));
        var label = context.Measure(control.Label, context.Constraints.Deflate(padding), TextKind.Body).Inflate(padding);
        return (label with { ShrinkY = 0 }).AtLeast(context.RoundUp(new SizeF64(0, context.Sizes.Row)));
    }

    /// <inheritdoc/>
    public override void Arrange(TreeWaitingRow control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        var button = context.Measure(control.RetryPart, LayoutConstraints.Unbounded).Natural.Width;
        context.Arrange(control.Label, bounds.Deflate(context.Round(GetPadding(control, context.Sizes, bounds.Width, button))), HorizontalAlignment.Start, VerticalAlignment.Center);

        // It is not higher than the row, which is not higher than the others.
        context.Arrange(control.RetryPart, bounds.Deflate(new InsetsF64(0, 1, 1, 1)), HorizontalAlignment.End, VerticalAlignment.Stretch);
    }

    /// <inheritdoc/>
    public override void Render(TreeWaitingRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        var (bounds, size, isEnabled) = (context.Bounds, context.Theme.Sizes.SmallIcon, control.IsEffectivelyEnabled);
        var start = TreeShape.GetIconStart(TreeShape.GetStart(control.Level, control.DeepestLevel, bounds.Width, context.Theme.Sizes), context.Theme.Sizes);
        if (control.HasFailed)
        {
            var place = RectF64.FromSize(start, (bounds.Height - size) / 2, size, size);
            context.Icon(Icons.Warning, TreeShape.Mirror(place, bounds.Width, control.IsRightToLeft), isEnabled ? ThemeColor.CautionInk : ThemeColor.InkOff);
            context.Draw(control.Label, isEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff);
            context.Draw(control.RetryPart);
        }
        else
        {
            DrawBar(control, context, RowShape.GetWaitingBar(control, bounds.Size, start));
        }

        if (control.ShowsCurrent)
        {
            DrawCurrent(control, context);
        }
    }

    /// <summary>Draws what is behind the row.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(TreeWaitingRow control, DrawContext context)
    {
    }

    /// <summary>Draws what stands in the place of an item that is on its way.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="bounds">The place.</param>
    protected virtual void DrawBar(TreeWaitingRow control, DrawContext context, RectF64 bounds) => context.Fill(bounds, bounds.Height / 2, ThemeColor.Rest);

    /// <summary>Draws a mark around the row to which the keys have gone, see <see cref="ItemRow.ShowsCurrent"/>.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawCurrent(TreeWaitingRow control, DrawContext context)
        => context.Outline(context.Bounds, context.Theme.Sizes.ControlRadius, 1, ThemeColor.Accent);

    /// <inheritdoc/>
    /// <remarks>The tree has the keyboard, and not the row.</remarks>
    protected override void DrawFocus(TreeWaitingRow control, DrawContext context)
    {
    }

    private static InsetsF64 GetPadding(TreeWaitingRow control, ThemeSizes sizes, double width, double button)
        => new(TreeShape.GetIconStart(TreeShape.GetStart(control.Level, control.DeepestLevel, width, sizes), sizes) + sizes.SmallIcon + RowShape.Gap, 0, button + RowShape.Gap, 0);
}

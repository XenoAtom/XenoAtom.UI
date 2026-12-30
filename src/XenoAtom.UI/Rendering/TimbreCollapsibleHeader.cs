// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the title of a <see cref="Collapsible"/>: an arrow, a strong text, and at the end a quiet one that says what is in it.</summary>
public class TimbreCollapsibleHeader : ControlRenderer<CollapsibleHeader>
{
    // The smallest space between the title and the text at the end.
    private const double Between = 12;

    /// <summary>Gets the renderer.</summary>
    public static TimbreCollapsibleHeader Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(CollapsibleHeader control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var start = CollapsibleShape.GetTextStart(context.Sizes);
        var room = new LayoutConstraints(Math.Max(0, context.Constraints.MaxWidth - start), double.PositiveInfinity);
        var label = context.Measure(control.Label, room, TextKind.Subheading).Natural;
        var summary = context.Measure(control.SummaryPart, room, TextKind.BodySmall).Natural;
        var width = start + label.Width + (summary.Width > 0 ? Between + summary.Width : 0);
        return new SizeHints(context.RoundUp(new SizeF64(Math.Min(width, context.Constraints.MaxWidth), Math.Max(context.Sizes.Control + 8, label.Height)))) { ShrinkX = 1 };
    }

    /// <inheritdoc/>
    public override void Arrange(CollapsibleHeader control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var place = context.Bounds.Deflate(context.Round(new InsetsF64(CollapsibleShape.GetTextStart(context.Sizes), 0, 0, 0)));

        // The title says what it is, so the other text gets only what is left.
        var label = Math.Min(place.Width, context.Measure(control.Label, new LayoutConstraints(place.Width, double.PositiveInfinity)).Natural.Width);
        context.Arrange(control.Label, new RectF64(place.Left, place.Top, place.Left + label, place.Bottom), HorizontalAlignment.Stretch, VerticalAlignment.Center);
        context.Arrange(control.SummaryPart, new RectF64(Math.Min(place.Right, place.Left + label + Between), place.Top, place.Right, place.Bottom), HorizontalAlignment.End, VerticalAlignment.Center);
    }

    /// <inheritdoc/>
    public override void Render(CollapsibleHeader control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        var (bounds, size) = (context.Bounds, CollapsibleShape.GetArrowSize(context.Theme.Sizes));
        DrawIcon(control, context, RectF64.FromSize(control.IsRightToLeft ? bounds.Right - size : 0, (bounds.Height - size) / 2, size, size));
        context.Draw(control.Label, GetInk(control));
        context.Draw(control.SummaryPart, control.IsEffectivelyEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff);
    }

    /// <summary>Draws what is behind the title: nothing.</summary>
    /// <param name="control">The title.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(CollapsibleHeader control, DrawContext context)
    {
    }

    /// <summary>Draws the arrow: down while it is open, and otherwise to where the text goes.</summary>
    /// <param name="control">The title.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the arrow.</param>
    protected virtual void DrawIcon(CollapsibleHeader control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var ink = !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsHovered || control.IsPressed ? ThemeColor.Ink : ThemeColor.InkFaint;
        context.Icon(control.Owner.IsExpanded ? Icons.ChevronDown : Icons.ChevronRight, place, ink);
    }

    /// <inheritdoc/>
    /// <remarks>The ring is a little larger than the title at its sides, where a <see cref="Plate"/> has room.</remarks>
    protected override void DrawFocus(CollapsibleHeader control, DrawContext context)
    {
        var bounds = context.Bounds;
        context.Outline(new RectF64(-6, 3, bounds.Right + 6, bounds.Bottom - 3), context.Theme.Sizes.ControlRadius, 2, ThemeColor.Accent);
    }

    /// <summary>Gets the color of the title.</summary>
    /// <param name="control">The title.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(CollapsibleHeader control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff;
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Gives the title of a <see cref="Collapsible"/> the whole width, and lets the content begin below the text of the title.</summary>
public class TimbreCollapsible : ControlRenderer<Collapsible>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreCollapsible Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Collapsible control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var header = context.Measure(control.HeaderPart, context.Constraints with { MaxHeight = double.PositiveInfinity });
        var height = header.Natural.Height;
        if (!IsOpen(control))
        {
            return header with { GrowY = 0, ShrinkY = 0 };
        }

        var padding = context.Round(GetPadding(control, context.Sizes, height));
        var content = context.Measure(control.ContentPart, context.Constraints.Deflate(padding)).Inflate(padding);
        return content with { Natural = new SizeF64(Math.Max(header.Natural.Width, content.Natural.Width), content.Natural.Height), Baseline = header.Baseline };
    }

    /// <inheritdoc/>
    public override void Arrange(Collapsible control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        var height = Math.Min(bounds.Height, context.Measure(control.HeaderPart, new LayoutConstraints(bounds.Width, double.PositiveInfinity)).Natural.Height);
        context.Arrange(control.HeaderPart, new RectF64(0, 0, bounds.Width, height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);

        // While it closes, what has been in it is seen a little longer, at the same place.
        var place = bounds.Deflate(context.Round(GetPadding(control, context.Sizes, height)));
        context.Arrange(control.ContentPart, IsOpen(control) ? place : new RectF64(place.Left, place.Top, place.Right, place.Top), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    /// <inheritdoc/>
    public override void Render(Collapsible control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Draw(control.HeaderPart);
        context.Draw(control.ContentPart);
    }

    /// <summary>Gets whether there is something to see below the title.</summary>
    private static bool IsOpen(Collapsible control) => control.IsExpanded && !control.ContentPart.IsCollapsed;

    private static InsetsF64 GetPadding(Collapsible control, ThemeSizes sizes, double header) => new(control.IndentsContent ? CollapsibleShape.GetTextStart(sizes) : 0, header, 0, 8);
}

/// <summary>The sizes that the title and the content have in common.</summary>
internal static class CollapsibleShape
{
    public const double Gap = 8;

    public static double GetArrowSize(ThemeSizes sizes) => sizes.SmallIcon * .85;

    public static double GetTextStart(ThemeSizes sizes) => GetArrowSize(sizes) + Gap;
}

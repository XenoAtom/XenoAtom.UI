// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Puts visuals one below the other. Each one gets the whole width, and the height that it asks for.</summary>
public sealed partial class VStack : Panel
{
    /// <summary>Initializes a new instance of the <see cref="VStack"/> class.</summary>
    /// <param name="children">The visuals in it.</param>
    public VStack(params ReadOnlySpan<Visual> children) : base(children)
    {
    }

    /// <summary>Gets or sets the distance between two visuals.</summary>
    [Bindable]
    public partial double Spacing { get; set; }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var (padding, spacing) = (Padding, Spacing);
        var constraints = context.Constraints.Deflate(padding) with { MaxHeight = double.PositiveInfinity };
        double width = 0, height = 0;
        double? baseline = null;
        var isFirst = true;
        foreach (var child in Children)
        {
            var hints = context.Measure(child, constraints);
            if (isFirst)
            {
                baseline = hints.Baseline;
                isFirst = false;
            }
            else
            {
                height += spacing;
            }

            width = Math.Max(width, hints.Natural.Width);
            height += hints.Natural.Height;
        }

        return new SizeHints { Natural = new SizeF64(width, Math.Max(0, height)), Baseline = baseline }.Inflate(padding);
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var area = context.Bounds.Deflate(Padding);
        var spacing = Spacing;
        var top = area.Top;
        foreach (var child in Children)
        {
            var height = context.GetHints(child).Natural.Height;
            context.Arrange(child, new RectF64(area.Left, top, area.Right, top + height));
            top += height + spacing;
        }
    }
}

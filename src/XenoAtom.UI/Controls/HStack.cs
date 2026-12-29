// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Puts visuals side by side, in the middle of the height. Each one gets the width that it asks for.</summary>
public sealed partial class HStack : Panel
{
    /// <summary>Initializes a new instance of the <see cref="HStack"/> class.</summary>
    /// <param name="children">The visuals in it.</param>
    public HStack(params ReadOnlySpan<Visual> children) : base(children)
    {
    }

    /// <summary>Gets or sets the distance between two visuals.</summary>
    [Bindable]
    public partial double Spacing { get; set; }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var (padding, spacing) = (Padding, Spacing);
        var constraints = context.Constraints.Deflate(padding);
        double width = 0, height = 0;
        var isFirst = true;
        foreach (var child in Children)
        {
            if (!isFirst)
            {
                width += spacing;
            }

            isFirst = false;
            var hints = context.Measure(child, constraints with { MaxWidth = Math.Max(0, constraints.MaxWidth - width) });
            width += hints.Natural.Width;
            height = Math.Max(height, hints.Natural.Height);
        }

        return new SizeHints(new SizeF64(Math.Max(0, width), height)).Inflate(padding);
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var area = context.Bounds.Deflate(Padding);
        var spacing = Spacing;
        var left = area.Left;
        foreach (var child in Children)
        {
            var width = context.GetHints(child).Natural.Width;
            context.Arrange(child, new RectF64(left, area.Top, left + width, area.Bottom), HorizontalAlignment.Start, VerticalAlignment.Center);
            left += width + spacing;
        }
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Puts visuals on top of each other: the last one is in front. The alignment of each one says where it stands.</summary>
/// <remarks>
/// It is as large as the largest visual in it. By default a visual stands at the start and at the top, and one that grows fills the stack.
/// </remarks>
/// <example>
/// <code>
/// new ZStack(photo, new TextBlock("New").Margin(8))
/// </code>
/// </example>
public sealed class ZStack : Panel
{
    /// <summary>Initializes a new instance of the <see cref="ZStack"/> class.</summary>
    /// <param name="children">The visuals in it, those behind first.</param>
    public ZStack(params ReadOnlySpan<Visual> children) : base(children)
    {
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var padding = context.Round(Padding);
        return base.OnMeasure(context.Deflate(padding)).Inflate(padding);
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var area = context.Bounds.Deflate(context.Round(Padding));
        foreach (var child in Children)
        {
            context.Arrange(child, area);
        }
    }
}

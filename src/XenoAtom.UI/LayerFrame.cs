// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI;

/// <summary>The content of a <see cref="Layer"/> with its shadow. When the layer has a window of its own, this is what stands in it.</summary>
internal sealed class LayerFrame(Layer layer) : Visual
{
    public Visual? Content
    {
        get => GetOnlyChild();
        set => SetOnlyChild(value);
    }

    /// <summary>Gets whether this is the root of the pictures in another window.</summary>
    internal override bool StartsPictures => layer.HasWindow;

    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var insets = layer.GetInsets();
        return context.Measure(Content!, context.Constraints.Deflate(insets)).Inflate(insets);
    }

    protected override void OnArrange(ArrangeContext context) => context.Arrange(Content!, context.Bounds.Deflate(layer.GetInsets()), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);

    protected override void OnRender(DrawContext context)
    {
        var (position, size) = (Content!.Position, Content.Size);
        if (layer.GetInsets() != default)
        {
            context.Shadow(RectF64.FromSize(position.X, position.Y, size.Width, size.Height), layer.ShadowRadius, layer.Shadow);
        }

        context.Draw(Content);
    }
}

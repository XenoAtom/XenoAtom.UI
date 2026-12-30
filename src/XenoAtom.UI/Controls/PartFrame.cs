// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The place of a visual that the app gives to a control. The control hides it, or cuts it off, and what the app has set on its visual stays.</summary>
internal sealed class PartFrame : Visual
{
    public Visual? Content
    {
        get => GetOnlyChild();
        set => SetOnlyChild(value);
    }

    protected override SizeHints OnMeasure(MeasureContext context) => Content is { } content ? context.Measure(content, context.Constraints) : default;

    protected override void OnArrange(ArrangeContext context)
    {
        if (Content is { } content)
        {
            context.Arrange(content, context.Bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
    }
}

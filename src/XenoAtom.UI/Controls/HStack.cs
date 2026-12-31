// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Layout;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Controls;

/// <summary>Puts visuals side by side, in the middle of the height. Each one gets the width that it asks for.</summary>
/// <example>
/// <code>
/// new HStack(new Button("Save").Primary(), new Button("Cancel")).Spacing(8)
/// </code>
/// </example>
public sealed partial class HStack : Panel
{
    /// <summary>Initializes a new instance of the <see cref="HStack"/> class.</summary>
    /// <param name="children">The visuals in it.</param>
    public HStack(params ReadOnlySpan<Visual> children) : base(children)
    {
    }

    /// <summary>Gets or sets the distance between two visuals.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial double Spacing { get; set; }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var padding = context.Round(Padding);
        return StackLayout.Measure(context.Deflate(padding), Children, Spacing, isVertical: false).Inflate(padding);
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
        => StackLayout.Arrange(context, Children, context.Bounds.Deflate(context.Round(Padding)), Spacing, isVertical: false);
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Layout;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Controls;

/// <summary>Puts visuals side by side, and starts a new row when the next one does not fit. With <see cref="IsVertical"/> it makes columns.</summary>
/// <remarks>
/// <para>
/// A row is as high as the highest visual in it, and the others stand at its top unless their alignment says otherwise. A visual that is wider than the
/// row gets a row of its own and the width of the row, so a long text gets more lines. One with <see cref="Visual.Grow"/> takes what is left in its row.
/// </para>
/// <para>
/// Something around it must limit the width, or the height for columns. Where nothing does, all visuals are in one row or column: a <see cref="VStack"/>
/// limits the width of what is in it, but not the height.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// new WrapStack("desktop", "reactive", new Button("Add")).Spacing(8).LineSpacing(4)
/// </code>
/// </example>
public sealed partial class WrapStack : Panel
{
    /// <summary>Initializes a new instance of the <see cref="WrapStack"/> class.</summary>
    /// <param name="children">The visuals in it.</param>
    public WrapStack(params ReadOnlySpan<Visual> children) : base(children)
    {
    }

    /// <summary>Gets or sets whether the visuals are in columns, from the top to the bottom, and not in rows.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial bool IsVertical { get; set; }

    /// <summary>Gets or sets the distance between two visuals in a row or a column.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial double Spacing { get; set; }

    /// <summary>Gets or sets the distance between two rows or columns.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial double LineSpacing { get; set; }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var padding = context.Round(Padding);
        return WrapLayout.Measure(context.Deflate(padding), Children, Spacing, LineSpacing, IsVertical).Inflate(padding);
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
        => WrapLayout.Arrange(context, Children, context.Bounds.Deflate(context.Round(Padding)), Spacing, LineSpacing, IsVertical);
}

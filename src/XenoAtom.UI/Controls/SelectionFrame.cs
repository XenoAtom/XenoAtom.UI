// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The rectangle that somebody draws to select items. It lies over the rows and scrolls with them.</summary>
internal sealed partial class SelectionFrame : Visual
{
    // The items in it stay readable, and the line says where it ends without the color.
    private const double Ground = .14;

    public SelectionFrame() => IsHitTestVisible = false;

    /// <summary>Gets or sets its place in the rows, from left to right in each language.</summary>
    [Bindable]
    public partial RectF64 Place { get; set; }

    /// <inheritdoc/>
    internal override bool StartsPictures => true;

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context) => default;

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        var accent = context.GetColor(ThemeColor.Accent);
        context.Recorder.FillRect(context.Bounds, accent.WithAlpha(accent.A * Ground), context.Transform);
        context.Outline(context.Bounds, 0, 1, ThemeColor.Accent);
    }
}

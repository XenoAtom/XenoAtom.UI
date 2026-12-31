// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a window in a <see cref="WindowArea"/> as a frame without a shadow.</summary>
public class DraftWindowBorder : TimbreWindowBorder
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftWindowBorder Default { get; } = new();

    /// <inheritdoc/>
    protected override double GetRadius(DrawContext context) => 0;

    /// <inheritdoc/>
    protected override void DrawShadow(WindowBorder control, DrawContext context, RectF64 edge, double radius)
    {
    }
}

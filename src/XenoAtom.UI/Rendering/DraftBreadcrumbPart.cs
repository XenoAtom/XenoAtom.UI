// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a part of a breadcrumb with square corners, and a line below the one under the pointer.</summary>
public class DraftBreadcrumbPart : TimbreBreadcrumbPart
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftBreadcrumbPart Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(BreadcrumbPart control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsEffectivelyEnabled && (control.IsHovered || control.IsPressed))
        {
            context.Fill(new RectF64(place.Left, place.Bottom - 2, place.Right, place.Bottom), control.IsPressed ? ThemeColor.Accent : ThemeColor.LineStrong);
        }
    }

    /// <inheritdoc/>
    protected override void DrawFocus(BreadcrumbPart control, DrawContext context, RectF64 place) => context.Outline(place, 0, 2, ThemeColor.Accent);
}

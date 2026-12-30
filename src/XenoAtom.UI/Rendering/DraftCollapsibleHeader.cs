// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the title of a <see cref="Collapsible"/> with a plus or a minus in a square.</summary>
public class DraftCollapsibleHeader : TimbreCollapsibleHeader
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftCollapsibleHeader Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawIcon(CollapsibleHeader control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var ink = !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsHovered || control.IsPressed ? ThemeColor.Accent : ThemeColor.Ink;
        context.Outline(place, 0, 1, ink);
        var center = place.Center;
        context.Fill(new RectF64(place.Left + 3, center.Y - .5, place.Right - 3, center.Y + .5), ink);
        if (!control.Owner.IsExpanded)
        {
            context.Fill(new RectF64(center.X - .5, place.Top + 3, center.X + .5, place.Bottom - 3), ink);
        }
    }

    /// <inheritdoc/>
    protected override void DrawFocus(CollapsibleHeader control, DrawContext context)
    {
        var bounds = context.Bounds;
        context.Outline(new RectF64(-6, 3, bounds.Right + 6, bounds.Bottom - 3), 0, 1, ThemeColor.Accent);
    }
}

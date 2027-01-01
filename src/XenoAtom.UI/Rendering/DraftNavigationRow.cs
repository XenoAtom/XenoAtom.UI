// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a place of an app with square corners. The open one has a bar at the side where the text begins.</summary>
public class DraftNavigationRow : TimbreNavigationRow
{
    private const double Bar = 3;

    /// <summary>Gets the renderer.</summary>
    public static new DraftNavigationRow Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(NavigationRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        if (control.IsSelected)
        {
            context.Fill(bounds, ThemeColor.Choice);
            context.Fill(RectF64.FromSize(control.IsRightToLeft ? bounds.Right - Bar : 0, 0, Bar, bounds.Height), control.IsListFocused ? ThemeColor.Accent : ThemeColor.LineStrong);
        }
        else if (control.IsHovered || control.IsMenuOpen)
        {
            context.Fill(bounds, ThemeColor.Hover);
        }
    }

    /// <inheritdoc/>
    protected override void DrawCurrent(NavigationRow control, DrawContext context) => context.Outline(context.Bounds, 0, 1, ThemeColor.Accent);
}

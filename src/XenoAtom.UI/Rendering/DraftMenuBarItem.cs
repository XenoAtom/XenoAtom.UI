// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a name in a bar with menus with square corners. The one whose menu is open has a frame.</summary>
public class DraftMenuBarItem : TimbreMenuBarItem
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftMenuBarItem Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(MenuBarItem control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (!control.IsEffectivelyEnabled)
        {
            return;
        }

        if (control.IsFocused)
        {
            context.Fill(context.Bounds, ThemeColor.Accent);
        }
        else if (control.IsOpen || control.IsHovered)
        {
            context.Outline(context.Bounds, 0, 1, control.IsOpen ? ThemeColor.LineStrong : ThemeColor.Line);
        }
    }
}

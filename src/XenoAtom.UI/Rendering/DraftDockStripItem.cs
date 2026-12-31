// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Docking;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the icon of a tool. That of an open tool is in a frame.</summary>
public class DraftDockStripItem : TimbreDockStripItem
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftDockStripItem Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(DockStripItem control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsOpen || control.IsHovered)
        {
            context.Outline(context.Bounds, 0, 1, control.IsOpen ? ThemeColor.Ink : ThemeColor.Line);
        }
    }

    /// <inheritdoc/>
    protected override void DrawBadge(DockStripItem control, DrawContext context, RectF64 place, string text)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Fill(place, ThemeColor.Chassis);
        context.Outline(place, 0, 1, control.Pane.WantsAttention ? ThemeColor.Signal : ThemeColor.Ink);
        context.Text(text, place, TextKind.Caption, ThemeColor.Ink, TextAlign.Center);
    }
}

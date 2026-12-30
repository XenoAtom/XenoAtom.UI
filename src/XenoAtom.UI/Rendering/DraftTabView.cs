// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a frame with tabs at its upper edge.</summary>
public class DraftTabView : TimbreTabView
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftTabView Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawFace(TabView control, DrawContext context, RectF64 plate)
    {
        context.Fill(plate, ThemeColor.Chassis);
        context.Outline(plate, 0, 1, ThemeColor.Line);
    }
}

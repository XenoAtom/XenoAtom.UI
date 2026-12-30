// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The parts of an editor drawn with lines: the current line has one above and one below it.</summary>
public class DraftEditorPart : TimbreEditorPart
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftEditorPart Default { get; } = new();

    /// <inheritdoc/>
    protected internal override void DrawCurrentLine(EditorPart control, DrawContext context, RectF64 place, bool isUsed)
    {
        var color = isUsed ? ThemeColor.LineStrong : ThemeColor.Line;
        context.Fill(RectF64.FromSize(place.Left, place.Top, place.Width, 1), color);
        context.Fill(RectF64.FromSize(place.Left, place.Bottom - 1, place.Width, 1), color);
    }
}

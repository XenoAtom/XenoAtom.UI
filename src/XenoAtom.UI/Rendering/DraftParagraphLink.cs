// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The link in a paragraph of Draft: its line has dots, and is whole under the pointer.</summary>
public class DraftParagraphLink : TimbreParagraphLink
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftParagraphLink Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawMark(ParagraphLink control, DrawContext context, RectF64 line)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (!control.IsEffectivelyEnabled || control.IsHovered)
        {
            base.DrawMark(control, context, line);
            return;
        }

        DraftLink.DrawDots(context, line, GetInk(control));
    }

    /// <inheritdoc/>
    protected override void DrawFocus(ParagraphLink control, DrawContext context, RectF64 place) => context.Outline(place.Inflate(2), 0, 2, ThemeColor.Accent);
}

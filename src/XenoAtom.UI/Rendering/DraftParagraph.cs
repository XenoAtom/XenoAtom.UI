// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The paragraph of Draft: names in code have a thin line around them.</summary>
public class DraftParagraph : TimbreParagraph
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftParagraph Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawCode(Paragraph control, DrawContext context, RectF64 place)
        => context.Outline(new RectF64(place.Left - 2, place.Top + 1, place.Right + 2, place.Bottom - 1), 0, 1, ThemeColor.Line);

    /// <inheritdoc/>
    protected override void DrawFocus(Paragraph control, DrawContext context) => context.Outline(context.Bounds.Inflate(3), 0, 2, ThemeColor.Accent);
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the title of a window above a line.</summary>
public class DraftTitleBar : TimbreTitleBar
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftTitleBar Default { get; } = new();

    /// <inheritdoc/>
    protected override TextKind TitleKind => TextKind.Numeric;

    /// <inheritdoc/>
    protected override TextKind ToolTitleKind => TextKind.Code;

    /// <inheritdoc/>
    protected override TextKind SubtitleKind => TextKind.Code;

    /// <inheritdoc/>
    protected override void DrawFace(TitleBar control, DrawContext context)
    {
        var bounds = context.Bounds;
        context.Fill(bounds, ThemeColor.PlateLow);
        context.Fill(new RectF64(bounds.Left, bounds.Bottom - 1, bounds.Right, bounds.Bottom), ThemeColor.LineStrong);
    }
}

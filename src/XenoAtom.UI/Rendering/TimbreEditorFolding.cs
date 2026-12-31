// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The marks for folding in the design system Timbre: a small angle beside the first line of a part. It points down to the lines that are seen, and to the side when they are not.</summary>
public class TimbreEditorFolding : ControlRenderer<EditorFolding>
{
    private const double Side = 12;

    /// <summary>Gets the renderer.</summary>
    public static TimbreEditorFolding Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(EditorFolding control, MeasureContext context) => default;

    /// <inheritdoc/>
    public override void Render(EditorFolding control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var isEnabled = control.IsEffectivelyEnabled;
        for (var i = 0; i < control.ShownLineCount; i++)
        {
            if (control.IsFolded(i) is not { } isFolded)
            {
                continue;
            }

            var line = control.GetShownLine(i);
            var place = RectF64.FromSize((context.Bounds.Width - Side) / 2, line.Top + ((line.RowHeight - Side) / 2), Side, Side);
            context.Icon(isFolded ? Icons.ChevronRight : Icons.ChevronDown, place, !isEnabled ? ThemeColor.InkOff : isFolded ? ThemeColor.Ink : ThemeColor.InkFaint);
        }
    }
}

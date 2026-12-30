// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The numbers of the lines in the design system Timbre: quiet, and the one of the current line as strong as the text.</summary>
public class TimbreEditorNumbers : ControlRenderer<EditorNumbers>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreEditorNumbers Default { get; } = new();

    /// <summary>Gets the space between a number and the text.</summary>
    protected virtual double Gap => 8;

    /// <inheritdoc/>
    public override SizeHints Measure(EditorNumbers control, MeasureContext context) => default;

    /// <inheritdoc/>
    public override void Render(EditorNumbers control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var isEnabled = control.IsEffectivelyEnabled;
        control.DrawNumbers(context, Gap, isEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff, isEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
    }
}

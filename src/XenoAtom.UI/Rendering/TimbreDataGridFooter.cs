// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The footer of a grid in the design system Timbre: the texts, and a line above them.</summary>
public class TimbreDataGridFooter : ControlRenderer<DataGridFooter>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreDataGridFooter Default { get; } = new();

    private static readonly InsetsF64 s_line = new(0, 1, 0, 0);

    /// <inheritdoc/>
    public override SizeHints Measure(DataGridFooter control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.MeasureTexts(context).Inflate(context.Round(s_line));
    }

    /// <inheritdoc/>
    public override void Arrange(DataGridFooter control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.ArrangeTexts(context, context.Bounds.Deflate(context.Round(s_line)));
    }

    /// <inheritdoc/>
    public override void Render(DataGridFooter control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        control.DrawTexts(context);
    }

    /// <summary>Draws what is behind the texts.</summary>
    /// <param name="control">The footer.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(DataGridFooter control, DrawContext context) => context.Fill(new RectF64(0, 0, context.Bounds.Width, 1), ThemeColor.LineStrong);
}

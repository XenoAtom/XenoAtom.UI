// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The header of a grid in the design system Timbre: the titles, and a line below them.</summary>
public class TimbreDataGridHeader : ControlRenderer<DataGridHeader>
{
    private static readonly InsetsF64 s_line = new(0, 0, 0, 1);

    /// <summary>Gets the renderer.</summary>
    public static TimbreDataGridHeader Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(DataGridHeader control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.MeasureTitles(context).Inflate(context.Round(s_line));
    }

    /// <inheritdoc/>
    public override void Arrange(DataGridHeader control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.ArrangeTitles(context);
    }

    /// <inheritdoc/>
    public override void Render(DataGridHeader control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        control.DrawTitles(context);
    }

    /// <summary>Draws what is behind the titles.</summary>
    /// <param name="control">The header.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(DataGridHeader control, DrawContext context)
    {
        var bounds = context.Bounds;
        context.Fill(new RectF64(0, bounds.Height - 1, bounds.Width, bounds.Height), ThemeColor.Line);
    }

    /// <inheritdoc/>
    /// <remarks>The title for which the keys are shows it.</remarks>
    protected override void DrawFocus(DataGridHeader control, DrawContext context)
    {
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>
/// An editor of a document in the design system Timbre: the text with a little space around it. It has no face of its own, so put it on a <see cref="Plate"/>. The <see cref="TimbreEditorPart"/>
/// draws what is in it.
/// </summary>
public class TimbreDocumentEditor : ControlRenderer<DocumentEditor>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreDocumentEditor Default { get; } = new();

    /// <summary>Gets the space around the text. It scrolls with it.</summary>
    protected virtual InsetsF64 Padding => new(8);

    /// <summary>Gets the space around what stands in the corner above the text.</summary>
    protected virtual InsetsF64 CornerSpace => new(16, 8, 16, 8);

    /// <inheritdoc/>
    public override SizeHints Measure(DocumentEditor control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.MeasureContent(context, Padding, CornerSpace);
    }

    /// <inheritdoc/>
    public override void Arrange(DocumentEditor control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Arrange(control.ScrollPart, context.Bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        if (control.CornerPart is { } corner)
        {
            // The scroll bar stays free.
            context.Arrange(corner, context.Bounds.Deflate(CornerSpace), HorizontalAlignment.End, VerticalAlignment.Top);
        }
    }

    /// <inheritdoc/>
    public override void Render(DocumentEditor control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Content(control, context.Ink);
    }

    /// <inheritdoc/>
    /// <remarks>The caret says that the editor has the keyboard. A ring around a whole page would only disturb who writes.</remarks>
    protected override void DrawFocus(DocumentEditor control, DrawContext context)
    {
    }
}

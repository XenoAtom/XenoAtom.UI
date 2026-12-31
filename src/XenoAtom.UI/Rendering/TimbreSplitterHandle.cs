// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the seam of a <see cref="Splitter"/> while somebody means it: azure below the pointer, and with a ring for the keyboard. Otherwise it is only a gap.</summary>
public class TimbreSplitterHandle : ControlRenderer<SplitterHandle>
{
    // The distance between two plates.
    internal const double Seam = 3;

    /// <summary>Gets the renderer that all handles share.</summary>
    public static TimbreSplitterHandle Default { get; } = new();

    /// <inheritdoc/>
    /// <remarks>This is the thickness of the seam. The splitter makes the handle wider, so that a hand finds it.</remarks>
    public override SizeHints Measure(SplitterHandle control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var seam = context.Round(Seam);
        return new SizeHints(new SizeF64(seam, seam));
    }

    /// <inheritdoc/>
    public override void Render(SplitterHandle control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsHovered || control.IsPressed)
        {
            DrawMark(control, context);
        }
    }

    /// <summary>Draws the seam in its color.</summary>
    /// <param name="control">The handle.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawMark(SplitterHandle control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Fill(control.Seam, ThemeColor.Accent);
    }

    /// <inheritdoc/>
    /// <remarks>The ring is around the seam, and so it is not mistaken for the pointer.</remarks>
    protected override void DrawFocus(SplitterHandle control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.FocusRing(control.Seam, 0);
    }
}

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a check box as a square of lines, with a cross while it is on.</summary>
public class DraftCheckBox : ControlRenderer<CheckBox>
{
    /// <summary>Gets the renderer.</summary>
    public static DraftCheckBox Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(CheckBox control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return LabeledMark.Measure(control, context, new SizeF64(context.Sizes.Icon, context.Sizes.Icon), LabeledMark.Gap, isMarkLast: false);
    }

    /// <inheritdoc/>
    public override void Arrange(CheckBox control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        LabeledMark.Arrange(control, context, context.Sizes.Icon, LabeledMark.Gap, isMarkLast: false);
    }

    /// <inheritdoc/>
    public override void Render(CheckBox control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var place = GetBox(control, context);
        DrawFace(control, context, place);
        if (control.IsOn || control.IsMixed)
        {
            DrawMark(control, context, place);
        }

        context.Content(control, GetInk(control));
    }

    /// <summary>Draws the square without its mark.</summary>
    /// <param name="control">The check box.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the square in the control.</param>
    protected virtual void DrawFace(CheckBox control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsEffectivelyEnabled && (control.IsHovered || control.IsPressed))
        {
            context.Fill(place, control.IsPressed ? ThemeColor.KeyDown : ThemeColor.Choice);
        }

        context.Outline(place, 0, 1, control.IsEffectivelyEnabled ? ThemeColor.LineStrong : ThemeColor.Line);
    }

    /// <summary>Draws the cross, or a line when only a part is on.</summary>
    /// <param name="control">The check box.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the square in the control.</param>
    protected virtual void DrawMark(CheckBox control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Icon(control.IsMixed ? Icons.Minus : Icons.Close, place, control.IsEffectivelyEnabled ? ThemeColor.AccentInk : ThemeColor.InkOff);
    }

    /// <inheritdoc/>
    protected override void DrawFocus(CheckBox control, DrawContext context) => context.Outline(GetBox(control, context).Inflate(3), 0, 1, ThemeColor.Accent);

    /// <summary>Gets the color of the label.</summary>
    /// <param name="control">The check box.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(CheckBox control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff;
    }

    private static RectF64 GetBox(CheckBox control, DrawContext context)
        => LabeledMark.GetPlace(control, context, new SizeF64(context.Theme.Sizes.Icon, context.Theme.Sizes.Icon), isMarkLast: false);
}
